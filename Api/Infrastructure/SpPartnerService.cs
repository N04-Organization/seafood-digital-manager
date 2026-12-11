using System.Data;
using Dapper;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public sealed class SpPartnerService : IPartnerService
{
    private readonly IDbConnectionFactory _dbFactory;

    public SpPartnerService(IDbConnectionFactory dbFactory) => _dbFactory = dbFactory;

    public async Task<IReadOnlyList<KhachHangDto>> GetKhachHangAsync(string? loai, string? keyword, bool onlyActive, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT MaKH, TenKH, LoaiKhachHang, SoDienThoai, DiaChi, DuNoPhaiThu, LaMacDinh, TrangThai
            FROM dbo.KhachHang
            WHERE (@OnlyActive = 0 OR TrangThai = 1)
              AND (
                  @Loai IS NULL
                  OR (@Loai = 'BanSi' AND LoaiKhachHang IN ('DaiLy', 'NhaHang'))
                  OR LoaiKhachHang = @Loai
              )
              AND (@Kw IS NULL OR TenKH LIKE N'%' + @Kw + N'%' OR SoDienThoai LIKE '%' + @Kw + '%')
            ORDER BY LaMacDinh DESC, MaKH;
            """;
        var kw = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim();
        var loaiParam = string.IsNullOrWhiteSpace(loai) ? null : loai.Trim();
        var rows = await conn.QueryAsync<KhachHangDto>(new CommandDefinition(
            sql, new { OnlyActive = onlyActive ? 1 : 0, Loai = loaiParam, Kw = kw }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<int> SaveKhachHangStaffAsync(SaveKhachHangRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var p = new DynamicParameters();
        p.Add("@MaKH", request.MaKH);
        p.Add("@TenKH", request.TenKH);
        p.Add("@LoaiKhachHang", request.LoaiKhachHang);
        p.Add("@SoDienThoai", request.SoDienThoai);
        p.Add("@DiaChi", request.DiaChi);
        p.Add("@TrangThai", request.TrangThai);
        p.Add("@MaKH_Out", dbType: DbType.Int32, direction: ParameterDirection.Output);

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_LuuKhachHang", p, commandType: CommandType.StoredProcedure, cancellationToken: ct));
        return p.Get<int>("@MaKH_Out");
    }

    public async Task<int> SaveKhachHangOwnerAsync(int maChuSoHuu, SaveKhachHangRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var p = new DynamicParameters();
        p.Add("@MaKH", request.MaKH);
        p.Add("@TenKH", request.TenKH);
        p.Add("@LoaiKhachHang", request.LoaiKhachHang);
        p.Add("@SoDienThoai", request.SoDienThoai);
        p.Add("@DiaChi", request.DiaChi);
        p.Add("@TrangThai", request.TrangThai);
        p.Add("@MaChuSoHuu", maChuSoHuu);
        p.Add("@MaKH_Out", dbType: DbType.Int32, direction: ParameterDirection.Output);

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_LuuKhachHang_ChuSoHuu", p, commandType: CommandType.StoredProcedure, cancellationToken: ct));
        return p.Get<int>("@MaKH_Out");
    }

    public async Task<IReadOnlyList<NhaCungCapDto>> GetNhaCungCapAsync(string? keyword, bool onlyActive, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT MaNCC, TenNCC, LoaiNCC, SoDienThoai, DiaChi, SoTaiKhoan, NganHang, DuNoPhaiTra, TrangThai
            FROM dbo.NhaCungCap
            WHERE (@OnlyActive = 0 OR TrangThai = 1)
              AND (@Kw IS NULL OR TenNCC LIKE N'%' + @Kw + N'%' OR SoDienThoai LIKE '%' + @Kw + '%')
            ORDER BY MaNCC;
            """;
        var kw = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim();
        var rows = await conn.QueryAsync<NhaCungCapDto>(new CommandDefinition(
            sql, new { OnlyActive = onlyActive ? 1 : 0, Kw = kw }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<int> SaveNhaCungCapAsync(SaveNhaCungCapRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var p = new DynamicParameters();
        p.Add("@MaNCC", request.MaNCC);
        p.Add("@TenNCC", request.TenNCC);
        p.Add("@LoaiNCC", request.LoaiNCC);
        p.Add("@SoDienThoai", request.SoDienThoai);
        p.Add("@DiaChi", request.DiaChi);
        p.Add("@SoTaiKhoan", request.SoTaiKhoan);
        p.Add("@NganHang", request.NganHang);
        p.Add("@TrangThai", request.TrangThai);
        p.Add("@MaNCC_Out", dbType: DbType.Int32, direction: ParameterDirection.Output);

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_LuuNhaCungCap", p, commandType: CommandType.StoredProcedure, cancellationToken: ct));
        return p.Get<int>("@MaNCC_Out");
    }
}
