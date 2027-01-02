using Dapper;
using Seafood.Api.Domain;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public sealed class SqlOrderService : IOrderService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly IAuditLogService _audit;

    public SqlOrderService(IDbConnectionFactory dbFactory, IAuditLogService audit)
    {
        _dbFactory = dbFactory;
        _audit = audit;
    }

    public async Task<IReadOnlyList<HoaDonChoXuLyDto>> GetPendingQueueAsync(CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var rows = await conn.QueryAsync<HoaDonChoXuLyDto>(new CommandDefinition(
            """
            SELECT v.*, hd.NguoiNghiemThu AS MaNguoiNghiemThu, hd.NgayDuyet
            FROM dbo.vw_HoaDon_ChoXuLy v
            INNER JOIN dbo.HoaDon hd ON v.MaHD = hd.MaHD
            ORDER BY v.TrangThai DESC, v.NgayLap DESC;
            """,
            cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<HoaDonSummaryDto>> GetListAsync(DateTime? fromDate, DateTime? toDate, int? maKH, byte? trangThai, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT hd.MaHD, hd.SoHoaDon, hd.MaKH, kh.TenKH,
                   hd.MaNV, nd.HoTen AS TenNV, hd.LoaiDon, hd.NguoiGiaoHang,
                   hd.NgayLap, hd.NgayHoanTat, hd.TongTien, hd.TienTamThu,
                   hd.DaThanhToan, hd.ConNo, hd.HinhThucTT, hd.GhiChu,
                   hd.TrangThai, hd.LyDoTuChoi, hd.LyDoHuy
            FROM dbo.HoaDon hd
            INNER JOIN dbo.KhachHang    kh ON hd.MaKH = kh.MaKH
            INNER JOIN dbo.NguoiDung nd ON hd.MaNV = nd.MaND
            WHERE (@MaKH IS NULL OR hd.MaKH = @MaKH)
              AND (@TrangThai IS NULL OR hd.TrangThai = @TrangThai)
              AND (@FromDate IS NULL OR CAST(hd.NgayLap AS DATE) >= CAST(@FromDate AS DATE))
              AND (@ToDate   IS NULL OR CAST(hd.NgayLap AS DATE) <= CAST(@ToDate   AS DATE))
            ORDER BY hd.NgayLap DESC, hd.MaHD DESC;
            """;
        var rows = await conn.QueryAsync<HoaDonSummaryDto>(new CommandDefinition(
            sql, new { MaKH = maKH, TrangThai = trangThai, FromDate = fromDate, ToDate = toDate }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<HoaDonDetailDto?> GetDetailAsync(long maHD, bool includeCostPrice, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var costSelect = includeCostPrice ? "ct.GiaVonLucBan" : "CAST(NULL AS DECIMAL(18,0)) AS GiaVonLucBan";
        var sql = $"""
            SELECT hd.MaHD, hd.SoHoaDon, hd.MaKH, kh.TenKH,
                   hd.MaNV, nd.HoTen AS TenNV, hd.LoaiDon, hd.NguoiGiaoHang,
                   hd.NgayLap, hd.NgayHoanTat, hd.TongTien, hd.TienTamThu,
                   hd.DaThanhToan, hd.ConNo, hd.HinhThucTT, hd.GhiChu,
                   hd.TrangThai, hd.LyDoTuChoi, hd.LyDoHuy
            FROM dbo.HoaDon hd
            INNER JOIN dbo.KhachHang kh ON hd.MaKH = kh.MaKH
            INNER JOIN dbo.NguoiDung nd ON hd.MaNV = nd.MaND
            WHERE hd.MaHD = @MaHD;

            SELECT ct.MaCTHD, ct.MaHD, ct.MaMH, mh.MaSKU, mh.TenMH,
                   ct.SoLuongXuat, ct.SoLuongThucNhan, ct.SoLuongHoan,
                   ct.DonGiaBan, ct.LoaiGiaApDung, {costSelect}, ct.ThanhTienThucTe
            FROM dbo.ChiTietHoaDon ct
            INNER JOIN dbo.MatHang mh ON ct.MaMH = mh.MaMH
            WHERE ct.MaHD = @MaHD
            ORDER BY ct.MaCTHD;

            SELECT ls.MaLSNT, ls.MaHD, ls.LanThu, ls.HanhDong,
                   ls.NguoiThucHien, nd.HoTen AS TenNguoiThucHien,
                   ls.ThoiGian, ls.TongKgThucNhan, ls.TongKgHoan, ls.TienTamThu, ls.GhiChu
            FROM dbo.LichSuNghiemThu ls
            INNER JOIN dbo.NguoiDung nd ON ls.NguoiThucHien = nd.MaND
            WHERE ls.MaHD = @MaHD
            ORDER BY ls.LanThu DESC;

            SELECT xl.MaXLHH, xl.MaCTHD, xl.SoLuong, xl.HuongXuLy, xl.MaMHDich,
                   xl.GiaTriThietHai, xl.GhiChu, xl.NguoiXuLy, xl.NgayXuLy
            FROM dbo.XuLyHangHoan xl
            INNER JOIN dbo.ChiTietHoaDon ct ON xl.MaCTHD = ct.MaCTHD
            WHERE ct.MaHD = @MaHD
            ORDER BY xl.MaXLHH;
            """;

        await using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, new { MaHD = maHD }, cancellationToken: ct));
        var header = await multi.ReadSingleOrDefaultAsync<HoaDonSummaryDto>();
        if (header is null) return null;
        var items = (await multi.ReadAsync<ChiTietHoaDonDto>()).AsList();
        var history = (await multi.ReadAsync<LichSuNghiemThuDto>()).AsList();
        var returns = (await multi.ReadAsync<XuLyHangHoanDto>()).AsList();
        return new HoaDonDetailDto(header, items, history, returns);
    }

    public async Task<CreatedVoucherResponse> CreateAsync(int maNV, CreateHoaDonRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        return await PosOrderBusinessHandler.CreateOrderAsync(conn, maNV, request, ct);
    }

    public async Task InspectWholesaleAsync(int maNV, long maHD, NghiemThuRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        await OrderWorkflowHandler.InspectWholesaleAsync(conn, maNV, maHD, request, ct);
    }

    public async Task ApproveReturnAsync(int maChuSoHuu, long maHD, DuyetHoanHangRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        await OrderWorkflowHandler.ApproveReturnAsync(conn, maChuSoHuu, maHD, request, ct);

        await _audit.WriteAsync(
            maChuSoHuu, null, null, AuditModules.DonHang, "DUYET_HOAN_HANG", $"HD-{maHD}",
            $"Duyệt hoàn hàng hóa đơn #{maHD} (thanh toán chốt: {request.DaThanhToanChot:N0} VNĐ).",
            AuditLevels.Warn, ct);
    }

    public async Task RejectInspectionAsync(int maChuSoHuu, long maHD, TuChoiNghiemThuRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        await OrderWorkflowHandler.RejectInspectionAsync(conn, maChuSoHuu, maHD, request, ct);

        await _audit.WriteAsync(
            maChuSoHuu, null, null, AuditModules.DonHang, "TU_CHOI_NGHIEM_THU", $"HD-{maHD}",
            $"Từ chối nghiệm thu hóa đơn #{maHD}. Lý do: {request.LyDoTuChoi}",
            AuditLevels.Warn, ct);
    }

    public async Task CancelAsync(int maChuSoHuu, long maHD, CancelVoucherRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        await OrderWorkflowHandler.CancelOrderAsync(conn, maChuSoHuu, maHD, request, ct);

        await _audit.WriteAsync(
            maChuSoHuu, null, null, AuditModules.DonHang, "HUY_HOA_DON", $"HD-{maHD}",
            $"Hủy hóa đơn #{maHD}. Lý do: {request.LyDoHuy}",
            AuditLevels.Warn, ct);
    }
}
