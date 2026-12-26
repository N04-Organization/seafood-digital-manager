using Dapper;
using Microsoft.Data.SqlClient;
using Seafood.Api.Common;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Domain;

/// <summary>
/// Xử lý logic nghiệp vụ C# cho phân hệ Xác thực &amp; Quản trị người dùng (Ctrl + 8).
/// Thay thế 4 Stored Procedures: usp_DangNhap_LayThongTin, usp_DangNhap_GhiNhanKetQua,
/// usp_DoiMatKhau và usp_LuuNguoiDung_ChuSoHuu.
/// Cấu trúc tách bạch 3 lớp nội bộ (Entry Points -> Pure C# Rules -> SQL Helpers)
/// để sẵn sàng tách sang Clean Architecture / Repository sau này.
/// </summary>
public static class AuthSystemReportHandler
{
    private const string PlaceholderPasswordHash = "PLACEHOLDER_MUST_INIT_PASSWORD";
    private const int MinPasswordLength = 6;
    private const int MaxFailedLoginAttempts = 5;
    private const int LockoutDurationMinutes = 15;
    private const int BcryptWorkFactor = 11;

    public sealed class AuthUserRecord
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

    // =========================================================================
    // 1. PUBLIC ENTRY POINTS (Điều phối nghiệp vụ gọn gàng)
    // =========================================================================

    public static async Task<AuthUserRecord> AuthenticateAsync(
        SqlConnection conn,
        LoginRequest request,
        CancellationToken ct = default)
    {
        ValidateLoginRequest(request);
        await conn.OpenAsync(ct);

        AuthUserRecord? user = await LoadUserByUsernameAsync(conn, null, request.TenDangNhap.Trim(), ct);
        EnsureAccountCanSignIn(user);

        bool verified = VerifyPasswordSafely(request.MatKhau, user!.MatKhauHash);
        await RecordLoginResultAsync(conn, null, user.MaND, verified, ct);

        if (!verified)
        {
            throw new BusinessException("INVALID_CREDENTIALS", "Tên đăng nhập hoặc mật khẩu không đúng.", 401);
        }

        return user;
    }

    public static async Task ChangePasswordAsync(
        SqlConnection conn,
        int maND,
        string username,
        ChangePasswordRequest request,
        CancellationToken ct = default)
    {
        ValidateNewPassword(request.MatKhauMoi);
        await conn.OpenAsync(ct);

        AuthUserRecord? user = await LoadUserByUsernameAsync(conn, null, username.Trim(), ct);
        if (user is null || user.MaND != maND || !user.TrangThai)
        {
            throw new BusinessException("RESOURCE_NOT_FOUND", "Tài khoản không tồn tại hoặc đã bị khóa.", 404);
        }

        if (!user.CanKhoiTaoMatKhauLanDau
            && (string.IsNullOrWhiteSpace(request.MatKhauHienTai)
                || !VerifyPasswordSafely(request.MatKhauHienTai, user.MatKhauHash)))
        {
            throw new BusinessException("WRONG_CURRENT_PASSWORD", "Mật khẩu hiện tại không chính xác.", 400);
        }

        string hashMoi = BCrypt.Net.BCrypt.HashPassword(request.MatKhauMoi, workFactor: BcryptWorkFactor);
        int affected = await UpdateUserPasswordHashAsync(conn, null, maND, hashMoi, ct);
        if (affected == 0)
        {
            throw new BusinessException("RESOURCE_NOT_FOUND", "Tài khoản không tồn tại hoặc đã bị khóa.", 404);
        }
    }

    public static async Task VerifyOwnerPasswordAsync(
        SqlConnection conn,
        int maChuSoHuu,
        string? matKhauXacNhan,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(matKhauXacNhan))
        {
            throw new BusinessException("OWNER_PASSWORD_REQUIRED", "Vui lòng nhập mật khẩu Chủ sở hữu để xác nhận thao tác.", 400);
        }

        if (conn.State != System.Data.ConnectionState.Open)
        {
            await conn.OpenAsync(ct);
        }

