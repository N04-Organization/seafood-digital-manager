using GUI.BLL;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views;

internal sealed class NguoiDungRowVM
{
    public NguoiDungDto Goc { get; }
    public string MaHienThi => $"ND-{Goc.MaND:D2}";
    public string TenDangNhap => Goc.TenDangNhap;
    public string HoTen => Goc.HoTen;
    public string SoDienThoaiHienThi => CauHinhHeThongBLL.DinhDangSoDienThoai(Goc.SoDienThoai);
    public DateTime NgayTao => Goc.NgayTao;

    public bool LaTaiKhoanHienTai => SessionContext.CurrentUser?.MaND == Goc.MaND;
    public bool DangBiKhoaTam => Goc.TrangThai && Goc.KhoaDenLuc.HasValue && Goc.KhoaDenLuc.Value > DateTime.Now;
    public bool DangHoatDong => Goc.TrangThai && !DangBiKhoaTam;
    public bool CoTheKhoaMo => !LaTaiKhoanHienTai;
    public string NhanNutKhoaMo => DangHoatDong ? "Khóa" : "Mở khóa";

    public string TenVaiTro => Goc.VaiTro == UserRoles.ChuSoHuu ? "Chủ sở hữu" : "Nhân viên";
    public string MauNenVaiTro => Goc.VaiTro == UserRoles.ChuSoHuu ? "#EFF6FF" : "#F0FDF4";
    public string MauChuVaiTro => Goc.VaiTro == UserRoles.ChuSoHuu ? "#0070F4" : "#15803D";

    public string TenTrangThai
    {
        get
        {
            if (!Goc.TrangThai) return "Đã khóa";
            if (DangBiKhoaTam) return "Tạm khóa";
            return "Hoạt động";
        }
    }

    public string MauNenTrangThai => !Goc.TrangThai ? "#FEE2E2" : (DangBiKhoaTam ? "#FEF3C7" : "#DCFCE7");
    public string MauChuTrangThai => !Goc.TrangThai ? "#DC2626" : (DangBiKhoaTam ? "#B45309" : "#15803D");

    public NguoiDungRowVM(NguoiDungDto goc) => Goc = goc;
}

internal sealed class BackupFileRowVM
{
    public string FileName { get; }
    public string FullPath { get; }
    public DateTime CreatedAt { get; }
    public long SizeBytes { get; }
    public string DungLuongHienThi { get; }

    public BackupFileRowVM(BackupFileDto dto)
    {
        FileName = dto.FileName;
        FullPath = dto.FullPath;
        CreatedAt = dto.CreatedAt;
        SizeBytes = dto.SizeBytes;
        DungLuongHienThi = dto.SizeBytes >= 1024 * 1024
            ? $"{(dto.SizeBytes / (1024.0 * 1024.0)):N2} MB"
            : $"{(dto.SizeBytes / 1024.0):N1} KB";
    }
}

internal sealed class AuditLogRowVM
{
    public AuditLogDto Goc { get; }
    public DateTime ThoiGian => Goc.ThoiGian;
    public string NguoiThucHien => !string.IsNullOrWhiteSpace(Goc.HoTenNguoiThucHien)
        ? $"{Goc.HoTenNguoiThucHien} ({Goc.TenDangNhap ?? "—"})"
        : (Goc.TenDangNhap ?? "Hệ thống");
    public string DoiTuong => string.IsNullOrWhiteSpace(Goc.DoiTuong) ? "—" : Goc.DoiTuong;
    public string MoTa => Goc.MoTa;

    public string TenPhanHe => Goc.PhanHe switch
    {
        AuditModules.TaiKhoan => "Tài khoản",
        AuditModules.GiaBan => "Giá bán",
        AuditModules.DonHang => "Đơn hàng",
        AuditModules.ThuMua => "Thu mua",
        AuditModules.KhoBe => "Kho bể",
        AuditModules.CongNo => "Công nợ & Sổ quỹ",
        AuditModules.HeThong => "Hệ thống",
        _ => Goc.PhanHe
    };

    public string TenMucDo => Goc.MucDo switch
    {
        AuditLevels.Critical => "Quan trọng",
        AuditLevels.Warn => "Cảnh báo",
        _ => "Thông tin"
    };

    public string MauNenMucDo => Goc.MucDo switch
    {
        AuditLevels.Critical => "#FEE2E2",
        AuditLevels.Warn => "#FEF3C7",
        _ => "#EFF6FF"
    };

    public string MauChuMucDo => Goc.MucDo switch
    {
        AuditLevels.Critical => "#DC2626",
        AuditLevels.Warn => "#B45309",
        _ => "#0070F4"
    };

    public AuditLogRowVM(AuditLogDto goc) => Goc = goc;
}

internal sealed record QuyenVaiTroItem(string PhanHe, string ChucNang, string ChuSoHuu, string NhanVien);
