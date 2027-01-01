using Dapper;
using Seafood.Api.Common;
using Seafood.Api.Domain;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public sealed class SqlCatalogService : ICatalogService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly IAuditLogService _audit;
    private readonly UserActiveStatusCache _userStatusCache;

    public SqlCatalogService(
        IDbConnectionFactory dbFactory,
        IAuditLogService audit,
        UserActiveStatusCache userStatusCache)
    {
        _dbFactory = dbFactory;
        _audit = audit;
        _userStatusCache = userStatusCache;
    }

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
        return await CatalogBusinessHandler.SaveKhoBeAsync(conn, maChuSoHuu, request, ct);
    }

    public async Task<IReadOnlyList<NhomHangDto>> GetNhomHangAsync(CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        var rows = await conn.QueryAsync<NhomHangDto>(new CommandDefinition(
            "SELECT MaNhom, TenNhom, NguongKgGiaSi, PhanTramGiamGia, MoTa, TrangThai FROM dbo.NhomHang ORDER BY MaNhom;",
            cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<int> SaveNhomHangAsync(int maChuSoHuu, SaveNhomHangRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        return await CatalogBusinessHandler.SaveNhomHangAsync(conn, maChuSoHuu, request, ct);
    }

    public async Task DeleteNhomHangAsync(int maChuSoHuu, int maNhom, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        string tenNhom = await CatalogBusinessHandler.DeleteNhomHangAsync(conn, maChuSoHuu, maNhom, ct);
        await _audit.WriteAsync(
            maChuSoHuu,
            null,
            null,
            AuditModules.GiaBan,
            "XOA_NHOM_HANG",
            $"NH-{maNhom:D2}",
            $"Đã xóa nhóm hàng \"{tenNhom}\".",
            AuditLevels.Warn,
            ct);
    }

    public async Task<IReadOnlyList<MatHangPosDto>> GetMatHangPosAsync(string? keyword, int? maNhom, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT MaMH, MaSKU, TenMH, MaNhom, TenNhom, NguongKgGiaSi, PhanTramGiamGia,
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
        return await CatalogBusinessHandler.CreateMatHangAsync(conn, maChuSoHuu, request, ct);
    }

    public async Task UpdateMatHangAsync(int maChuSoHuu, int maMH, UpdateMatHangRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        await CatalogBusinessHandler.UpdateMatHangAsync(conn, maChuSoHuu, maMH, request, ct);
    }

    public async Task<DeleteMatHangResponse> DeleteMatHangAsync(int maChuSoHuu, int maMH, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        DeleteMatHangResponse res = await CatalogBusinessHandler.DeleteMatHangAsync(conn, maChuSoHuu, maMH, ct);
        await _audit.WriteAsync(
            maChuSoHuu,
            null,
            null,
            AuditModules.GiaBan,
            res.DeletedPermanently ? "XOA_MAT_HANG" : "NGUNG_KINH_DOANH",
            $"MH-{maMH}",
            res.Message,
            res.DeletedPermanently ? AuditLevels.Warn : AuditLevels.Info,
            ct);
        return res;
    }

    public async Task UpdatePriceAsync(int maChuSoHuu, int maMH, UpdatePriceRequest request, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        await CatalogBusinessHandler.UpdatePriceAsync(conn, maChuSoHuu, maMH, request, ct);
        await _audit.WriteAsync(
            maChuSoHuu,
            null,
            null,
            AuditModules.GiaBan,
            "CAP_NHAT_GIA",
            $"MH-{maMH}",
            $"Cập nhật bảng giá mặt hàng #{maMH}: Mua {request.GiaThuMua:N0} VNĐ • Sỉ {request.GiaBanSi:N0} VNĐ • Lẻ {request.GiaBanLe:N0} VNĐ.",
            AuditLevels.Info,
            ct);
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
        await using var conn = _dbFactory.CreateConnection();
        int id = await AuthSystemReportHandler.SaveNguoiDungAsync(conn, maChuSoHuu, request, ct);
        _userStatusCache.Invalidate(id);

        bool laTaoMoi = request.MaND is null;
        string hanhDong = laTaoMoi
            ? "TAO_TAI_KHOAN"
            : (!request.TrangThai ? "KHOA_TAI_KHOAN" : (!string.IsNullOrWhiteSpace(request.MatKhau) ? "DAT_LAI_MAT_KHAU" : "CAP_NHAT_TAI_KHOAN"));
        string mucDo = !request.TrangThai ? AuditLevels.Warn : AuditLevels.Info;
        string moTa = laTaoMoi
            ? $"Tạo tài khoản '{request.TenDangNhap.Trim()}' ({request.HoTen.Trim()}, vai trò: {request.VaiTro})."
            : $"Cập nhật tài khoản '{request.TenDangNhap.Trim()}' ({request.HoTen.Trim()}, trạng thái: {(request.TrangThai ? "Hoạt động" : "Đã khóa")}{(!string.IsNullOrWhiteSpace(request.MatKhau) ? ", có đặt lại mật khẩu" : string.Empty)}).";

        await _audit.WriteAsync(maChuSoHuu, null, null, AuditModules.TaiKhoan, hanhDong, request.TenDangNhap.Trim(), moTa, mucDo, ct);
        return id;
    }
}
