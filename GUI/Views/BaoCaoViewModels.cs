using Seafood.Shared.Contracts;

namespace GUI.Views;

internal sealed class PnLRowVM
{
    public DateTime Ngay { get; }
    public decimal DoanhThuThuan { get; }
    public decimal GiaVonHangBan { get; }
    public decimal TongThietHai { get; }
    public decimal LoiNhuanGopThuan { get; }
    public string MauLoiNhuan => LoiNhuanGopThuan >= 0m ? "#16A34A" : "#DC2626";
    public string BienLaiHienThi => DoanhThuThuan > 0m ? $"{(LoiNhuanGopThuan / DoanhThuThuan * 100m):0.0}%" : "—";

    public PnLRowVM(BaoCaoPnLNgayDto dto)
    {
        Ngay = dto.Ngay;
        DoanhThuThuan = dto.DoanhThuThuan;
        GiaVonHangBan = dto.GiaVonHangBan;
        TongThietHai = dto.ThietHaiHangHoan + dto.ThietHaiDieuChinhBe;
        LoiNhuanGopThuan = dto.LoiNhuanGopThuan;
    }
}

internal sealed class LaiHoaDonRowVM
{
    public string SoHoaDon { get; }
    public DateTime NgayHoanTat { get; }
    public string TenKH { get; }
    public string TenLoaiDon { get; }
    public string MauNenLoai { get; }
    public string MauChuLoai { get; }
    public decimal DoanhThuThuan { get; }
    public decimal GiaVonHangBan { get; }
    public decimal ThietHaiHangHoan { get; }
    public decimal LoiNhuanGopHoaDon { get; }
    public string MauLoiNhuan => LoiNhuanGopHoaDon >= 0m ? "#16A34A" : "#DC2626";
    public string BienLaiHienThi => DoanhThuThuan > 0m ? $"{(LoiNhuanGopHoaDon / DoanhThuThuan * 100m):0.0}%" : "—";
    public string ToolTipChiTiet =>
        $"{SoHoaDon} — {TenKH}\n" +
        $"• Doanh thu thuần: {DoanhThuThuan:N0} VNĐ\n" +
        $"• Giá vốn: {GiaVonHangBan:N0} VNĐ\n" +
        $"• Thiệt hại hoàn: {ThietHaiHangHoan:N0} VNĐ\n" +
        $"• Lợi nhuận gộp: {LoiNhuanGopHoaDon:N0} VNĐ ({BienLaiHienThi})";

    public LaiHoaDonRowVM(LoiNhuanGopHoaDonDto dto)
    {
        SoHoaDon = dto.SoHoaDon;
        NgayHoanTat = dto.NgayHoanTat;
        TenKH = dto.TenKH;
        bool si = dto.LoaiDon == "BanSi";
        TenLoaiDon = si ? "Bán sỉ" : "Bán lẻ";
        MauNenLoai = si ? "#EFF6FF" : "#F0FDF4";
        MauChuLoai = si ? "#0070F4" : "#15803D";
        DoanhThuThuan = dto.DoanhThuThuan;
        GiaVonHangBan = dto.GiaVonHangBan;
        ThietHaiHangHoan = dto.ThietHaiHangHoan;
        LoiNhuanGopHoaDon = dto.LoiNhuanGopHoaDon;
    }
}

internal sealed class TopSanPhamRowVM
{
    public int Hang { get; }
    public string MaSKU { get; }
    public string TenMH { get; }
    public string TenNhom { get; }
    public decimal TongKgBan { get; }
    public int SoHoaDon { get; }
    public decimal DoanhThu { get; }
    public decimal LoiNhuanGop { get; }
    public string MauLoiNhuan => LoiNhuanGop >= 0m ? "#16A34A" : "#DC2626";

    public TopSanPhamRowVM(int hang, TopMatHangBanChayDto dto)
    {
        Hang = hang;
        MaSKU = dto.MaSKU;
        TenMH = dto.TenMH;
        TenNhom = dto.TenNhom;
        TongKgBan = dto.TongKgBan;
        SoHoaDon = dto.SoHoaDon;
        DoanhThu = dto.DoanhThu;
        LoiNhuanGop = dto.LoiNhuanGop;
    }
}

internal sealed class TonTheoNhomRowVM
{
    public string TenNhom { get; set; } = string.Empty;
    public decimal TongKgTon { get; set; }
    public decimal GiaTriVon { get; set; }
    public int SoSapHet { get; set; }
}
