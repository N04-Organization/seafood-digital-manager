using System.Data;
using Dapper;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public sealed class SpInventoryService : IInventoryService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly IAuditLogService _audit;

    public SpInventoryService(IDbConnectionFactory dbFactory, IAuditLogService audit)
    {
        _dbFactory = dbFactory;
        _audit = audit;
    }

    public async Task<IReadOnlyList<CanhBaoTonKhoDto>> GetLowStockAlertsAsync(CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var rows = await conn.QueryAsync<CanhBaoTonKhoDto>(new CommandDefinition(
            "SELECT * FROM dbo.vw_CanhBaoTonKho ORDER BY SoKgThieuHut DESC, MaSKU;",
            cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<TheKhoDto>> GetStockLedgerAsync(int? maMH, int top, CancellationToken ct = default)
    {
        var limit = Math.Clamp(top, 1, 500);
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT TOP (@Top)
                   tk.MaTK, tk.MaMH, mh.MaSKU, mh.TenMH,
                   tk.NgayGhiNhan, tk.LoaiGiaoDich, tk.SoChungTu,
                   tk.TonTruoc, tk.SoLuongBienDong, tk.TonSau,
                   tk.GiaVonTruoc, tk.GiaVonSau, tk.NguoiThucHien,
                   nd.HoTen AS TenNguoiThucHien, tk.GhiChu
            FROM dbo.TheKho tk
            INNER JOIN dbo.MatHang mh ON tk.MaMH = mh.MaMH
            LEFT  JOIN dbo.NguoiDung nd ON tk.NguoiThucHien = nd.MaND
            WHERE (@MaMH IS NULL OR tk.MaMH = @MaMH)
            ORDER BY tk.MaTK DESC;
            """;
        var rows = await conn.QueryAsync<TheKhoDto>(new CommandDefinition(
            sql, new { Top = limit, MaMH = maMH }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<string> AdjustStockAsync(int maChuSoHuu, DieuChinhTonRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var p = new DynamicParameters();
        p.Add("@LoaiDieuChinh", request.LoaiDieuChinh);
        p.Add("@MaChuSoHuu", maChuSoHuu);
        p.Add("@LyDo", request.LyDo);
        p.Add("@ChiTiet", TvpBuilder.ToDieuChinhTonTvp(request.ChiTiet));
        p.Add("@SoPhieu_Out", dbType: DbType.String, size: 30, direction: ParameterDirection.Output);

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_DieuChinhTonKho_ChuSoHuu", p, commandType: CommandType.StoredProcedure, cancellationToken: ct));
        string soPhieu = p.Get<string>("@SoPhieu_Out");
        await _audit.WriteAsync(
            maChuSoHuu, null, null, AuditModules.KhoBe, "DIEU_CHINH_TON_KHO", soPhieu,
            $"Điều chỉnh tồn kho ({request.LoaiDieuChinh}, {request.ChiTiet.Count} mặt hàng). Lý do: {request.LyDo}",
            AuditLevels.Warn, ct);
        return soPhieu;
    }

    public async Task<string> TransferToLiquidationAsync(int maChuSoHuu, ChuyenMaThanhLyRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var p = new DynamicParameters();
        p.Add("@MaMHGoc", request.MaMHGoc);
        p.Add("@MaMHDich", request.MaMHDich);
        p.Add("@SoLuong", request.SoLuong);
        p.Add("@MaChuSoHuu", maChuSoHuu);
        p.Add("@LyDo", request.LyDo);
        p.Add("@SoPhieu_Out", dbType: DbType.String, size: 30, direction: ParameterDirection.Output);

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_ChuyenMaThanhLy_ChuSoHuu", p, commandType: CommandType.StoredProcedure, cancellationToken: ct));
        string soPhieu = p.Get<string>("@SoPhieu_Out");
        await _audit.WriteAsync(
            maChuSoHuu, null, null, AuditModules.KhoBe, "CHUYEN_MA_THANH_LY", soPhieu,
            $"Chuyển {request.SoLuong:0.###} kg từ MH #{request.MaMHGoc} sang thanh lý MH #{request.MaMHDich}. Lý do: {request.LyDo}",
            AuditLevels.Info, ct);
        return soPhieu;
    }
}
