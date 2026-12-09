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
    public string? GhiChu { get; set; }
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
