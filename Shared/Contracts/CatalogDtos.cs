namespace Seafood.Shared.Contracts;

public sealed class KhoBeDto
{
    public int MaBe { get; set; }
    public string TenBe { get; set; } = string.Empty;
    public string? MoTa { get; set; }
    public bool TrangThai { get; set; }
}

public sealed record SaveKhoBeRequest(
    int? MaBe,
    string TenBe,
    string? MoTa,
    bool TrangThai = true
);

public sealed class NhomHangDto
{
    public int MaNhom { get; set; }
    public string TenNhom { get; set; } = string.Empty;
    public decimal? NguongKgGiaSi { get; set; }
    public decimal PhanTramGiamGia { get; set; }
    public string? MoTa { get; set; }
    public bool TrangThai { get; set; }
}

public sealed record SaveNhomHangRequest(
    int? MaNhom,
    string TenNhom,
    decimal? NguongKgGiaSi,
    string? MoTa,
    bool TrangThai = true,
    decimal PhanTramGiamGia = 0m
);

/// <summary>DTO an toàn cho màn hình POS / Nhân viên (không có GiaThuMua và GiaVonBinhQuan).</summary>
public sealed class MatHangPosDto
{
    public int MaMH { get; set; }
    public string MaSKU { get; set; } = string.Empty;
    public string TenMH { get; set; } = string.Empty;
    public int MaNhom { get; set; }
    public string TenNhom { get; set; } = string.Empty;
    public decimal? NguongKgGiaSi { get; set; }
    public decimal PhanTramGiamGia { get; set; }
    public int? MaBe { get; set; }
    public string? TenBe { get; set; }
    public decimal SoLuongTon { get; set; }
    public decimal NguongTonToiThieu { get; set; }
    public decimal GiaBanSi { get; set; }
    public decimal GiaBanLe { get; set; }
    public bool CanhBaoSapHet { get; set; }
}

/// <summary>DTO đầy đủ cho Chủ sở hữu (kèm GiaThuMua, GiaVonBinhQuan, TrangThai).</summary>
public sealed class MatHangAdminDto
{
    public int MaMH { get; set; }
    public string MaSKU { get; set; } = string.Empty;
    public string TenMH { get; set; } = string.Empty;
    public int MaNhom { get; set; }
    public string TenNhom { get; set; } = string.Empty;
    public int? MaBe { get; set; }
    public string? TenBe { get; set; }
    public decimal SoLuongTon { get; set; }
    public decimal NguongTonToiThieu { get; set; }
    public decimal GiaThuMua { get; set; }
    public decimal GiaBanSi { get; set; }
    public decimal GiaBanLe { get; set; }
    public decimal GiaVonBinhQuan { get; set; }
    public bool TrangThai { get; set; }
}

public sealed record CreateMatHangRequest(
    string MaSKU,
    string TenMH,
    int MaNhom,
    int? MaBe,
    decimal NguongTonToiThieu,
    decimal GiaThuMua,
    decimal GiaBanSi,
    decimal GiaBanLe
);

public sealed record UpdateMatHangRequest(
    string MaSKU,
    string TenMH,
    int MaNhom,
    int? MaBe,
    decimal NguongTonToiThieu,
    bool TrangThai = true
);

public sealed record UpdatePriceRequest(
    decimal GiaThuMua,
    decimal GiaBanSi,
    decimal GiaBanLe
);

public sealed record DeleteMatHangResponse(
    bool DeletedPermanently,
    string Message
);

public sealed class LichSuBangGiaDto
{
    public long MaLSG { get; set; }
    public int MaMH { get; set; }
    public decimal GiaThuMua { get; set; }
    public decimal GiaBanSi { get; set; }
    public decimal GiaBanLe { get; set; }
    public DateTime NgayApDung { get; set; }
    public int NguoiCapNhat { get; set; }
    public string? TenNguoiCapNhat { get; set; }
}

public sealed class NguoiDungDto
{
    public int MaND { get; set; }
    public string TenDangNhap { get; set; } = string.Empty;
    public string HoTen { get; set; } = string.Empty;
    public string? SoDienThoai { get; set; }
    public string VaiTro { get; set; } = string.Empty;
    public byte SoLanDangNhapSai { get; set; }
    public DateTime? KhoaDenLuc { get; set; }
    public bool BatBuocDoiMatKhau { get; set; }
    public bool TrangThai { get; set; }
    public DateTime NgayTao { get; set; }
}

public sealed record SaveNguoiDungRequest(
    int? MaND,
    string TenDangNhap,
    string? MatKhau,
    string HoTen,
    string? SoDienThoai,
    string VaiTro,
    bool TrangThai = true
);
