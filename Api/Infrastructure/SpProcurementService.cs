using System.Data;
using Dapper;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public sealed class SpProcurementService : IProcurementService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly IAuditLogService _audit;

    public SpProcurementService(IDbConnectionFactory dbFactory, IAuditLogService audit)
    {
        _dbFactory = dbFactory;
        _audit = audit;
    }

    public async Task<IReadOnlyList<PhieuThuMuaSummaryDto>> GetListAsync(DateTime? fromDate, DateTime? toDate, int? maNCC, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT ptm.MaPTM, ptm.SoPhieu, ptm.MaNCC, ncc.TenNCC,
                   ptm.MaNV, nd.HoTen AS TenNV, ptm.NgayNhap,
                   ptm.TongTien, ptm.DaThanhToan, ptm.ConNo,
                   ptm.HinhThucTT, ptm.GhiChu, ptm.TrangThai, ptm.LyDoHuy
            FROM dbo.PhieuThuMua ptm
            INNER JOIN dbo.NhaCungCap ncc ON ptm.MaNCC = ncc.MaNCC
            INNER JOIN dbo.NguoiDung  nd  ON ptm.MaNV  = nd.MaND
            WHERE (@MaNCC IS NULL OR ptm.MaNCC = @MaNCC)
              AND (@FromDate IS NULL OR CAST(ptm.NgayNhap AS DATE) >= CAST(@FromDate AS DATE))
              AND (@ToDate   IS NULL OR CAST(ptm.NgayNhap AS DATE) <= CAST(@ToDate   AS DATE))
            ORDER BY ptm.NgayNhap DESC, ptm.MaPTM DESC;
            """;
        var rows = await conn.QueryAsync<PhieuThuMuaSummaryDto>(new CommandDefinition(
            sql, new { MaNCC = maNCC, FromDate = fromDate, ToDate = toDate }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<PhieuThuMuaDetailDto?> GetDetailAsync(long maPTM, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT ptm.MaPTM, ptm.SoPhieu, ptm.MaNCC, ncc.TenNCC,
                   ptm.MaNV, nd.HoTen AS TenNV, ptm.NgayNhap,
                   ptm.TongTien, ptm.DaThanhToan, ptm.ConNo,
                   ptm.HinhThucTT, ptm.GhiChu, ptm.TrangThai, ptm.LyDoHuy
            FROM dbo.PhieuThuMua ptm
            INNER JOIN dbo.NhaCungCap ncc ON ptm.MaNCC = ncc.MaNCC
            INNER JOIN dbo.NguoiDung  nd  ON ptm.MaNV  = nd.MaND
            WHERE ptm.MaPTM = @MaPTM;

            SELECT ct.MaCTTM, ct.MaPTM, ct.MaMH, mh.MaSKU, mh.TenMH,
                   ct.SoLuong, ct.DonGiaNhap, ct.ThanhTien
            FROM dbo.ChiTietThuMua ct
            INNER JOIN dbo.MatHang mh ON ct.MaMH = mh.MaMH
            WHERE ct.MaPTM = @MaPTM
            ORDER BY ct.MaCTTM;
            """;
        await using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, new { MaPTM = maPTM }, cancellationToken: ct));
        var header = await multi.ReadSingleOrDefaultAsync<PhieuThuMuaSummaryDto>();
        if (header is null) return null;
        var items = (await multi.ReadAsync<ChiTietThuMuaDto>()).AsList();
        return new PhieuThuMuaDetailDto(header, items);
    }

    public async Task<CreatedVoucherResponse> CreateAsync(int maNV, CreatePhieuThuMuaRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var p = new DynamicParameters();
        p.Add("@MaNCC", request.MaNCC);
        p.Add("@MaNV", maNV);
        p.Add("@DaThanhToan", request.DaThanhToan);
        p.Add("@HinhThucTT", request.HinhThucTT);
        p.Add("@GhiChu", request.GhiChu);
        p.Add("@ChiTiet", TvpBuilder.ToChiTietThuMuaTvp(request.ChiTiet));
        p.Add("@MaPTM_Out", dbType: DbType.Int64, direction: ParameterDirection.Output);
        p.Add("@SoPhieu_Out", dbType: DbType.String, size: 30, direction: ParameterDirection.Output);
        p.Add("@NgayNhap", request.NgayNhap);

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_LapPhieuThuMua", p, commandType: CommandType.StoredProcedure, cancellationToken: ct));

        return new CreatedVoucherResponse(p.Get<long>("@MaPTM_Out"), p.Get<string>("@SoPhieu_Out"));
    }

    public async Task CancelAsync(int maChuSoHuu, long maPTM, CancelVoucherRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_HuyPhieuThuMua_ChuSoHuu",
            new { MaPTM = maPTM, MaChuSoHuu = maChuSoHuu, request.LyDoHuy },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct));

        await _audit.WriteAsync(
            maChuSoHuu, null, null, AuditModules.ThuMua, "HUY_PHIEU_THU_MUA", $"PTM-{maPTM}",
            $"Hủy phiếu thu mua #{maPTM}. Lý do: {request.LyDoHuy}",
            AuditLevels.Warn, ct);
    }
}
