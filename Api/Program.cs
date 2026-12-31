using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Seafood.Api.Common;
using Seafood.Api.Infrastructure;
using Seafood.Api.Middleware;
using Seafood.Api.Services;
using Seafood.Api.Testing;
using Seafood.Shared.Contracts;

var builder = WebApplication.CreateBuilder(args);

// Khi Visual Studio chỉ cài workload Desktop (bỏ qua launchSettings.json), tự động nạp cấu hình Development & cổng 5200
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")))
{
    builder.Configuration.AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: true);
}

bool hasExplicitUrls = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS"))
    || !string.IsNullOrWhiteSpace(builder.Configuration["Urls"])
    || args.Any(a => a.StartsWith("--urls", StringComparison.OrdinalIgnoreCase));
if (!hasExplicitUrls)
{
    builder.WebHost.UseUrls("http://localhost:5200");
}

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// Swagger hỗ trợ dán JWT Bearer Token để test trực tiếp
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Seafood Digital Manager API",
        Version = "v1",
        Description = "ASP.NET Core Web API (.NET 8) - 3-Tier LAN-first cho quản lý vựa cua biển"
    });

    var securityScheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Nhập JWT Token theo định dạng: Bearer {token}",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
    };
    options.AddSecurityDefinition("Bearer", securityScheme);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { securityScheme, Array.Empty<string>() }
    });
});

// Cấu hình JWT Authentication: ưu tiên biến môi trường SEAFOOD_JWT_KEY khi triển khai thật
string? envJwtKey = Environment.GetEnvironmentVariable("SEAFOOD_JWT_KEY");
bool usedDefaultJwtKey = string.IsNullOrWhiteSpace(envJwtKey);
string jwtKey = !usedDefaultJwtKey
    ? envJwtKey!
    : builder.Configuration["Jwt:Key"]
        ?? throw new InvalidOperationException("Thiếu cấu hình Jwt:Key (hoặc biến môi trường SEAFOOD_JWT_KEY).");

var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "SeafoodDigitalManager.Api";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "SeafoodDigitalManager.Clients";

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromMinutes(1)
        };

        // Chặn ngay token cũ nếu tài khoản vừa bị Chủ sở hữu khóa/vô hiệu hóa (có cache 30 giây + invalidate tức thì)
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                string? rawId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? context.Principal?.FindFirstValue("sub");

                if (!int.TryParse(rawId, out int maND))
                {
                    context.Fail("Token không hợp lệ.");
                    return;
                }

                var authService = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
                bool isActive = await authService.IsUserActiveAsync(maND, context.HttpContext.RequestAborted);
                if (!isActive)
                {
                    context.Fail("Tài khoản đã bị khóa hoặc vô hiệu hóa. Vui lòng liên hệ Chủ sở hữu.");
                }
            }
        };
    });

builder.Services.AddAuthorization();

// Rate Limiting chống dò mật khẩu cho endpoint đăng nhập (/api/auth/login)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.ContentType = "application/json; charset=utf-8";
        var payload = new ApiErrorResponse(
            "TOO_MANY_REQUESTS",
            "Bạn thao tác đăng nhập quá nhanh. Vui lòng chờ 1 phút rồi thử lại.");
        await context.HttpContext.Response.WriteAsync(
            JsonSerializer.Serialize(payload, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }),
            token);
    };

    options.AddPolicy("login", httpContext =>
    {
        string ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "local";
        return RateLimitPartition.GetFixedWindowLimiter(ip, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            QueueLimit = 0
        });
    });
});

// CORS sẵn sàng cho LAN / Web bán hàng online tương lai
builder.Services.AddCors(options =>
{
    options.AddPolicy("LanAndWeb", policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

// Tự động thoát Seafood.Api.exe ngay khi tiến trình cha (GUI.exe) tắt — kể cả khi bấm Stop Debugging (Shift+F5) trong Visual Studio
int parentPidIndex = Array.FindIndex(args, a => string.Equals(a, "--parent-pid", StringComparison.OrdinalIgnoreCase));
if (parentPidIndex >= 0 && parentPidIndex + 1 < args.Length && int.TryParse(args[parentPidIndex + 1], out int parentPid))
{
    _ = Task.Run(() =>
    {
        try
        {
            using var parent = System.Diagnostics.Process.GetProcessById(parentPid);
            parent.WaitForExit();
        }
        catch
        {
            // Tiến trình cha đã thoát trước đó.
        }
        Environment.Exit(0);
    });
}

// DI Registration: mặc định kết nối SQL Server thật; bật UseInMemoryTestMode để test trên RAM
bool useInMemoryTestMode = builder.Configuration.GetValue<bool>("UseInMemoryTestMode");
if (useInMemoryTestMode)
{
    builder.Services.AddSingleton<InMemoryTestStore>();
    builder.Services.AddScoped<IAuthService, InMemoryAuthService>();
    builder.Services.AddScoped<ICatalogService, InMemoryCatalogService>();
    builder.Services.AddScoped<IPartnerService, InMemoryPartnerService>();
    builder.Services.AddScoped<IProcurementService, InMemoryProcurementService>();
    builder.Services.AddScoped<IOrderService, InMemoryOrderService>();
    builder.Services.AddScoped<IInventoryService, InMemoryInventoryService>();
    builder.Services.AddScoped<IFinanceService, InMemoryFinanceService>();
    builder.Services.AddScoped<ISystemMaintenanceService, InMemorySystemMaintenanceService>();
    builder.Services.AddScoped<IAuditLogService, InMemoryAuditLogService>();
}
else
{
    builder.Services.AddSingleton<UserActiveStatusCache>();
    builder.Services.AddSingleton<IDbConnectionFactory, SqlConnectionFactory>();
    builder.Services.AddScoped<IAuditLogService, SqlAuditLogService>();
    builder.Services.AddScoped<IAuthService, SqlAuthService>();
    builder.Services.AddScoped<ICatalogService, SqlCatalogService>();
    builder.Services.AddScoped<IPartnerService, SqlPartnerService>();
    builder.Services.AddScoped<IProcurementService, SqlProcurementService>();
    builder.Services.AddScoped<IOrderService, SqlOrderService>();
    builder.Services.AddScoped<IInventoryService, SqlInventoryService>();
    builder.Services.AddScoped<IFinanceService, SqlFinanceService>();
    builder.Services.AddScoped<ISystemMaintenanceService, SystemMaintenanceService>();
}

var app = builder.Build();

if (usedDefaultJwtKey && !app.Environment.IsDevelopment())
{
    app.Logger.LogWarning("Cảnh báo bảo mật: Đang dùng Jwt:Key mặc định trong appsettings.json. Hãy đặt biến môi trường SEAFOOD_JWT_KEY khi triển khai thực tế.");
}

app.UseMiddleware<ApiExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("LanAndWeb");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", async (IServiceProvider sp, CancellationToken ct) =>
{
    bool dbConnected = false;
    if (!useInMemoryTestMode)
    {
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(3));
            await using var conn = sp.GetRequiredService<IDbConnectionFactory>().CreateConnection();
            await conn.OpenAsync(timeoutCts.Token);
            dbConnected = true;
        }
        catch
        {
            dbConnected = false;
        }
    }

    return Results.Ok(new
    {
        status = dbConnected || useInMemoryTestMode ? "ok" : "degraded",
        mode = useInMemoryTestMode ? "IN_MEMORY_RAM" : "SQL_SERVER",
        databaseConnected = dbConnected,
        serverTime = DateTime.Now
    });
});
app.MapControllers();

app.Run();

public partial class Program;
