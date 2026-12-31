using Dapper;
using Microsoft.Data.SqlClient;
using Seafood.Api.Common;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Domain;

/// <summary>
/// Xử lý logic nghiệp vụ C# cho phân hệ Đối tác (Khách hàng &amp; Nhà cung cấp).
/// Thay thế hoàn toàn các Stored Procedures: usp_LuuKhachHang, usp_LuuKhachHang_ChuSoHuu và usp_LuuNhaCungCap.
/// </summary>
public static class PartnerBusinessHandler
{
    private sealed class CustomerLockRow
    {
        public string LoaiKhachHang { get; set; } = string.Empty;
        public bool LaMacDinh { get; set; }
        public decimal DuNoPhaiThu { get; set; }
    }

    public static async Task<int> SaveKhachHangStaffAsync(
        SqlConnection conn,
        SaveKhachHangRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.TenKH))
            throw new BusinessException("INVALID_CUSTOMER_NAME", "Tên khách hàng không được để trống.", 400);

        string tenKH = request.TenKH.Trim();
        string loaiKH = string.IsNullOrWhiteSpace(request.LoaiKhachHang) ? string.Empty : request.LoaiKhachHang.Trim();
        string? soDienThoai = NormalizePhone(request.SoDienThoai);

        await conn.OpenAsync(ct);

        if (request.MaKH is null)
        {
            if (!string.Equals(loaiKH, CustomerTypes.KhachLe, StringComparison.Ordinal))
                throw new BusinessException("FORBIDDEN_ACTION",
                    "Nhân viên chỉ được thêm Khách lẻ. Việc thêm Đại lý / Nhà hàng thuộc quyền Chủ sở hữu.", 403);

            const string insertSql = """
                INSERT INTO dbo.KhachHang (TenKH, LoaiKhachHang, SoDienThoai, DiaChi, TrangThai)
                VALUES (@TenKH, 'KhachLe', @SoDienThoai, @DiaChi, @TrangThai);
                SELECT CAST(SCOPE_IDENTITY() AS INT);
                """;

            return await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                insertSql,
                new
                {
                    TenKH = tenKH,
                    SoDienThoai = soDienThoai,
                    request.DiaChi,
                    request.TrangThai
                },
                cancellationToken: ct));
        }

        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);
        try
        {
            const string selectSql = """
                SELECT LoaiKhachHang, LaMacDinh
                FROM dbo.KhachHang WITH (UPDLOCK, ROWLOCK)
                WHERE MaKH = @MaKH;
                """;

            var existing = await conn.QuerySingleOrDefaultAsync<CustomerLockRow>(new CommandDefinition(
                selectSql, new { MaKH = request.MaKH.Value }, transaction: tx, cancellationToken: ct));

            if (existing is null)
                throw new BusinessException("RESOURCE_NOT_FOUND", "Khách hàng không tồn tại.", 404);

            if (existing.LaMacDinh)
                throw new BusinessException("BUSINESS_RULE_50011",
                    "Không được phép chỉnh sửa bản ghi hệ thống Khách lẻ vãng lai.", 400);

            if (!string.Equals(existing.LoaiKhachHang, CustomerTypes.KhachLe, StringComparison.Ordinal)
                || !string.Equals(loaiKH, CustomerTypes.KhachLe, StringComparison.Ordinal))
            {
                throw new BusinessException("FORBIDDEN_ACTION",
                    "Nhân viên không được chỉnh sửa Đại lý / Nhà hàng hoặc thay đổi loại khách hàng.", 403);
            }

            const string updateSql = """
                UPDATE dbo.KhachHang
                SET TenKH = @TenKH,
                    SoDienThoai = @SoDienThoai,
                    DiaChi = @DiaChi,
                    TrangThai = @TrangThai
                WHERE MaKH = @MaKH;
                """;

            await conn.ExecuteAsync(new CommandDefinition(
                updateSql,
                new
                {
                    MaKH = request.MaKH.Value,
                    TenKH = tenKH,
                    SoDienThoai = soDienThoai,
                    request.DiaChi,
                    request.TrangThai
                },
                transaction: tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
            return request.MaKH.Value;
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public static async Task<int> SaveKhachHangOwnerAsync(
        SqlConnection conn,
        int maChuSoHuu,
        SaveKhachHangRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.TenKH))
            throw new BusinessException("INVALID_CUSTOMER_NAME", "Tên khách hàng không được để trống.", 400);

        string tenKH = request.TenKH.Trim();
        string loaiKH = string.IsNullOrWhiteSpace(request.LoaiKhachHang) ? string.Empty : request.LoaiKhachHang.Trim();
        string? soDienThoai = NormalizePhone(request.SoDienThoai);

        if (loaiKH is not (CustomerTypes.DaiLy or CustomerTypes.NhaHang or CustomerTypes.KhachLe))
            throw new BusinessException("BUSINESS_RULE_50109",
                "Loại khách hàng không hợp lệ (chỉ nhận DaiLy, NhaHang hoặc KhachLe).", 400);

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);
        try
        {
            await VoucherAndLedgerHelper.EnsureOwnerActiveAsync(
                conn, tx, maChuSoHuu,
                "Chỉ Chủ sở hữu mới có quyền quản lý Đại lý / Nhà hàng.", ct);

            if (request.MaKH is null)
            {
                const string insertSql = """
                    INSERT INTO dbo.KhachHang (TenKH, LoaiKhachHang, SoDienThoai, DiaChi, TrangThai)
                    VALUES (@TenKH, @LoaiKhachHang, @SoDienThoai, @DiaChi, @TrangThai);
                    SELECT CAST(SCOPE_IDENTITY() AS INT);
                    """;

                int newId = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                    insertSql,
                    new
                    {
                        TenKH = tenKH,
                        LoaiKhachHang = loaiKH,
                        SoDienThoai = soDienThoai,
                        request.DiaChi,
                        request.TrangThai
                    },
                    transaction: tx,
                    cancellationToken: ct));

                await tx.CommitAsync(ct);
                return newId;
            }

            const string selectSql = """
                SELECT LoaiKhachHang, LaMacDinh, DuNoPhaiThu
                FROM dbo.KhachHang WITH (UPDLOCK, ROWLOCK)
                WHERE MaKH = @MaKH;
                """;

            var existing = await conn.QuerySingleOrDefaultAsync<CustomerLockRow>(new CommandDefinition(
                selectSql, new { MaKH = request.MaKH.Value }, transaction: tx, cancellationToken: ct));

            if (existing is null)
                throw new BusinessException("RESOURCE_NOT_FOUND", "Khách hàng không tồn tại.", 404);

            if (existing.LaMacDinh)
                throw new BusinessException("BUSINESS_RULE_50011",
                    "Không được phép chỉnh sửa bản ghi hệ thống Khách lẻ vãng lai.", 400);

            bool laNhomSiCu = existing.LoaiKhachHang is CustomerTypes.DaiLy or CustomerTypes.NhaHang;
            bool laNhomSiMoi = loaiKH is CustomerTypes.DaiLy or CustomerTypes.NhaHang;

            if (laNhomSiCu != laNhomSiMoi)
            {
                bool hasHistory = existing.DuNoPhaiThu > 0;
                if (!hasHistory)
                {
                    const string checkHistorySql = """
                        SELECT CASE
                            WHEN EXISTS (SELECT 1 FROM dbo.HoaDon WHERE MaKH = @MaKH AND TrangThai IN (1, 2, 3))
                              OR EXISTS (SELECT 1 FROM dbo.SoCongNo WHERE MaKH = @MaKH)
                            THEN 1 ELSE 0
                        END;
                        """;
                    hasHistory = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                        checkHistorySql, new { MaKH = request.MaKH.Value }, transaction: tx, cancellationToken: ct)) == 1;
                }

                if (hasHistory)
                    throw new BusinessException("BUSINESS_RULE_50110",
                        "Không thể chuyển đổi giữa Khách lẻ và Đại lý/Nhà hàng khi khách hàng đã có hóa đơn hoặc công nợ.", 400);
            }

            const string updateSql = """
                UPDATE dbo.KhachHang
                SET TenKH = @TenKH,
                    LoaiKhachHang = @LoaiKhachHang,
                    SoDienThoai = @SoDienThoai,
                    DiaChi = @DiaChi,
                    TrangThai = @TrangThai
                WHERE MaKH = @MaKH;
                """;

            await conn.ExecuteAsync(new CommandDefinition(
                updateSql,
                new
                {
                    MaKH = request.MaKH.Value,
                    TenKH = tenKH,
                    LoaiKhachHang = loaiKH,
                    SoDienThoai = soDienThoai,
                    request.DiaChi,
                    request.TrangThai
                },
                transaction: tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
            return request.MaKH.Value;
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public static async Task<int> SaveNhaCungCapAsync(
        SqlConnection conn,
        SaveNhaCungCapRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.TenNCC))
            throw new BusinessException("INVALID_SUPPLIER_NAME", "Tên nhà cung cấp không được để trống.", 400);

        string tenNCC = request.TenNCC.Trim();
        string loaiNCC = string.IsNullOrWhiteSpace(request.LoaiNCC) ? string.Empty : request.LoaiNCC.Trim();
        if (loaiNCC is not ("ThuongLai" or "HoNuoi"))
            throw new BusinessException("INVALID_SUPPLIER_TYPE",
                "Loại nhà cung cấp không hợp lệ (chỉ nhận ThuongLai hoặc HoNuoi).", 400);

        string? soDienThoai = NormalizePhone(request.SoDienThoai);

        await conn.OpenAsync(ct);

        if (request.MaNCC is null)
        {
            const string insertSql = """
                INSERT INTO dbo.NhaCungCap (TenNCC, LoaiNCC, SoDienThoai, DiaChi, SoTaiKhoan, NganHang, TrangThai)
                VALUES (@TenNCC, @LoaiNCC, @SoDienThoai, @DiaChi, @SoTaiKhoan, @NganHang, @TrangThai);
                SELECT CAST(SCOPE_IDENTITY() AS INT);
                """;

            return await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                insertSql,
                new
                {
                    TenNCC = tenNCC,
                    LoaiNCC = loaiNCC,
                    SoDienThoai = soDienThoai,
                    request.DiaChi,
                    request.SoTaiKhoan,
                    request.NganHang,
                    request.TrangThai
                },
                cancellationToken: ct));
        }

        const string updateSql = """
            UPDATE dbo.NhaCungCap
            SET TenNCC = @TenNCC,
                LoaiNCC = @LoaiNCC,
                SoDienThoai = @SoDienThoai,
                DiaChi = @DiaChi,
                SoTaiKhoan = @SoTaiKhoan,
                NganHang = @NganHang,
                TrangThai = @TrangThai
            WHERE MaNCC = @MaNCC;
            """;

        int affected = await conn.ExecuteAsync(new CommandDefinition(
            updateSql,
            new
            {
                MaNCC = request.MaNCC.Value,
                TenNCC = tenNCC,
                LoaiNCC = loaiNCC,
                SoDienThoai = soDienThoai,
                request.DiaChi,
                request.SoTaiKhoan,
                request.NganHang,
                request.TrangThai
            },
            cancellationToken: ct));

        if (affected == 0)
            throw new BusinessException("RESOURCE_NOT_FOUND", "Nhà cung cấp không tồn tại.", 404);

        return request.MaNCC.Value;
    }

    private static string? NormalizePhone(string? raw)
        => string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();
}
