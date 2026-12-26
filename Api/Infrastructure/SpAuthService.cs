using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Seafood.Api.Domain;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public sealed class SpAuthService : IAuthService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly IConfiguration _config;

    public SpAuthService(IDbConnectionFactory dbFactory, IConfiguration config)
    {
        _dbFactory = dbFactory;
        _config = config;
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var user = await AuthSystemReportHandler.AuthenticateAsync(conn, request, ct);
        var (token, expiresAt) = GenerateJwtToken(user);

        return new LoginResponse(
            token,
            expiresAt,
            new CurrentUserDto(user.MaND, user.TenDangNhap, user.HoTen, user.VaiTro),
            user.BatBuocDoiMatKhau);
    }

    public async Task ChangePasswordAsync(int maND, string username, ChangePasswordRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        await AuthSystemReportHandler.ChangePasswordAsync(conn, maND, username, request, ct);
    }

    private (string Token, DateTime ExpiresAtUtc) GenerateJwtToken(AuthSystemReportHandler.AuthUserRecord user)
    {
        var jwtSection = _config.GetSection("Jwt");
        var key = jwtSection["Key"] ?? throw new InvalidOperationException("Thiếu cấu hình Jwt:Key.");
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
