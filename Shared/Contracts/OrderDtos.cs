namespace Seafood.Shared.Contracts;

public sealed record HoaDonItemRequest(
    int MaMH,
    decimal SoLuong
);

public sealed record CreateHoaDonRequest(
    int MaKH,
    bool GiaoNgayTaiQuay,
    string? NguoiGiaoHang,
    decimal DaThanhToan,
    string? HinhThucTT,
    string? MaVietQR,
    string? GhiChu,
    List<HoaDonItemRequest> ChiTiet
);

public sealed record NghiemThuItemRequest(
    long MaCTHD,
    decimal SoLuongThucNhan
);

public sealed record NghiemThuRequest(
    decimal SoTienKhachGui,
    string? HinhThucTT,
    string? GhiChu,
    List<NghiemThuItemRequest> KetQuaGiao
);

public sealed record XuLyHangHoanItemRequest(
    long MaCTHD,
    decimal SoLuong,
    byte HuongXuLy,
    int? MaMHDich,
    string? GhiChu
);

public sealed record DuyetHoanHangRequest(
    decimal? DaThanhToanChot,
    string? HinhThucTTChot,
    string? GhiChuDuyet,
    List<XuLyHangHoanItemRequest> DanhSachXuLy
);

public sealed record TuChoiNghiemThuRequest(
    string LyDoTuChoi
);

public sealed class HoaDonChoXuLyDto
{
    public long MaHD { get; set; }
    public string SoHoaDon { get; set; } = string.Empty;
    public DateTime NgayLap { get; set; }
    public byte TrangThai { get; set; }
    public string TenTrangThai { get; set; } = string.Empty;
    public int MaKH { get; set; }
    public string TenKH { get; set; } = string.Empty;
    public string? SoDienThoai { get; set; }
    public string? NguoiGiaoHang { get; set; }
    public string NguoiLap { get; set; } = string.Empty;
    public int? MaNguoiNghiemThu { get; set; }
    public string? NguoiNghiemThu { get; set; }
    public DateTime? NgayDuyet { get; set; }
    public decimal TongTien { get; set; }
    public decimal TienTamThu { get; set; }
    public string? HinhThucTT { get; set; }
    public string? LyDoTuChoi { get; set; }
    public decimal TongKgXuat { get; set; }
    public decimal TongKgThucNhan { get; set; }
    public decimal TongKgHoan { get; set; }
}

public sealed class HoaDonSummaryDto
{
    public long MaHD { get; set; }
    public string SoHoaDon { get; set; } = string.Empty;
    public int MaKH { get; set; }
    public string TenKH { get; set; } = string.Empty;
    public int MaNV { get; set; }
    public string TenNV { get; set; } = string.Empty;
    public string LoaiDon { get; set; } = string.Empty;
    public string? NguoiGiaoHang { get; set; }
    public DateTime NgayLap { get; set; }
    public DateTime? NgayHoanTat { get; set; }
    public decimal TongTien { get; set; }
    public decimal TienTamThu { get; set; }
    public decimal DaThanhToan { get; set; }
    public decimal ConNo { get; set; }
    public string? HinhThucTT { get; set; }
    public string? GhiChu { get; set; }
    public byte TrangThai { get; set; }
    public string? LyDoTuChoi { get; set; }
    public string? LyDoHuy { get; set; }
}

public sealed class ChiTietHoaDonDto
{
    public long MaCTHD { get; set; }
    public long MaHD { get; set; }
    public int MaMH { get; set; }
    public string MaSKU { get; set; } = string.Empty;
    public string TenMH { get; set; } = string.Empty;
    public decimal SoLuongXuat { get; set; }
    public decimal SoLuongThucNhan { get; set; }
    public decimal SoLuongHoan { get; set; }
    public decimal DonGiaBan { get; set; }
    public string LoaiGiaApDung { get; set; } = string.Empty;
    public decimal? GiaVonLucBan { get; set; }
    public decimal ThanhTienThucTe { get; set; }
}

public sealed class LichSuNghiemThuDto
{
    public long MaLSNT { get; set; }
    public long MaHD { get; set; }
    public int LanThu { get; set; }
    public string HanhDong { get; set; } = string.Empty;
    public int NguoiThucHien { get; set; }
    public string TenNguoiThucHien { get; set; } = string.Empty;
    public DateTime ThoiGian { get; set; }
    public decimal TongKgThucNhan { get; set; }
    public decimal TongKgHoan { get; set; }
    public decimal TienTamThu { get; set; }
    public string? GhiChu { get; set; }
}

public sealed class XuLyHangHoanDto
{
    public long MaXLHH { get; set; }
    public long MaCTHD { get; set; }
    public decimal SoLuong { get; set; }
    public byte HuongXuLy { get; set; }
    public int? MaMHDich { get; set; }
    public decimal GiaTriThietHai { get; set; }
    public string? GhiChu { get; set; }
    public int NguoiXuLy { get; set; }
    public DateTime NgayXuLy { get; set; }
}

public sealed record HoaDonDetailDto(
    HoaDonSummaryDto Header,
    List<ChiTietHoaDonDto> ChiTiet,
    List<LichSuNghiemThuDto> LichSuNghiemThu,
    List<XuLyHangHoanDto> XuLyHangHoan
);
