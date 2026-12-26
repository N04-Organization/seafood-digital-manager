namespace Seafood.Shared.Contracts;

public sealed record DieuChinhTonItemRequest(
    int MaMH,
    decimal SoLuongBienDong,
    decimal? DonGiaVon
);

public sealed record DieuChinhTonRequest(
    string LoaiDieuChinh,
    string LyDo,
    List<DieuChinhTonItemRequest> ChiTiet
);

public sealed record ChuyenMaThanhLyRequest(
    int MaMHGoc,
    int MaMHDich,
    decimal SoLuong,
    string LyDo
);

public sealed class CanhBaoTonKhoDto
{
    public int MaMH { get; set; }
    public string MaSKU { get; set; } = string.Empty;
    public string TenMH { get; set; } = string.Empty;
    public string TenNhom { get; set; } = string.Empty;
    public string? TenBe { get; set; }
    public decimal SoLuongTon { get; set; }
    public decimal NguongTonToiThieu { get; set; }
    public decimal SoKgThieuHut { get; set; }
}

public sealed class TheKhoDto
{
    public long MaTK { get; set; }
    public int MaMH { get; set; }
    public string? MaSKU { get; set; }
    public string? TenMH { get; set; }
    public DateTime NgayGhiNhan { get; set; }
    public string LoaiGiaoDich { get; set; } = string.Empty;
    public string SoChungTu { get; set; } = string.Empty;
    public decimal TonTruoc { get; set; }
    public decimal SoLuongBienDong { get; set; }
    public decimal TonSau { get; set; }
    public decimal GiaVonTruoc { get; set; }
    public decimal GiaVonSau { get; set; }
    public int NguoiThucHien { get; set; }
    public string? TenNguoiThucHien { get; set; }
    public string? GhiChu { get; set; }
}

public sealed record LapPhieuThuNoRequest(
    int MaKH,
    decimal SoTien,
    string HinhThucTT,
    string? GhiChu
);

public sealed record LapPhieuChiTraNoRequest(
    int MaNCC,
    decimal SoTien,
    string HinhThucTT,
    string? GhiChu
);

public sealed record HuyPhieuThuChiRequest(
    string LoaiPhieu,
    long MaPhieu,
    string LyDoHuy
);

public sealed class SoQuyNgayDto
{
    public DateTime Ngay { get; set; }
    public decimal ThuTienMatChinhThuc { get; set; }
    public decimal ChiTienMatChinhThuc { get; set; }
    public decimal TienMatTamGiuChoDuyet { get; set; }
    public decimal ChenhLechTienMatThucTeTrongKet { get; set; }
    public decimal ThuVietQRChinhThuc { get; set; }
    public decimal VietQRTamGiuChoDuyet { get; set; }
    public decimal ChiChuyenKhoan { get; set; }
}

public sealed class VietQRChuaDoiSoatDto
{
    public long MaPT { get; set; }
    public string SoPhieuThu { get; set; } = string.Empty;
    public DateTime NgayThu { get; set; }
    public decimal SoTien { get; set; }
    public int MaKH { get; set; }
    public string TenKH { get; set; } = string.Empty;
    public string? SoHoaDon { get; set; }
    public string NguoiThu { get; set; } = string.Empty;
    public int SoGioChoXacNhan { get; set; }
    public bool CanhBaoQuaHan24h { get; set; }
    public string? GhiChu { get; set; }
}

public sealed class SoCongNoDto
{
    public long MaSCN { get; set; }
    public int? MaKH { get; set; }
    public int? MaNCC { get; set; }
    public string LoaiDoiTuong { get; set; } = string.Empty;
    public DateTime NgayGhiNhan { get; set; }
    public string LoaiGiaoDich { get; set; } = string.Empty;
    public string SoChungTu { get; set; } = string.Empty;
    public decimal DuNoTruoc { get; set; }
    public decimal PhatSinhTang { get; set; }
    public decimal PhatSinhGiam { get; set; }
    public decimal DuNoSau { get; set; }
    public int NguoiThucHien { get; set; }
    public string? TenDoiTuong { get; set; }
    public string? TenNguoiThucHien { get; set; }
    public string? GhiChu { get; set; }
}

public sealed class PhieuThuDto
{
    public long MaPT { get; set; }
    public string SoPhieuThu { get; set; } = string.Empty;
    public int MaKH { get; set; }
    public string TenKH { get; set; } = string.Empty;
    public long? MaHD { get; set; }
    public string? SoHoaDon { get; set; }
    public int MaNV { get; set; }
    public string NguoiLap { get; set; } = string.Empty;
    public DateTime NgayThu { get; set; }
    public decimal SoTien { get; set; }
    public string HinhThucTT { get; set; } = string.Empty;
    public bool DaXacNhanSaoKe { get; set; }
    public DateTime? NgayXacNhanSaoKe { get; set; }
    public string? GhiChu { get; set; }
    public byte TrangThai { get; set; }
    public string? LyDoHuy { get; set; }
}

