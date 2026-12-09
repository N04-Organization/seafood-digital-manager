using System.Data;
using Dapper;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public sealed class SpFinanceService : IFinanceService
{
    private readonly IDbConnectionFactory _dbFactory;

    public SpFinanceService(IDbConnectionFactory dbFactory) => _dbFactory = dbFactory;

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
                   MaSCN, MaKH, MaNCC, LoaiDoiTuong, NgayGhiNhan, LoaiGiaoDich,
                   SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu
            FROM dbo.SoCongNo
            WHERE (@MaKH  IS NULL OR MaKH  = @MaKH)
              AND (@MaNCC IS NULL OR MaNCC = @MaNCC)
            ORDER BY MaSCN DESC;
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

    public async Task<IReadOnlyList<KiemToanSoDuDto>> GetBalanceAuditAsync(CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var rows = await conn.QueryAsync<KiemToanSoDuDto>(new CommandDefinition(
            "SELECT * FROM dbo.vw_KiemToan_SoDu;",
            cancellationToken: ct));
        return rows.AsList();
    }
}
