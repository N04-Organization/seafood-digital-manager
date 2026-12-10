namespace Seafood.Shared.Contracts;

public sealed record PhieuThuMuaItemRequest(
    int MaMH,
    decimal SoLuong,
    decimal DonGiaNhap
);

public sealed record CreatePhieuThuMuaRequest(
    int MaNCC,
    decimal DaThanhToan,
    string HinhThucTT,
    string? GhiChu,
    List<PhieuThuMuaItemRequest> ChiTiet,
    DateTime? NgayNhap = null
);

public sealed record CancelVoucherRequest(
    string LyDoHuy
);

public sealed class PhieuThuMuaSummaryDto
{
    public long MaPTM { get; set; }
    public string SoPhieu { get; set; } = string.Empty;
    public int MaNCC { get; set; }
    public string TenNCC { get; set; } = string.Empty;
    public int MaNV { get; set; }
    public string TenNV { get; set; } = string.Empty;
    public DateTime NgayNhap { get; set; }
    public decimal TongTien { get; set; }
    public decimal DaThanhToan { get; set; }
    public decimal ConNo { get; set; }
    public string HinhThucTT { get; set; } = string.Empty;
    public string? GhiChu { get; set; }
    public byte TrangThai { get; set; }
    public string? LyDoHuy { get; set; }
}

public sealed class ChiTietThuMuaDto
{
    public long MaCTTM { get; set; }
    public long MaPTM { get; set; }
    public int MaMH { get; set; }
    public string MaSKU { get; set; } = string.Empty;
    public string TenMH { get; set; } = string.Empty;
    public decimal SoLuong { get; set; }
    public decimal DonGiaNhap { get; set; }
    public decimal ThanhTien { get; set; }
}

public sealed record PhieuThuMuaDetailDto(
    PhieuThuMuaSummaryDto Header,
    List<ChiTietThuMuaDto> ChiTiet
);
