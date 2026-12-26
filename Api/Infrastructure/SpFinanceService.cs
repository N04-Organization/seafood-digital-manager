using System.Data;
using Dapper;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public sealed class SpFinanceService : IFinanceService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly IAuditLogService _audit;

    public SpFinanceService(IDbConnectionFactory dbFactory, IAuditLogService audit)
    {
        _dbFactory = dbFactory;
        _audit = audit;
    }

    public async Task<CreatedVoucherResponse> CollectCustomerDebtAsync(int maNV, LapPhieuThuNoRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var p = new DynamicParameters();
        p.Add("@MaKH", request.MaKH);
        p.Add("@MaNV", maNV);
        p.Add("@SoTien", request.SoTien);
        p.Add("@HinhThucTT", request.HinhThucTT);
        p.Add("@GhiChu", request.GhiChu);
        p.Add("@MaPT_Out", dbType: DbType.Int64, direction: ParameterDirection.Output);
        p.Add("@SoPhieuThu_Out", dbType: DbType.String, size: 30, direction: ParameterDirection.Output);

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_LapPhieuThuNo", p, commandType: CommandType.StoredProcedure, cancellationToken: ct));

        return new CreatedVoucherResponse(p.Get<long>("@MaPT_Out"), p.Get<string>("@SoPhieuThu_Out"));
    }

    public async Task<CreatedVoucherResponse> PaySupplierDebtAsync(int maNV, LapPhieuChiTraNoRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var p = new DynamicParameters();
        p.Add("@MaNCC", request.MaNCC);
        p.Add("@MaNV", maNV);
        p.Add("@SoTien", request.SoTien);
        p.Add("@HinhThucTT", request.HinhThucTT);
        p.Add("@GhiChu", request.GhiChu);
        p.Add("@MaPC_Out", dbType: DbType.Int64, direction: ParameterDirection.Output);
        p.Add("@SoPhieuChi_Out", dbType: DbType.String, size: 30, direction: ParameterDirection.Output);

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_LapPhieuChiTraNo", p, commandType: CommandType.StoredProcedure, cancellationToken: ct));

        return new CreatedVoucherResponse(p.Get<long>("@MaPC_Out"), p.Get<string>("@SoPhieuChi_Out"));
    }

    public async Task CancelCashVoucherAsync(int maChuSoHuu, HuyPhieuThuChiRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_HuyPhieuThuChi_ChuSoHuu",
            new { request.LoaiPhieu, request.MaPhieu, MaChuSoHuu = maChuSoHuu, request.LyDoHuy },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct));

        await _audit.WriteAsync(
            maChuSoHuu, null, null, AuditModules.CongNo, "HUY_PHIEU_THU_CHI",
            $"{request.LoaiPhieu}-{request.MaPhieu}",
            $"Hủy phiếu {request.LoaiPhieu} #{request.MaPhieu}. Lý do: {request.LyDoHuy}",
            AuditLevels.Warn, ct);
    }

    public async Task ConfirmVietQrStatementAsync(int maChuSoHuu, long maPT, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_XacNhanSaoKeVietQR_ChuSoHuu",
            new { MaPT = maPT, MaChuSoHuu = maChuSoHuu },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<SoQuyNgayDto>> GetDailyCashbookAsync(DateTime? fromDate, DateTime? toDate, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT * FROM dbo.vw_SoQuyTienMat_Ngay
            WHERE (@FromDate IS NULL OR Ngay >= CAST(@FromDate AS DATE))
              AND (@ToDate   IS NULL OR Ngay <= CAST(@ToDate   AS DATE))
            ORDER BY Ngay DESC;
            """;
        var rows = await conn.QueryAsync<SoQuyNgayDto>(new CommandDefinition(
            sql, new { FromDate = fromDate, ToDate = toDate }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<PhieuThuDto>> GetReceiptsAsync(DateTime? fromDate, DateTime? toDate, int? maKH, byte? trangThai, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT TOP (300)
                   pt.MaPT, pt.SoPhieuThu, pt.MaKH, kh.TenKH,
                   pt.MaHD, hd.SoHoaDon,
                   pt.MaNV, nv.HoTen AS NguoiLap,
                   pt.NgayThu, pt.SoTien, pt.HinhThucTT,
                   pt.DaXacNhanSaoKe, pt.NgayXacNhanSaoKe,
                   pt.GhiChu, pt.TrangThai, pt.LyDoHuy
            FROM dbo.PhieuThu pt
            INNER JOIN dbo.KhachHang kh ON pt.MaKH = kh.MaKH
            INNER JOIN dbo.NguoiDung nv ON pt.MaNV = nv.MaND
            LEFT  JOIN dbo.HoaDon    hd ON pt.MaHD = hd.MaHD
            WHERE (@FromDate IS NULL OR CAST(pt.NgayThu AS DATE) >= CAST(@FromDate AS DATE))
              AND (@ToDate   IS NULL OR CAST(pt.NgayThu AS DATE) <= CAST(@ToDate   AS DATE))
              AND (@MaKH     IS NULL OR pt.MaKH = @MaKH)
              AND (@TrangThai IS NULL OR pt.TrangThai = @TrangThai)
            ORDER BY pt.NgayThu DESC, pt.MaPT DESC;
            """;
        var rows = await conn.QueryAsync<PhieuThuDto>(new CommandDefinition(
            sql, new { FromDate = fromDate, ToDate = toDate, MaKH = maKH, TrangThai = trangThai }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<PhieuChiDto>> GetPaymentsAsync(DateTime? fromDate, DateTime? toDate, int? maNCC, byte? trangThai, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT TOP (300)
                   pc.MaPC, pc.SoPhieuChi, pc.MaNCC, ncc.TenNCC,
                   pc.MaPTM, ptm.SoPhieu AS SoPhieuThuMua,
                   pc.MaNV, nv.HoTen AS NguoiLap,
                   pc.NgayChi, pc.SoTien, pc.HinhThucTT,
                   pc.GhiChu, pc.TrangThai, pc.LyDoHuy
            FROM dbo.PhieuChi pc
            INNER JOIN dbo.NhaCungCap ncc ON pc.MaNCC = ncc.MaNCC
            INNER JOIN dbo.NguoiDung  nv  ON pc.MaNV  = nv.MaND
            LEFT  JOIN dbo.PhieuThuMua ptm ON pc.MaPTM = ptm.MaPTM
            WHERE (@FromDate IS NULL OR CAST(pc.NgayChi AS DATE) >= CAST(@FromDate AS DATE))
              AND (@ToDate   IS NULL OR CAST(pc.NgayChi AS DATE) <= CAST(@ToDate   AS DATE))
              AND (@MaNCC    IS NULL OR pc.MaNCC = @MaNCC)
              AND (@TrangThai IS NULL OR pc.TrangThai = @TrangThai)
            ORDER BY pc.NgayChi DESC, pc.MaPC DESC;
            """;
        var rows = await conn.QueryAsync<PhieuChiDto>(new CommandDefinition(
            sql, new { FromDate = fromDate, ToDate = toDate, MaNCC = maNCC, TrangThai = trangThai }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<VietQRChuaDoiSoatDto>> GetUnreconciledVietQrAsync(CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var rows = await conn.QueryAsync<VietQRChuaDoiSoatDto>(new CommandDefinition(
            "SELECT * FROM dbo.vw_VietQR_ChuaDoiSoat ORDER BY NgayThu DESC;",
            cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<SoCongNoDto>> GetDebtLedgerAsync(int? maKH, int? maNCC, int top, CancellationToken ct = default)
    {
        var limit = Math.Clamp(top, 1, 500);
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT TOP (@Top)
                   scn.MaSCN, scn.MaKH, scn.MaNCC, scn.LoaiDoiTuong, scn.NgayGhiNhan, scn.LoaiGiaoDich,
                   scn.SoChungTu, scn.DuNoTruoc, scn.PhatSinhTang, scn.PhatSinhGiam, scn.DuNoSau,
                   scn.NguoiThucHien,
                   COALESCE(kh.TenKH, ncc.TenNCC) AS TenDoiTuong,
                   nd.HoTen AS TenNguoiThucHien,
                   scn.GhiChu
            FROM dbo.SoCongNo scn
            LEFT JOIN dbo.KhachHang  kh  ON scn.MaKH  = kh.MaKH
            LEFT JOIN dbo.NhaCungCap ncc ON scn.MaNCC = ncc.MaNCC
            LEFT JOIN dbo.NguoiDung  nd  ON scn.NguoiThucHien = nd.MaND
            WHERE (@MaKH  IS NULL OR scn.MaKH  = @MaKH)
              AND (@MaNCC IS NULL OR scn.MaNCC = @MaNCC)
            ORDER BY scn.MaSCN DESC;
            """;
        var rows = await conn.QueryAsync<SoCongNoDto>(new CommandDefinition(
            sql, new { Top = limit, MaKH = maKH, MaNCC = maNCC }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<LoiNhuanGopHoaDonDto>> GetGrossProfitByOrderAsync(DateTime? fromDate, DateTime? toDate, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT * FROM dbo.vw_LoiNhuanGop_HoaDon
            WHERE (@FromDate IS NULL OR NgayHoanTat >= CAST(@FromDate AS DATE))
              AND (@ToDate   IS NULL OR NgayHoanTat <= CAST(@ToDate   AS DATE))
            ORDER BY NgayHoanTat DESC, MaHD DESC;
            """;
        var rows = await conn.QueryAsync<LoiNhuanGopHoaDonDto>(new CommandDefinition(
            sql, new { FromDate = fromDate, ToDate = toDate }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<BaoCaoPnLNgayDto>> GetDailyPnLAsync(DateTime? fromDate, DateTime? toDate, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT * FROM dbo.vw_BaoCao_PnL_TheoNgay
            WHERE (@FromDate IS NULL OR Ngay >= CAST(@FromDate AS DATE))
              AND (@ToDate   IS NULL OR Ngay <= CAST(@ToDate   AS DATE))
            ORDER BY Ngay DESC;
            """;
        var rows = await conn.QueryAsync<BaoCaoPnLNgayDto>(new CommandDefinition(
            sql, new { FromDate = fromDate, ToDate = toDate }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<TopMatHangBanChayDto>> GetTopProductsReportAsync(DateTime? fromDate, DateTime? toDate, int top, CancellationToken ct = default)
    {
        var limit = Math.Clamp(top, 1, 100);
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT TOP (@Top)
                   mh.MaMH, mh.MaSKU, mh.TenMH, nh.TenNhom,
                   SUM(ct.SoLuongThucNhan) AS TongKgBan,
                   COUNT(DISTINCT hd.MaHD) AS SoHoaDon,
                   SUM(ct.ThanhTienThucTe) AS DoanhThu,
                   SUM(CAST(ROUND(ct.SoLuongThucNhan * ct.GiaVonLucBan, 0) AS DECIMAL(18,0))) AS GiaVon,
                   SUM(ct.ThanhTienThucTe) - SUM(CAST(ROUND(ct.SoLuongThucNhan * ct.GiaVonLucBan, 0) AS DECIMAL(18,0))) AS LoiNhuanGop
            FROM dbo.HoaDon hd
            INNER JOIN dbo.ChiTietHoaDon ct ON hd.MaHD = ct.MaHD
            INNER JOIN dbo.MatHang mh       ON ct.MaMH = mh.MaMH
            INNER JOIN dbo.NhomHang nh      ON mh.MaNhom = nh.MaNhom
            WHERE hd.TrangThai = 3
              AND (@FromDate IS NULL OR CAST(hd.NgayHoanTat AS DATE) >= CAST(@FromDate AS DATE))
              AND (@ToDate   IS NULL OR CAST(hd.NgayHoanTat AS DATE) <= CAST(@ToDate   AS DATE))
            GROUP BY mh.MaMH, mh.MaSKU, mh.TenMH, nh.TenNhom
            ORDER BY DoanhThu DESC, TongKgBan DESC;
            """;
        var rows = await conn.QueryAsync<TopMatHangBanChayDto>(new CommandDefinition(
            sql, new { Top = limit, FromDate = fromDate, ToDate = toDate }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<KiemToanSoDuDto>> GetBalanceAuditAsync(CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var rows = await conn.QueryAsync<KiemToanSoDuDto>(new CommandDefinition(
            "SELECT * FROM dbo.vw_KiemToan_SoDu;",
            cancellationToken: ct));
        return rows.AsList();
    }
}
