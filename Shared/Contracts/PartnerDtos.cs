namespace Seafood.Shared.Contracts;

public sealed class KhachHangDto
{
    public int MaKH { get; set; }
    public string TenKH { get; set; } = string.Empty;
    public string LoaiKhachHang { get; set; } = string.Empty;
    public string? SoDienThoai { get; set; }
    public string? DiaChi { get; set; }
    public decimal DuNoPhaiThu { get; set; }
    public bool LaMacDinh { get; set; }
    public bool TrangThai { get; set; }
}

public sealed record SaveKhachHangRequest(
    int? MaKH,
    string TenKH,
    string LoaiKhachHang,
    string? SoDienThoai,
    string? DiaChi,
    bool TrangThai = true
);

public sealed class NhaCungCapDto
{
    public int MaNCC { get; set; }
    public string TenNCC { get; set; } = string.Empty;
    public string LoaiNCC { get; set; } = string.Empty;
    public string? SoDienThoai { get; set; }
    public string? DiaChi { get; set; }
    public string? SoTaiKhoan { get; set; }
    public string? NganHang { get; set; }
    public decimal DuNoPhaiTra { get; set; }
    public bool TrangThai { get; set; }
}

public sealed record SaveNhaCungCapRequest(
    int? MaNCC,
    string TenNCC,
    string LoaiNCC,
    string? SoDienThoai,
    string? DiaChi,
    string? SoTaiKhoan,
    string? NganHang,
    bool TrangThai = true
);