public sealed class PhieuChiDto
{
    public long MaPC { get; set; }
    public string SoPhieuChi { get; set; } = string.Empty;
    public int MaNCC { get; set; }
    public string TenNCC { get; set; } = string.Empty;
    public long? MaPTM { get; set; }
    public string? SoPhieuThuMua { get; set; }
    public int MaNV { get; set; }
    public string NguoiLap { get; set; } = string.Empty;
    public DateTime NgayChi { get; set; }
    public decimal SoTien { get; set; }
    public string HinhThucTT { get; set; } = string.Empty;
    public string? GhiChu { get; set; }
    public byte TrangThai { get; set; }
    public string? LyDoHuy { get; set; }
}

public sealed class TopMatHangBanChayDto
{
    public int MaMH { get; set; }
    public string MaSKU { get; set; } = string.Empty;
    public string TenMH { get; set; } = string.Empty;
    public string TenNhom { get; set; } = string.Empty;
    public decimal TongKgBan { get; set; }
    public int SoHoaDon { get; set; }
    public decimal DoanhThu { get; set; }
    public decimal GiaVon { get; set; }
    public decimal LoiNhuanGop { get; set; }
}

public sealed class BackupFileDto
{
    public string FileName { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class SystemInfoDto
{
    public string ServerName { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = string.Empty;
    public string SqlVersion { get; set; } = string.Empty;
    public decimal DatabaseSizeMb { get; set; }
    public string BackupDirectory { get; set; } = string.Empty;
    public List<BackupFileDto> BackupFiles { get; set; } = new();
}

public sealed record BackupDatabaseRequest(string? FileName);

public sealed record BackupDatabaseResponse(
    string FileName,
    string FullPath,
    long SizeBytes,
    DateTime CreatedAt
);

public sealed record RestoreDatabaseRequest(
    string FilePath,
    string? MatKhauXacNhan = null,
    bool SaoLuuTruocKhiPhucHoi = true
);

public static class AuditLevels
{
    public const string Info = "INFO";
    public const string Warn = "WARN";
    public const string Critical = "CRITICAL";
}

public static class AuditModules
{
    public const string TaiKhoan = "TaiKhoan";
    public const string GiaBan = "GiaBan";
    public const string DonHang = "DonHang";
    public const string ThuMua = "ThuMua";
    public const string KhoBe = "KhoBe";
    public const string CongNo = "CongNo";
    public const string HeThong = "HeThong";
}

public sealed class AuditLogDto
{
    public long MaNK { get; set; }
    public DateTime ThoiGian { get; set; }
    public int? MaND { get; set; }
    public string? TenDangNhap { get; set; }
    public string? HoTenNguoiThucHien { get; set; }
    public string PhanHe { get; set; } = string.Empty;
    public string HanhDong { get; set; } = string.Empty;
    public string? DoiTuong { get; set; }
    public string MoTa { get; set; } = string.Empty;
    public string MucDo { get; set; } = AuditLevels.Info;
}

public sealed class HealthCheckResponse
{
    public string Status { get; set; } = string.Empty;
    public string Mode { get; set; } = string.Empty;
    public bool DatabaseConnected { get; set; }
    public DateTime ServerTime { get; set; }
}

public sealed class LoiNhuanGopHoaDonDto
{
    public long MaHD { get; set; }
    public string SoHoaDon { get; set; } = string.Empty;
    public DateTime NgayHoanTat { get; set; }
    public string LoaiDon { get; set; } = string.Empty;
    public int MaKH { get; set; }
    public string TenKH { get; set; } = string.Empty;
    public string LoaiKhachHang { get; set; } = string.Empty;
    public decimal DoanhThuThuan { get; set; }
    public decimal GiaVonHangBan { get; set; }
    public decimal ThietHaiHangHoan { get; set; }
    public decimal LoiNhuanGopHoaDon { get; set; }
}

public sealed class BaoCaoPnLNgayDto
{
    public DateTime Ngay { get; set; }
    public decimal DoanhThuThuan { get; set; }
    public decimal GiaVonHangBan { get; set; }
    public decimal ThietHaiHangHoan { get; set; }
    public decimal ThietHaiDieuChinhBe { get; set; }
    public decimal LoiNhuanGopThuan { get; set; }
}

public sealed class KiemToanSoDuDto
{
    public string LoaiBatThuong { get; set; } = string.Empty;
    public int MaDoiTuong { get; set; }
    public string MoTa { get; set; } = string.Empty;
    public decimal GiaTriBangChinh { get; set; }
    public decimal GiaTriSoCai { get; set; }
}
