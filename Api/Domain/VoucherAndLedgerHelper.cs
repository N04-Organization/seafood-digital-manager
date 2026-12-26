using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using Seafood.Api.Common;

namespace Seafood.Api.Domain;

/// <summary>
/// Bộ helper nghiệp vụ C# thay thế các Stored Procedure nội bộ (sinh số chứng từ, kiểm tra quyền, ghi sổ thu &amp; công nợ).
/// Luôn chạy trong cùng SqlTransaction của nghiệp vụ gọi để bảo đảm tính nguyên tử và chống deadlock.
/// </summary>
public static class VoucherAndLedgerHelper
{
    public static async Task EnsureOwnerActiveAsync(
        SqlConnection conn,
        SqlTransaction? tx,
        int maChuSoHuu,
        string forbiddenMessage,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT COUNT(1)
            FROM dbo.NguoiDung
            WHERE MaND = @MaND AND VaiTro = 'ChuSoHuu' AND TrangThai = 1;
            """;

        int count = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            sql, new { MaND = maChuSoHuu }, transaction: tx, cancellationToken: ct));

        if (count == 0)
        {
            throw new BusinessException("FORBIDDEN_ACTION", forbiddenMessage, 403);
        }
    }

    public static async Task EnsureUserActiveAsync(
        SqlConnection conn,
        SqlTransaction? tx,
        int maND,
        string errorMessage,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT COUNT(1)
            FROM dbo.NguoiDung
            WHERE MaND = @MaND AND TrangThai = 1;
            """;

        int count = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            sql, new { MaND = maND }, transaction: tx, cancellationToken: ct));

        if (count == 0)
        {
            throw new BusinessException("BUSINESS_RULE_50043", errorMessage, 400);
        }
    }

    private sealed class VoucherCounterRow
    {
        public int SoMoi { get; set; }
        public DateTime Ngay { get; set; }
    }

    /// <summary>
    /// Sinh số chứng từ nguyên tử theo ngày (thay thế dbo.usp_Internal_SinhSoChungTu).
    /// Định dạng: {LoaiChungTu}{yyyyMMdd}-{0001} (tự mở rộng chữ số nếu vượt 9999).
    /// </summary>
    public static async Task<string> SinhSoChungTuAsync(
        SqlConnection conn,
        SqlTransaction tx,
        string loaiChungTu,
        CancellationToken ct = default)
    {
        const string sql = """
            DECLARE @HomNay DATE = CAST(SYSDATETIME() AS DATE);
            DECLARE @KetQua TABLE (SoMoi INT);

            MERGE dbo.BoDemChungTu WITH (HOLDLOCK) AS target
            USING (SELECT @LoaiChungTu AS LoaiChungTu, @HomNay AS Ngay) AS src
               ON target.LoaiChungTu = src.LoaiChungTu AND target.Ngay = src.Ngay
            WHEN MATCHED THEN
                UPDATE SET SoHienTai = target.SoHienTai + 1
            WHEN NOT MATCHED THEN
                INSERT (LoaiChungTu, Ngay, SoHienTai) VALUES (src.LoaiChungTu, src.Ngay, 1)
            OUTPUT inserted.SoHienTai INTO @KetQua(SoMoi);

            SELECT TOP 1 SoMoi, @HomNay AS Ngay FROM @KetQua;
            """;

        VoucherCounterRow row = await conn.QuerySingleAsync<VoucherCounterRow>(new CommandDefinition(
            sql, new { LoaiChungTu = loaiChungTu }, transaction: tx, cancellationToken: ct));

        string chuoiSo = row.SoMoi < 10000
            ? row.SoMoi.ToString("D4")
            : row.SoMoi.ToString();

        return $"{loaiChungTu}{row.Ngay:yyyyMMdd}-{chuoiSo}";
    }

    /// <summary>
    /// Ghi nhận Phiếu thu, Công nợ Khách hàng và Sổ cái SoCongNo khi Hóa đơn hoàn tất
    /// (thay thế dbo.usp_Internal_GhiNhanThuVaCongNoKH).
    /// Thứ tự khóa nhất quán: KhachHang TRƯỚC -> BoDemChungTu ('PT') SAU để triệt tiêu AB-BA deadlock.
    /// </summary>
    public static async Task GhiNhanThuVaCongNoKhachHangAsync(
        SqlConnection conn,
        SqlTransaction tx,
        long maHD,
        string soHoaDon,
        int maKH,
        string loaiDon,
        int maNV,
        decimal tongTien,
        decimal daThanhToan,
        string? hinhThucTT,
        string ghiChuThu,
        CancellationToken ct = default)
    {
        if (tongTien <= 0)
        {
            return;
        }

        decimal conNo = tongTien - daThanhToan;
        decimal duNoCu = 0;

        // 1. Khóa & cập nhật KhachHang TRƯỚC
        if (string.Equals(loaiDon, "BanSi", StringComparison.Ordinal))
        {
            const string updateDebtSql = """
                DECLARE @LogNo TABLE (DuNoTruoc DECIMAL(18,0));

                UPDATE dbo.KhachHang
                SET DuNoPhaiThu = DuNoPhaiThu + @ConNo
                OUTPUT deleted.DuNoPhaiThu INTO @LogNo
                WHERE MaKH = @MaKH;

                SELECT TOP 1 DuNoTruoc FROM @LogNo;
                """;

            duNoCu = await conn.ExecuteScalarAsync<decimal>(new CommandDefinition(
                updateDebtSql, new { MaKH = maKH, ConNo = conNo }, transaction: tx, cancellationToken: ct));

            const string insertInvoiceLedgerSql = """
                INSERT INTO dbo.SoCongNo (
                    MaKH, MaNCC, LoaiGiaoDich, SoChungTu,
                    DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien
                )
                VALUES (
                    @MaKH, NULL, 'HOA_DON', @SoChungTu,
                    @DuNoTruoc, @PhatSinhTang, 0, @DuNoSau, @NguoiThucHien
                );
                """;

            await conn.ExecuteAsync(new CommandDefinition(
                insertInvoiceLedgerSql,
                new
                {
                    MaKH = maKH,
                    SoChungTu = soHoaDon,
                    DuNoTruoc = duNoCu,
                    PhatSinhTang = tongTien,
                    DuNoSau = duNoCu + tongTien,
                    NguoiThucHien = maNV
                },
                transaction: tx,
                cancellationToken: ct));
        }

        // 2. Sinh số chứng từ PT & ghi Phiếu thu SAU
        if (daThanhToan > 0)
        {
            string soPT = await SinhSoChungTuAsync(conn, tx, "PT", ct);

            const string insertReceiptSql = """
                INSERT INTO dbo.PhieuThu (
                    SoPhieuThu, MaKH, MaHD, MaNV, SoTien, HinhThucTT, GhiChu, TrangThai
                )
                VALUES (
                    @SoPhieuThu, @MaKH, @MaHD, @MaNV, @SoTien, @HinhThucTT, @GhiChu, 1
                );
                """;

            await conn.ExecuteAsync(new CommandDefinition(
                insertReceiptSql,
                new
                {
                    SoPhieuThu = soPT,
                    MaKH = maKH,
                    MaHD = maHD,
                    MaNV = maNV,
                    SoTien = daThanhToan,
                    HinhThucTT = hinhThucTT,
                    GhiChu = ghiChuThu
                },
                transaction: tx,
                cancellationToken: ct));

            if (string.Equals(loaiDon, "BanSi", StringComparison.Ordinal))
            {
                const string insertReceiptLedgerSql = """
                    INSERT INTO dbo.SoCongNo (
                        MaKH, MaNCC, LoaiGiaoDich, SoChungTu,
                        DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien
                    )
                    VALUES (
                        @MaKH, NULL, 'PHIEU_THU', @SoChungTu,
                        @DuNoTruoc, 0, @PhatSinhGiam, @DuNoSau, @NguoiThucHien
                    );
                    """;

                await conn.ExecuteAsync(new CommandDefinition(
                    insertReceiptLedgerSql,
                    new
                    {
                        MaKH = maKH,
                        SoChungTu = soPT,
                        DuNoTruoc = duNoCu + tongTien,
                        PhatSinhGiam = daThanhToan,
                        DuNoSau = duNoCu + conNo,
                        NguoiThucHien = maNV
                    },
                    transaction: tx,
                    cancellationToken: ct));
            }
        }
    }
}
