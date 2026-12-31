using Dapper;
using Microsoft.Data.SqlClient;
using Seafood.Api.Common;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Domain;

/// <summary>
/// Xử lý logic nghiệp vụ C# cho phân hệ Hàng hóa, Kho bể, Nhóm hàng &amp; Bảng giá đầu ngày (Ctrl + 2).
/// Thay thế 5 Stored Procedures: usp_LuuKhoBe_ChuSoHuu, usp_LuuNhomHang_ChuSoHuu,
/// usp_TaoMatHangMoi_ChuSoHuu, usp_CapNhatMatHang_ChuSoHuu, usp_CapNhatBangGia_ChuSoHuu.
/// </summary>
public static class CatalogBusinessHandler
{
    public static async Task<int> SaveKhoBeAsync(
        SqlConnection conn,
        int maChuSoHuu,
        SaveKhoBeRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.TenBe))
        {
            throw new BusinessException("INVALID_TANK_NAME", "Tên kho bể không được để trống.", 400);
        }

        await conn.OpenAsync(ct);

        await VoucherAndLedgerHelper.EnsureOwnerActiveAsync(
            conn, null, maChuSoHuu,
            "Chỉ Chủ sở hữu mới có quyền quản lý danh mục bể chứa.", ct);

        string tenBe = request.TenBe.Trim();
        string? moTa = string.IsNullOrWhiteSpace(request.MoTa) ? null : request.MoTa.Trim();

        if (request.MaBe is null)
        {
            const string insertSql = """
                INSERT INTO dbo.KhoBe (TenBe, MoTa, TrangThai)
                VALUES (@TenBe, @MoTa, @TrangThai);
                SELECT CAST(SCOPE_IDENTITY() AS INT);
                """;

            return await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                insertSql, new { TenBe = tenBe, MoTa = moTa, request.TrangThai }, cancellationToken: ct));
        }

        const string updateSql = """
            UPDATE dbo.KhoBe
            SET TenBe = @TenBe, MoTa = @MoTa, TrangThai = @TrangThai
            WHERE MaBe = @MaBe;
            """;

        int rows = await conn.ExecuteAsync(new CommandDefinition(
            updateSql, new { MaBe = request.MaBe.Value, TenBe = tenBe, MoTa = moTa, request.TrangThai }, cancellationToken: ct));

        if (rows == 0)
        {
            throw new BusinessException("RESOURCE_NOT_FOUND", "Kho bể không tồn tại.", 404);
        }

        return request.MaBe.Value;
    }

    public static async Task<int> SaveNhomHangAsync(
        SqlConnection conn,
        int maChuSoHuu,
        SaveNhomHangRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.TenNhom))
        {
            throw new BusinessException("INVALID_CATEGORY_NAME", "Tên nhóm hàng không được để trống.", 400);
        }

        if (request.NguongKgGiaSi is <= 0)
        {
            throw new BusinessException("INVALID_WHOLESALE_THRESHOLD", "Ngưỡng giảm (kg) phải lớn hơn 0 (hoặc để trống).", 400);
        }

        if (request.PhanTramGiamGia < 0m || request.PhanTramGiamGia > 100m)
        {
            throw new BusinessException("INVALID_DISCOUNT_PERCENT", "Phần trăm giảm giá của nhóm hàng phải nằm trong khoảng từ 0% đến 100%.", 400);
        }

        await conn.OpenAsync(ct);

        await VoucherAndLedgerHelper.EnsureOwnerActiveAsync(
            conn, null, maChuSoHuu,
            "Chỉ Chủ sở hữu mới có quyền quản lý nhóm hàng.", ct);

        string tenNhom = request.TenNhom.Trim();
        string? moTa = string.IsNullOrWhiteSpace(request.MoTa) ? null : request.MoTa.Trim();
        decimal phanTramGiamGia = Math.Round(request.PhanTramGiamGia, 2, MidpointRounding.AwayFromZero);

        if (request.MaNhom is null)
        {
            const string insertSql = """
                INSERT INTO dbo.NhomHang (TenNhom, NguongKgGiaSi, PhanTramGiamGia, MoTa, TrangThai)
                VALUES (@TenNhom, @NguongKgGiaSi, @PhanTramGiamGia, @MoTa, @TrangThai);
                SELECT CAST(SCOPE_IDENTITY() AS INT);
                """;

            return await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                insertSql,
                new { TenNhom = tenNhom, request.NguongKgGiaSi, PhanTramGiamGia = phanTramGiamGia, MoTa = moTa, request.TrangThai },
                cancellationToken: ct));
        }

        const string updateSql = """
            UPDATE dbo.NhomHang
            SET TenNhom = @TenNhom, NguongKgGiaSi = @NguongKgGiaSi, PhanTramGiamGia = @PhanTramGiamGia, MoTa = @MoTa, TrangThai = @TrangThai
            WHERE MaNhom = @MaNhom;
            """;

        int rows = await conn.ExecuteAsync(new CommandDefinition(
            updateSql,
            new { MaNhom = request.MaNhom.Value, TenNhom = tenNhom, request.NguongKgGiaSi, PhanTramGiamGia = phanTramGiamGia, MoTa = moTa, request.TrangThai },
            cancellationToken: ct));

        if (rows == 0)
        {
            throw new BusinessException("RESOURCE_NOT_FOUND", "Nhóm hàng không tồn tại.", 404);
        }

        return request.MaNhom.Value;
    }

    public static async Task<int> CreateMatHangAsync(
        SqlConnection conn,
        int maChuSoHuu,
        CreateMatHangRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.MaSKU) || string.IsNullOrWhiteSpace(request.TenMH))
        {
            throw new BusinessException("BUSINESS_RULE_50112", "Mã SKU và tên mặt hàng không được để trống.", 400);
        }

        if (request.NguongTonToiThieu < 0)
        {
            throw new BusinessException("BUSINESS_RULE_50111", "Ngưỡng tồn tối thiểu không được âm.", 400);
        }

        if (request.GiaThuMua < 0 || request.GiaBanSi <= 0 || request.GiaBanLe <= 0)
        {
            throw new BusinessException("BUSINESS_RULE_50014", "Giá bán sỉ/lẻ phải > 0 và giá thu mua không được âm.", 400);
        }

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            await VoucherAndLedgerHelper.EnsureOwnerActiveAsync(
                conn, tx, maChuSoHuu,
                "Chỉ Chủ sở hữu mới có quyền tạo mặt hàng mới.", ct);

            const string insertProductSql = """
                INSERT INTO dbo.MatHang (
                    MaSKU, TenMH, MaNhom, MaBe, NguongTonToiThieu,
                    GiaThuMua, GiaBanSi, GiaBanLe
                )
                VALUES (
                    @MaSKU, @TenMH, @MaNhom, @MaBe, @NguongTonToiThieu,
                    @GiaThuMua, @GiaBanSi, @GiaBanLe
                );
                SELECT CAST(SCOPE_IDENTITY() AS INT);
                """;

            int maMH = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                insertProductSql,
                new
                {
                    MaSKU = request.MaSKU.Trim(),
                    TenMH = request.TenMH.Trim(),
                    request.MaNhom,
                    request.MaBe,
                    request.NguongTonToiThieu,
                    request.GiaThuMua,
                    request.GiaBanSi,
                    request.GiaBanLe
                },
                transaction: tx,
                cancellationToken: ct));

            const string insertPriceHistorySql = """
                INSERT INTO dbo.LichSuBangGia (MaMH, GiaThuMua, GiaBanSi, GiaBanLe, NguoiCapNhat)
                VALUES (@MaMH, @GiaThuMua, @GiaBanSi, @GiaBanLe, @NguoiCapNhat);
                """;

            await conn.ExecuteAsync(new CommandDefinition(
                insertPriceHistorySql,
                new
                {
                    MaMH = maMH,
                    request.GiaThuMua,
                    request.GiaBanSi,
                    request.GiaBanLe,
                    NguoiCapNhat = maChuSoHuu
                },
                transaction: tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
            return maMH;
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public static async Task UpdateMatHangAsync(
        SqlConnection conn,
        int maChuSoHuu,
        int maMH,
        UpdateMatHangRequest request,
        CancellationToken ct = default)
    {
        if (request.NguongTonToiThieu < 0)
        {
            throw new BusinessException("BUSINESS_RULE_50111", "Ngưỡng tồn tối thiểu không được âm.", 400);
        }

        if (string.IsNullOrWhiteSpace(request.MaSKU) || string.IsNullOrWhiteSpace(request.TenMH))
        {
            throw new BusinessException("BUSINESS_RULE_50112", "Mã SKU và tên mặt hàng không được để trống.", 400);
        }

        await conn.OpenAsync(ct);

        await VoucherAndLedgerHelper.EnsureOwnerActiveAsync(
            conn, null, maChuSoHuu,
            "Chỉ Chủ sở hữu mới có quyền cập nhật thông tin mặt hàng.", ct);

        if (request.TrangThai)
        {
            int nhomExists = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM dbo.NhomHang WHERE MaNhom = @MaNhom AND TrangThai = 1;",
                new { request.MaNhom },
                cancellationToken: ct));

            if (nhomExists == 0)
            {
                throw new BusinessException("BUSINESS_RULE_50114", "Nhóm hàng không tồn tại hoặc đã ngưng sử dụng.", 400);
            }

            if (request.MaBe.HasValue)
            {
                int beExists = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(1) FROM dbo.KhoBe WHERE MaBe = @MaBe AND TrangThai = 1;",
                    new { MaBe = request.MaBe.Value },
                    cancellationToken: ct));

                if (beExists == 0)
                {
                    throw new BusinessException("BUSINESS_RULE_50115", "Kho bể không tồn tại hoặc đã ngưng sử dụng.", 400);
                }
            }
        }

        const string updateSql = """
            UPDATE dbo.MatHang
            SET MaSKU             = @MaSKU,
                TenMH             = @TenMH,
                MaNhom            = @MaNhom,
                MaBe              = @MaBe,
                NguongTonToiThieu = @NguongTonToiThieu,
                TrangThai         = @TrangThai
            WHERE MaMH = @MaMH;
            """;

        int rows = await conn.ExecuteAsync(new CommandDefinition(
            updateSql,
            new
            {
                MaMH = maMH,
                MaSKU = request.MaSKU.Trim(),
                TenMH = request.TenMH.Trim(),
                request.MaNhom,
                request.MaBe,
                request.NguongTonToiThieu,
                request.TrangThai
            },
            cancellationToken: ct));

        if (rows == 0)
        {
            throw new BusinessException("RESOURCE_NOT_FOUND", "Mặt hàng không tồn tại.", 404);
        }
    }

    public static async Task UpdatePriceAsync(
        SqlConnection conn,
        int maChuSoHuu,
        int maMH,
        UpdatePriceRequest request,
        CancellationToken ct = default)
    {
        if (request.GiaThuMua < 0 || request.GiaBanSi <= 0 || request.GiaBanLe <= 0)
        {
            throw new BusinessException("BUSINESS_RULE_50016", "Giá bán sỉ/lẻ phải > 0 và giá thu mua không được âm.", 400);
        }

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            await VoucherAndLedgerHelper.EnsureOwnerActiveAsync(
                conn, tx, maChuSoHuu,
                "Chỉ Chủ sở hữu mới có quyền cập nhật bảng giá.", ct);

            const string updatePriceSql = """
                UPDATE dbo.MatHang
                SET GiaThuMua = @GiaThuMua, GiaBanSi = @GiaBanSi, GiaBanLe = @GiaBanLe
                WHERE MaMH = @MaMH;
                """;

            int rows = await conn.ExecuteAsync(new CommandDefinition(
                updatePriceSql,
                new { MaMH = maMH, request.GiaThuMua, request.GiaBanSi, request.GiaBanLe },
                transaction: tx,
                cancellationToken: ct));

            if (rows == 0)
            {
                throw new BusinessException("RESOURCE_NOT_FOUND", "Mặt hàng không tồn tại.", 404);
            }

            const string insertHistorySql = """
                INSERT INTO dbo.LichSuBangGia (MaMH, GiaThuMua, GiaBanSi, GiaBanLe, NguoiCapNhat)
                VALUES (@MaMH, @GiaThuMua, @GiaBanSi, @GiaBanLe, @NguoiCapNhat);
                """;

            await conn.ExecuteAsync(new CommandDefinition(
                insertHistorySql,
                new
                {
                    MaMH = maMH,
                    request.GiaThuMua,
                    request.GiaBanSi,
                    request.GiaBanLe,
                    NguoiCapNhat = maChuSoHuu
                },
                transaction: tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
