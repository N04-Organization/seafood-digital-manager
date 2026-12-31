using Dapper;
using Seafood.Api.Domain;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public sealed class SqlPartnerService : IPartnerService
{
    private readonly IDbConnectionFactory _dbFactory;

    public SqlPartnerService(IDbConnectionFactory dbFactory) => _dbFactory = dbFactory;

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
        return await PartnerBusinessHandler.SaveKhachHangStaffAsync(conn, request, ct);
    }

    public async Task<int> SaveKhachHangOwnerAsync(int maChuSoHuu, SaveKhachHangRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        return await PartnerBusinessHandler.SaveKhachHangOwnerAsync(conn, maChuSoHuu, request, ct);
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
        return await PartnerBusinessHandler.SaveNhaCungCapAsync(conn, request, ct);
    }
}
