using System.Data;
using Dapper;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public sealed class SpOrderService : IOrderService
{
    private readonly IDbConnectionFactory _dbFactory;

    public SpOrderService(IDbConnectionFactory dbFactory) => _dbFactory = dbFactory;

    public async Task<IReadOnlyList<HoaDonChoXuLyDto>> GetPendingQueueAsync(CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var rows = await conn.QueryAsync<HoaDonChoXuLyDto>(new CommandDefinition(
            "SELECT * FROM dbo.vw_HoaDon_ChoXuLy ORDER BY TrangThai DESC, NgayLap DESC;",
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
            INNER JOIN dbo.KhachHang kh ON hd.MaKH = kh.MaKH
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
        var p = new DynamicParameters();
        p.Add("@MaKH", request.MaKH);
        p.Add("@MaNV", maNV);
        p.Add("@GiaoNgayTaiQuay", request.GiaoNgayTaiQuay);
        p.Add("@NguoiGiaoHang", request.NguoiGiaoHang);
        p.Add("@DaThanhToan", request.DaThanhToan);
        p.Add("@HinhThucTT", request.HinhThucTT);
        p.Add("@MaVietQR", request.MaVietQR);
        p.Add("@GhiChu", request.GhiChu);
        p.Add("@ChiTiet", TvpBuilder.ToChiTietBanHangTvp(request.ChiTiet));
        p.Add("@MaHD_Out", dbType: DbType.Int64, direction: ParameterDirection.Output);
        p.Add("@SoHoaDon_Out", dbType: DbType.String, size: 30, direction: ParameterDirection.Output);

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_LapHoaDonBanHang", p, commandType: CommandType.StoredProcedure, cancellationToken: ct));

        return new CreatedVoucherResponse(p.Get<long>("@MaHD_Out"), p.Get<string>("@SoHoaDon_Out"));
    }

    public async Task InspectWholesaleAsync(int maNV, long maHD, NghiemThuRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var p = new DynamicParameters();
        p.Add("@MaHD", maHD);
        p.Add("@MaNVNghiemThu", maNV);
        p.Add("@SoTienKhachGui", request.SoTienKhachGui);
        p.Add("@HinhThucTT", request.HinhThucTT);
        p.Add("@GhiChu", request.GhiChu);
        p.Add("@KetQuaGiao", TvpBuilder.ToNghiemThuTvp(request.KetQuaGiao));

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_NghiemThuDonSi", p, commandType: CommandType.StoredProcedure, cancellationToken: ct));
    }

    public async Task ApproveReturnAsync(int maChuSoHuu, long maHD, DuyetHoanHangRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var p = new DynamicParameters();
        p.Add("@MaHD", maHD);
        p.Add("@MaNguoiDuyet", maChuSoHuu);
        p.Add("@DaThanhToanChot", request.DaThanhToanChot);
        p.Add("@HinhThucTTChot", request.HinhThucTTChot);
        p.Add("@GhiChuDuyet", request.GhiChuDuyet);
        p.Add("@DanhSachXuLy", TvpBuilder.ToXuLyHangHoanTvp(request.DanhSachXuLy));

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_DuyetHoanHangDonSi_ChuSoHuu", p, commandType: CommandType.StoredProcedure, cancellationToken: ct));
    }

    public async Task RejectInspectionAsync(int maChuSoHuu, long maHD, TuChoiNghiemThuRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_TuChoiNghiemThuDonSi_ChuSoHuu",
            new { MaHD = maHD, MaChuSoHuu = maChuSoHuu, request.LyDoTuChoi },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct));
    }

    public async Task CancelAsync(int maChuSoHuu, long maHD, CancelVoucherRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_HuyHoaDon_ChuSoHuu",
            new { MaHD = maHD, MaChuSoHuu = maChuSoHuu, request.LyDoHuy },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct));
    }
}