        const string sql = """
            SELECT MaND, TenDangNhap, MatKhauHash, HoTen, VaiTro, TrangThai
            FROM dbo.NguoiDung
            WHERE MaND = @MaND;
            """;

        AuthUserRecord? owner = await conn.QuerySingleOrDefaultAsync<AuthUserRecord>(new CommandDefinition(
            sql, new { MaND = maChuSoHuu }, cancellationToken: ct));

        if (owner is null || !owner.TrangThai || !string.Equals(owner.VaiTro, UserRoles.ChuSoHuu, StringComparison.Ordinal))
        {
            throw new BusinessException("FORBIDDEN", "Chỉ tài khoản Chủ sở hữu đang hoạt động mới có quyền thực hiện thao tác này.", 403);
        }

        if (!VerifyPasswordSafely(matKhauXacNhan, owner.MatKhauHash))
        {
            throw new BusinessException("WRONG_OWNER_PASSWORD", "Mật khẩu Chủ sở hữu không chính xác.", 400);
        }
    }

    public static async Task<int> SaveNguoiDungAsync(
        SqlConnection conn,
        int maChuSoHuu,
        SaveNguoiDungRequest request,
        CancellationToken ct = default)
    {
        ValidateSaveUserRequest(maChuSoHuu, request);

        string? passwordHash = string.IsNullOrWhiteSpace(request.MatKhau)
            ? null
            : BCrypt.Net.BCrypt.HashPassword(request.MatKhau, workFactor: BcryptWorkFactor);

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            await VoucherAndLedgerHelper.EnsureOwnerActiveAsync(
                conn, tx, maChuSoHuu,
                "Chỉ Chủ sở hữu mới có quyền quản lý người dùng.", ct);

            int maND;
            if (request.MaND is null)
            {
                string tenDangNhap = request.TenDangNhap.Trim();
                if (await UsernameExistsAsync(conn, tx, tenDangNhap, ct))
                {
                    throw new BusinessException("DUPLICATE_DATA", "Tên đăng nhập đã tồn tại trong hệ thống.", 409);
                }

                maND = await InsertUserAsync(conn, tx, tenDangNhap, passwordHash!, request, ct);
            }
            else
            {
                int affected = await UpdateUserAsync(conn, tx, request.MaND.Value, passwordHash, request, ct);
                if (affected == 0)
                {
                    throw new BusinessException("RESOURCE_NOT_FOUND", "Tài khoản người dùng không tồn tại.", 404);
                }

                maND = request.MaND.Value;
            }

            await tx.CommitAsync(ct);
            return maND;
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    // =========================================================================
    // 2. PURE C# BUSINESS RULES (0% SQL — sẵn sàng tách sang tầng Domain)
    // =========================================================================

    private static void ValidateLoginRequest(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.TenDangNhap) || string.IsNullOrWhiteSpace(request.MatKhau))
        {
            throw new BusinessException("INVALID_CREDENTIALS", "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.", 400);
        }
    }

    private static void EnsureAccountCanSignIn(AuthUserRecord? user)
    {
        if (user is null)
        {
            throw new BusinessException("INVALID_CREDENTIALS", "Tên đăng nhập hoặc mật khẩu không đúng.", 401);
        }

        if (!user.TrangThai)
        {
            throw new BusinessException("ACCOUNT_DISABLED", "Tài khoản đã bị vô hiệu hóa.", 403);
        }

        if (user.DangBiKhoaTam)
        {
            throw new BusinessException(
                "ACCOUNT_LOCKED",
                $"Tài khoản đang bị tạm khóa do nhập sai nhiều lần đến {user.KhoaDenLuc:HH:mm dd/MM/yyyy}.",
                423);
        }

        if (user.CanKhoiTaoMatKhauLanDau)
        {
            throw new BusinessException(
                "PASSWORD_NOT_INITIALIZED",
                "Tài khoản admin chưa khởi tạo mật khẩu lần đầu.",
                403);
        }
    }

    private static void ValidateNewPassword(string? matKhauMoi)
    {
        if (string.IsNullOrWhiteSpace(matKhauMoi)
            || matKhauMoi.Length < MinPasswordLength
            || string.Equals(matKhauMoi.Trim(), PlaceholderPasswordHash, StringComparison.Ordinal))
        {
            throw new BusinessException(
                "WEAK_PASSWORD",
                $"Mật khẩu mới phải có ít nhất {MinPasswordLength} ký tự.",
                400);
        }
    }

    private static void ValidateSaveUserRequest(int maChuSoHuu, SaveNguoiDungRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.TenDangNhap))
        {
            throw new BusinessException("INVALID_USERNAME", "Tên đăng nhập không được để trống.", 400);
        }

        if (string.IsNullOrWhiteSpace(request.HoTen))
        {
            throw new BusinessException("INVALID_FULLNAME", "Họ tên người dùng không được để trống.", 400);
        }

        if (request.VaiTro is not (UserRoles.ChuSoHuu or UserRoles.NhanVien))
        {
            throw new BusinessException("INVALID_ROLE", "Vai trò người dùng phải là ChuSoHuu hoặc NhanVien.", 400);
        }

        if (request.MaND is null)
        {
            if (string.IsNullOrWhiteSpace(request.MatKhau))
            {
                throw new BusinessException("BUSINESS_RULE_50008", "Bắt buộc nhập mật khẩu khi tạo tài khoản mới.", 400);
            }

            ValidateNewPassword(request.MatKhau);
            return;
        }

        if (request.MaND.Value == maChuSoHuu
            && (!request.TrangThai || !string.Equals(request.VaiTro, UserRoles.ChuSoHuu, StringComparison.Ordinal)))
        {
            throw new BusinessException(
                "BUSINESS_RULE_50009",
                "Không thể tự khóa hoặc tự hạ quyền tài khoản Chủ sở hữu đang đăng nhập.",
                400);
        }

        if (!string.IsNullOrWhiteSpace(request.MatKhau))
        {
            ValidateNewPassword(request.MatKhau);
        }
    }

    private static bool VerifyPasswordSafely(string plainPassword, string storedHash)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(plainPassword, storedHash);
        }
        catch
        {
            return false;
        }
    }

    // =========================================================================
    // 3. FOCUSED SQL DATA ACCESS (sẵn sàng cắt sang UserRepository)
    // =========================================================================

    private static Task<AuthUserRecord?> LoadUserByUsernameAsync(
        SqlConnection conn,
        SqlTransaction? tx,
        string tenDangNhap,
        CancellationToken ct)
    {
        const string sql = """
            SELECT
                MaND, TenDangNhap, MatKhauHash, HoTen, VaiTro,
                SoLanDangNhapSai, KhoaDenLuc, BatBuocDoiMatKhau, TrangThai,
                CAST(CASE WHEN MatKhauHash = @PlaceholderHash THEN 1 ELSE 0 END AS BIT) AS CanKhoiTaoMatKhauLanDau,
                CAST(CASE WHEN KhoaDenLuc IS NOT NULL AND KhoaDenLuc > SYSDATETIME() THEN 1 ELSE 0 END AS BIT) AS DangBiKhoaTam
            FROM dbo.NguoiDung
            WHERE TenDangNhap = @TenDangNhap;
            """;

        return conn.QuerySingleOrDefaultAsync<AuthUserRecord>(new CommandDefinition(
            sql,
            new { TenDangNhap = tenDangNhap, PlaceholderHash = PlaceholderPasswordHash },
            transaction: tx,
            cancellationToken: ct));
    }

    private static Task RecordLoginResultAsync(
        SqlConnection conn,
        SqlTransaction? tx,
        int maND,
        bool thanhCong,
        CancellationToken ct)
    {
        if (thanhCong)
        {
            const string resetSql = """
                UPDATE dbo.NguoiDung
                SET SoLanDangNhapSai = 0,
                    KhoaDenLuc       = NULL
                WHERE MaND = @MaND;
                """;

            return conn.ExecuteAsync(new CommandDefinition(
                resetSql, new { MaND = maND }, transaction: tx, cancellationToken: ct));
        }

        const string failSql = """
            UPDATE dbo.NguoiDung
            SET SoLanDangNhapSai = CASE WHEN SoLanDangNhapSai >= @MaxFail THEN @MaxFail ELSE SoLanDangNhapSai + 1 END,
                KhoaDenLuc       = CASE WHEN SoLanDangNhapSai + 1 >= @MaxFail
                                        THEN DATEADD(MINUTE, @LockMinutes, SYSDATETIME())
                                        ELSE KhoaDenLuc END
            WHERE MaND = @MaND;
            """;

        return conn.ExecuteAsync(new CommandDefinition(
            failSql,
            new { MaND = maND, MaxFail = MaxFailedLoginAttempts, LockMinutes = LockoutDurationMinutes },
            transaction: tx,
            cancellationToken: ct));
    }

    private static Task<int> UpdateUserPasswordHashAsync(
        SqlConnection conn,
        SqlTransaction? tx,
        int maND,
        string matKhauHashMoi,
        CancellationToken ct)
    {
        const string sql = """
            UPDATE dbo.NguoiDung
            SET MatKhauHash       = @MatKhauHashMoi,
                BatBuocDoiMatKhau = 0,
                SoLanDangNhapSai  = 0,
                KhoaDenLuc        = NULL
            WHERE MaND = @MaND AND TrangThai = 1;
            """;

        return conn.ExecuteAsync(new CommandDefinition(
            sql, new { MaND = maND, MatKhauHashMoi = matKhauHashMoi }, transaction: tx, cancellationToken: ct));
    }

    private static async Task<bool> UsernameExistsAsync(
        SqlConnection conn,
        SqlTransaction tx,
        string tenDangNhap,
        CancellationToken ct)
    {
        int count = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.NguoiDung WHERE TenDangNhap = @TenDangNhap;",
            new { TenDangNhap = tenDangNhap },
            transaction: tx,
            cancellationToken: ct));
        return count > 0;
    }

    private static Task<int> InsertUserAsync(
        SqlConnection conn,
        SqlTransaction tx,
        string tenDangNhap,
        string matKhauHash,
        SaveNguoiDungRequest request,
        CancellationToken ct)
    {
        const string sql = """
            INSERT INTO dbo.NguoiDung (TenDangNhap, MatKhauHash, HoTen, SoDienThoai, VaiTro, TrangThai)
            VALUES (@TenDangNhap, @MatKhauHash, @HoTen, @SoDienThoai, @VaiTro, @TrangThai);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        return conn.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new
            {
                TenDangNhap = tenDangNhap,
                MatKhauHash = matKhauHash,
                HoTen = request.HoTen.Trim(),
                SoDienThoai = string.IsNullOrWhiteSpace(request.SoDienThoai) ? null : request.SoDienThoai.Trim(),
                request.VaiTro,
                request.TrangThai
            },
            transaction: tx,
            cancellationToken: ct));
    }

    private static Task<int> UpdateUserAsync(
        SqlConnection conn,
        SqlTransaction tx,
        int maND,
        string? matKhauHash,
        SaveNguoiDungRequest request,
        CancellationToken ct)
    {
        const string sql = """
            UPDATE dbo.NguoiDung
            SET HoTen            = @HoTen,
                SoDienThoai      = @SoDienThoai,
                VaiTro           = @VaiTro,
                TrangThai        = @TrangThai,
                MatKhauHash      = COALESCE(NULLIF(LTRIM(RTRIM(@MatKhauHash)), ''), MatKhauHash),
                SoLanDangNhapSai = CASE WHEN @TrangThai = 1 THEN 0 ELSE SoLanDangNhapSai END,
                KhoaDenLuc       = CASE WHEN @TrangThai = 1 THEN NULL ELSE KhoaDenLuc END
            WHERE MaND = @MaND;
            """;

        return conn.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                MaND = maND,
                HoTen = request.HoTen.Trim(),
                SoDienThoai = string.IsNullOrWhiteSpace(request.SoDienThoai) ? null : request.SoDienThoai.Trim(),
                request.VaiTro,
                request.TrangThai,
                MatKhauHash = matKhauHash
            },
            transaction: tx,
            cancellationToken: ct));
    }
}
