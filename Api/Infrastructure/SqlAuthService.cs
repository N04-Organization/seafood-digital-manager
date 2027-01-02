using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Dapper;
using Microsoft.IdentityModel.Tokens;
using Seafood.Api.Common;
using Seafood.Api.Domain;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public sealed class SqlAuthService : IAuthService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly IAuditLogService _audit;
    private readonly IConfiguration _config;
    private readonly UserActiveStatusCache _userStatusCache;

    public SqlAuthService(
        IDbConnectionFactory dbFactory,
        IAuditLogService audit,
        IConfiguration config,
        UserActiveStatusCache userStatusCache)
    {
        _dbFactory = dbFactory;
        _audit = audit;
        _config = config;
        _userStatusCache = userStatusCache;
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        try
        {
            var user = await AuthSystemReportHandler.AuthenticateAsync(conn, request, ct);
            _userStatusCache.Set(user.MaND, true);
            var (token, expiresAt) = GenerateJwtToken(user);

            return new LoginResponse(
                token,
                expiresAt,
                new CurrentUserDto(user.MaND, user.TenDangNhap, user.HoTen, user.VaiTro),
                user.BatBuocDoiMatKhau);
        }
        catch (BusinessException ex) when (ex.Code is "INVALID_CREDENTIALS" or "ACCOUNT_LOCKED" or "ACCOUNT_DISABLED")
        {
            await _audit.WriteAsync(
                null,
                request.TenDangNhap?.Trim(),
                null,
                AuditModules.TaiKhoan,
                ex.Code == "ACCOUNT_LOCKED" ? "TAI_KHOAN_BI_KHOA" : "DANG_NHAP_THAT_BAI",
                request.TenDangNhap?.Trim(),
                ex.Message,
                AuditLevels.Warn,
                ct);
            throw;
        }
    }

    public async Task ChangePasswordAsync(int maND, string username, ChangePasswordRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        await AuthSystemReportHandler.ChangePasswordAsync(conn, maND, username, request, ct);
        await _audit.WriteAsync(
            maND,
            username,
            null,
            AuditModules.TaiKhoan,
            "DOI_MAT_KHAU",
            username,
            "Người dùng tự thay đổi mật khẩu đăng nhập.",
            AuditLevels.Info,
            ct);
    }

    public async Task<bool> IsUserActiveAsync(int maND, CancellationToken ct = default)
    {
        if (_userStatusCache.TryGet(maND, out bool cachedActive))
            return cachedActive;

        await using var conn = _dbFactory.CreateConnection();
        bool active = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.NguoiDung WHERE MaND = @MaND AND TrangThai = 1;",
            new { MaND = maND },
            cancellationToken: ct)) > 0;

        _userStatusCache.Set(maND, active);
        return active;
    }

    private (string Token, DateTime ExpiresAtUtc) GenerateJwtToken(AuthSystemReportHandler.AuthUserRecord user)
    {
        var jwtSection = _config.GetSection("Jwt");
        var key = Environment.GetEnvironmentVariable("SEAFOOD_JWT_KEY");
        if (string.IsNullOrWhiteSpace(key))
            key = jwtSection["Key"] ?? throw new InvalidOperationException("Thiếu cấu hình Jwt:Key.");

        var issuer = jwtSection["Issuer"] ?? "SeafoodDigitalManager.Api";
        var audience = jwtSection["Audience"] ?? "SeafoodDigitalManager.Clients";
        var expireMinutes = int.TryParse(jwtSection["ExpireMinutes"], out var mins) ? mins : 480;

        var expiresAt = DateTime.UtcNow.AddMinutes(expireMinutes);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.MaND.ToString()),
            new Claim(JwtRegisteredClaimNames.Sub, user.MaND.ToString()),
            new Claim(ClaimTypes.Name, user.TenDangNhap),
            new Claim(ClaimTypes.Role, user.VaiTro),
            new Claim("full_name", user.HoTen)
        };

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var creds = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expiresAt,
            signingCredentials: creds);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}
