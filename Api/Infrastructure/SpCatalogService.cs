using System.Data;
using Dapper;
using Seafood.Api.Common;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public sealed class SpCatalogService : ICatalogService
{
    private readonly IDbConnectionFactory _dbFactory;

    public SpCatalogService(IDbConnectionFactory dbFactory) => _dbFactory = dbFactory;

    public async Task<IReadOnlyList<KhoBeDto>> GetKhoBeAsync(CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var rows = await conn.QueryAsync<KhoBeDto>(new CommandDefinition(
            "SELECT MaBe, TenBe, MoTa, TrangThai FROM dbo.KhoBe ORDER BY MaBe;",
            cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<int> SaveKhoBeAsync(int maChuSoHuu, SaveKhoBeRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var p = new DynamicParameters();
        p.Add("@MaBe", request.MaBe);
        p.Add("@TenBe", request.TenBe);
        p.Add("@MoTa", request.MoTa);
        p.Add("@TrangThai", request.TrangThai);
        p.Add("@MaChuSoHuu", maChuSoHuu);
        p.Add("@MaBe_Out", dbType: DbType.Int32, direction: ParameterDirection.Output);

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_LuuKhoBe_ChuSoHuu", p, commandType: CommandType.StoredProcedure, cancellationToken: ct));
        return p.Get<int>("@MaBe_Out");
    }

    public async Task<IReadOnlyList<NhomHangDto>> GetNhomHangAsync(CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var rows = await conn.QueryAsync<NhomHangDto>(new CommandDefinition(
            "SELECT MaNhom, TenNhom, NguongKgGiaSi, MoTa, TrangThai FROM dbo.NhomHang ORDER BY MaNhom;",
            cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<int> SaveNhomHangAsync(int maChuSoHuu, SaveNhomHangRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var p = new DynamicParameters();
        p.Add("@MaNhom", request.MaNhom);
        p.Add("@TenNhom", request.TenNhom);
        p.Add("@NguongKgGiaSi", request.NguongKgGiaSi);
        p.Add("@MoTa", request.MoTa);
        p.Add("@TrangThai", request.TrangThai);
        p.Add("@MaChuSoHuu", maChuSoHuu);
        p.Add("@MaNhom_Out", dbType: DbType.Int32, direction: ParameterDirection.Output);

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_LuuNhomHang_ChuSoHuu", p, commandType: CommandType.StoredProcedure, cancellationToken: ct));
        return p.Get<int>("@MaNhom_Out");
    }

    public async Task<IReadOnlyList<MatHangPosDto>> GetMatHangPosAsync(string? keyword, int? maNhom, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT MaMH, MaSKU, TenMH, MaNhom, TenNhom, NguongKgGiaSi,
                   MaBe, TenBe, SoLuongTon, NguongTonToiThieu,
                   GiaBanSi, GiaBanLe, CanhBaoSapHet
            FROM dbo.vw_MatHang_BanHang
            WHERE (@MaNhom IS NULL OR MaNhom = @MaNhom)
              AND (@Kw IS NULL OR TenMH LIKE N'%' + @Kw + N'%' OR MaSKU LIKE '%' + @Kw + '%')
            ORDER BY MaNhom, MaSKU;
            """;
        var kw = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim();
        var rows = await conn.QueryAsync<MatHangPosDto>(new CommandDefinition(
            sql, new { MaNhom = maNhom, Kw = kw }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<MatHangAdminDto>> GetMatHangAdminAsync(string? keyword, int? maNhom, bool? trangThai, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT mh.MaMH, mh.MaSKU, mh.TenMH,
                   mh.MaNhom, nh.TenNhom,
                   mh.MaBe, kb.TenBe,
                   mh.SoLuongTon, mh.NguongTonToiThieu,
                   mh.GiaThuMua, mh.GiaBanSi, mh.GiaBanLe, mh.GiaVonBinhQuan, mh.TrangThai
            FROM dbo.MatHang mh
            INNER JOIN dbo.NhomHang nh ON mh.MaNhom = nh.MaNhom
            LEFT  JOIN dbo.KhoBe    kb ON mh.MaBe   = kb.MaBe
            WHERE (@MaNhom IS NULL OR mh.MaNhom = @MaNhom)
              AND (@TrangThai IS NULL OR mh.TrangThai = @TrangThai)
              AND (@Kw IS NULL OR mh.TenMH LIKE N'%' + @Kw + N'%' OR mh.MaSKU LIKE '%' + @Kw + '%')
            ORDER BY mh.MaNhom, mh.MaSKU;
            """;
        var kw = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim();
        var rows = await conn.QueryAsync<MatHangAdminDto>(new CommandDefinition(
            sql, new { MaNhom = maNhom, TrangThai = trangThai, Kw = kw }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<int> CreateMatHangAsync(int maChuSoHuu, CreateMatHangRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var p = new DynamicParameters();
        p.Add("@MaSKU", request.MaSKU);
        p.Add("@TenMH", request.TenMH);
        p.Add("@MaNhom", request.MaNhom);
        p.Add("@MaBe", request.MaBe);
        p.Add("@NguongTonToiThieu", request.NguongTonToiThieu);
        p.Add("@GiaThuMua", request.GiaThuMua);
        p.Add("@GiaBanSi", request.GiaBanSi);
        p.Add("@GiaBanLe", request.GiaBanLe);
        p.Add("@MaChuSoHuu", maChuSoHuu);
        p.Add("@MaMH_Out", dbType: DbType.Int32, direction: ParameterDirection.Output);

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_TaoMatHangMoi_ChuSoHuu", p, commandType: CommandType.StoredProcedure, cancellationToken: ct));
        return p.Get<int>("@MaMH_Out");
    }

    public async Task UpdateMatHangAsync(int maChuSoHuu, int maMH, UpdateMatHangRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_CapNhatMatHang_ChuSoHuu",
            new
            {
                MaMH = maMH,
                request.MaSKU,
                request.TenMH,
                request.MaNhom,
                request.MaBe,
                request.NguongTonToiThieu,
                request.TrangThai,
                MaChuSoHuu = maChuSoHuu
            },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct));
    }

    public async Task UpdatePriceAsync(int maChuSoHuu, int maMH, UpdatePriceRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_CapNhatBangGia_ChuSoHuu",
            new
            {
                MaMH = maMH,
                request.GiaThuMua,
                request.GiaBanSi,
                request.GiaBanLe,
                MaChuSoHuu = maChuSoHuu
            },
            commandType: CommandType.StoredProcedure,
            cancellationToken: ct));
    }

    public async Task<IReadOnlyList<LichSuBangGiaDto>> GetLichSuBangGiaAsync(int maMH, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT ls.MaLSG, ls.MaMH, ls.GiaThuMua, ls.GiaBanSi, ls.GiaBanLe,
                   ls.NgayApDung, ls.NguoiCapNhat, nd.HoTen AS TenNguoiCapNhat
            FROM dbo.LichSuBangGia ls
            INNER JOIN dbo.NguoiDung nd ON ls.NguoiCapNhat = nd.MaND
            WHERE ls.MaMH = @MaMH
            ORDER BY ls.NgayApDung DESC, ls.MaLSG DESC;
            """;
        var rows = await conn.QueryAsync<LichSuBangGiaDto>(new CommandDefinition(
            sql, new { MaMH = maMH }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<NguoiDungDto>> GetNguoiDungAsync(CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT MaND, TenDangNhap, HoTen, SoDienThoai, VaiTro,
                   SoLanDangNhapSai, KhoaDenLuc, BatBuocDoiMatKhau, TrangThai, NgayTao
            FROM dbo.NguoiDung
            ORDER BY MaND;
            """;
        var rows = await conn.QueryAsync<NguoiDungDto>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<int> SaveNguoiDungAsync(int maChuSoHuu, SaveNguoiDungRequest request, CancellationToken ct = default)
    {
        string? passwordHash = null;
        if (!string.IsNullOrWhiteSpace(request.MatKhau))
        {
            if (request.MatKhau.Length < 6)
                throw new BusinessException("WEAK_PASSWORD", "Mật khẩu phải có ít nhất 6 ký tự.", 400);
            passwordHash = BCrypt.Net.BCrypt.HashPassword(request.MatKhau, workFactor: 11);
        }

        await using var conn = _dbFactory.CreateConnection();
        var p = new DynamicParameters();
        p.Add("@MaND", request.MaND);
        p.Add("@TenDangNhap", request.TenDangNhap);
        p.Add("@MatKhauHash", passwordHash);
        p.Add("@HoTen", request.HoTen);
        p.Add("@SoDienThoai", request.SoDienThoai);
        p.Add("@VaiTro", request.VaiTro);
        p.Add("@TrangThai", request.TrangThai);
        p.Add("@MaChuSoHuu", maChuSoHuu);
        p.Add("@MaND_Out", dbType: DbType.Int32, direction: ParameterDirection.Output);

        await conn.ExecuteAsync(new CommandDefinition(
            "dbo.usp_LuuNguoiDung_ChuSoHuu", p, commandType: CommandType.StoredProcedure, cancellationToken: ct));
        return p.Get<int>("@MaND_Out");
    }
}
