using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Seafood.Api.Infrastructure;
using Seafood.Api.Middleware;
using Seafood.Api.Services;
using Seafood.Api.Testing;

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

// Cấu hình JWT Authentication
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Thiếu cấu hình Jwt:Key.");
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
    });

builder.Services.AddAuthorization();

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
    builder.Services.AddSingleton<IDbConnectionFactory, SqlConnectionFactory>();
    builder.Services.AddScoped<IAuditLogService, SqlAuditLogService>();
    builder.Services.AddScoped<IAuthService, SpAuthService>();
    builder.Services.AddScoped<ICatalogService, SpCatalogService>();
    builder.Services.AddScoped<IPartnerService, CSharpPartnerService>();
    builder.Services.AddScoped<IProcurementService, CSharpProcurementService>();
    builder.Services.AddScoped<IOrderService, SpOrderService>();
    builder.Services.AddScoped<IInventoryService, SpInventoryService>();
    builder.Services.AddScoped<IFinanceService, SpFinanceService>();
    builder.Services.AddScoped<ISystemMaintenanceService, SystemMaintenanceService>();
}

var app = builder.Build();

app.UseMiddleware<ApiExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("LanAndWeb");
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
