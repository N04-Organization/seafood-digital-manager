using System.Data;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Dapper;
using Microsoft.IdentityModel.Tokens;
using Seafood.Api.Common;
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
        if (string.IsNullOrWhiteSpace(request.TenDangNhap) || string.IsNullOrWhiteSpace(request.MatKhau))
            throw new BusinessException("INVALID_CREDENTIALS", "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.", 400);

        await using var conn = _dbFactory.CreateConnection();
        var user = await conn.QuerySingleOrDefaultAsync<AuthUserRow>(
            new CommandDefinition(
                "dbo.usp_DangNhap_LayThongTin",
                new { TenDangNhap = request.TenDangNhap.Trim() },
                commandType: CommandType.StoredProcedure,
                cancellationToken: ct));

        if (user is null)
            throw new BusinessException("INVALID_CREDENTIALS", "Tên đăng nhập hoặc mật khẩu không đúng.", 401);

        if (!user.TrangThai)
            throw new BusinessException("ACCOUNT_DISABLED", "Tài khoản đã bị vô hiệu hóa.", 403);

        if (user.DangBiKhoaTam)
            throw new BusinessException("ACCOUNT_LOCKED",
                $"Tài khoản đang bị tạm khóa do nhập sai nhiều lần đến {user.KhoaDenLuc:HH:mm dd/MM/yyyy}.", 423);

        if (user.CanKhoiTaoMatKhauLanDau)
            throw new BusinessException("PASSWORD_NOT_INITIALIZED",
                "Tài khoản admin chưa khởi tạo mật khẩu lần đầu.", 403);

        bool verified;
        try
        {
            verified = BCrypt.Net.BCrypt.Verify(request.MatKhau, user.MatKhauHash);
        }
        catch
        {
            verified = false;
        }

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_DangNhap_GhiNhanKetQua",
            new { user.MaND, ThanhCong = verified },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct));

        if (!verified)
            throw new BusinessException("INVALID_CREDENTIALS", "Tên đăng nhập hoặc mật khẩu không đúng.", 401);

        var (token, expiresAt) = GenerateJwtToken(user);

        return new LoginResponse(
            token,
            expiresAt,
            new CurrentUserDto(user.MaND, user.TenDangNhap, user.HoTen, user.VaiTro),
            user.BatBuocDoiMatKhau);
    }

    public async Task ChangePasswordAsync(int maND, string username, ChangePasswordRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.MatKhauMoi) || request.MatKhauMoi.Length < 6)
            throw new BusinessException("WEAK_PASSWORD", "Mật khẩu mới phải có ít nhất 6 ký tự.", 400);

        await using var conn = _dbFactory.CreateConnection();
        var user = await conn.QuerySingleOrDefaultAsync<AuthUserRow>(
            new CommandDefinition(
                "dbo.usp_DangNhap_LayThongTin",
                new { TenDangNhap = username },
                commandType: CommandType.StoredProcedure,
                cancellationToken: ct));

        if (user is null || user.MaND != maND || !user.TrangThai)
            throw new BusinessException("RESOURCE_NOT_FOUND", "Tài khoản không tồn tại hoặc đã bị khóa.", 404);

        if (!user.CanKhoiTaoMatKhauLanDau)
        {
            if (string.IsNullOrWhiteSpace(request.MatKhauHienTai)
                || !BCrypt.Net.BCrypt.Verify(request.MatKhauHienTai, user.MatKhauHash))
            {
                throw new BusinessException("WRONG_CURRENT_PASSWORD", "Mật khẩu hiện tại không chính xác.", 400);
            }
        }

        var hashMoi = BCrypt.Net.BCrypt.HashPassword(request.MatKhauMoi, workFactor: 11);
        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_DoiMatKhau",
            new { MaND = maND, MatKhauHashMoi = hashMoi },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct));
    }

    private (string Token, DateTime ExpiresAtUtc) GenerateJwtToken(AuthUserRow user)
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

    private sealed class AuthUserRow
    {
        public int MaND { get; set; }
        public string TenDangNhap { get; set; } = string.Empty;
        public string MatKhauHash { get; set; } = string.Empty;
        public string HoTen { get; set; } = string.Empty;
        public string VaiTro { get; set; } = string.Empty;
        public byte SoLanDangNhapSai { get; set; }
        public DateTime? KhoaDenLuc { get; set; }
        public bool BatBuocDoiMatKhau { get; set; }
        public bool TrangThai { get; set; }
        public bool CanKhoiTaoMatKhauLanDau { get; set; }
        public bool DangBiKhoaTam { get; set; }
    }
}
