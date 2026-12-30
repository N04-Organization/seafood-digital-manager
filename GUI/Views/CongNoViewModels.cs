using System.ComponentModel;
using System.Windows;
using Seafood.Shared.Contracts;

namespace GUI.Views;

internal sealed record DoiTuongLocItem(int? MaKH, int? MaNCC, string TenHienThi)
{
    public override string ToString() => TenHienThi;
}

internal sealed class KhachNoRowVM
{
    public KhachHangDto Goc { get; }
    public string TenKH => Goc.TenKH;
    public string LoaiHienThi => Goc.LoaiKhachHang == CustomerTypes.DaiLy
        ? "Đại lý"
        : Goc.LoaiKhachHang == CustomerTypes.NhaHang
            ? "Nhà hàng"
            : "Khách lẻ";
    public string SoDienThoai => string.IsNullOrWhiteSpace(Goc.SoDienThoai) ? "—" : Goc.SoDienThoai;
    public decimal DuNoPhaiThu => Goc.DuNoPhaiThu;

    public KhachNoRowVM(KhachHangDto goc) => Goc = goc;
}

internal sealed class NccNoRowVM
{
    public NhaCungCapDto Goc { get; }
    public string TenNCC => Goc.TenNCC;
    public string TaiKhoanHienThi => string.IsNullOrWhiteSpace(Goc.NganHang) && string.IsNullOrWhiteSpace(Goc.SoTaiKhoan)
        ? "Chưa cập nhật STK"
        : $"{Goc.NganHang} • {Goc.SoTaiKhoan}".Trim(' ', '•');
    public decimal DuNoPhaiTra => Goc.DuNoPhaiTra;

    public NccNoRowVM(NhaCungCapDto goc) => Goc = goc;
}

internal sealed class SoQuyNgayRowVM
{
    public bool LaTatCa { get; }
    public DateTime? Ngay { get; }
    public string NgayHienThi => LaTatCa ? "Tất cả ngày" : Ngay!.Value.ToString("dd/MM/yyyy");

    public decimal ThuTienMat { get; }
    public decimal ChiTienMat { get; }
    public decimal TienMatTamGiu { get; }
    public decimal ThucTeTrongKet { get; }
    public decimal ThuVietQR { get; }
    public decimal VietQRTamGiu { get; }
    public decimal ChiChuyenKhoan { get; }

    public string ThuTMHienThi => ThuTienMat == 0m ? "—" : $"{ThuTienMat:N0}";
    public string ChiTMHienThi => ChiTienMat == 0m ? "—" : $"{ChiTienMat:N0}";
    public string ThucTeKetHienThi => ThucTeTrongKet == 0m
        ? "—"
        : (ThucTeTrongKet > 0m ? $"+{ThucTeTrongKet:N0}" : $"{ThucTeTrongKet:N0}");

    public string MauThuTM => ThuTienMat == 0m ? "#CBD5E1" : "#0070F4";
    public string MauChiTM => ChiTienMat == 0m ? "#CBD5E1" : "#DC2626";
    public string MauThucTeKet => ThucTeTrongKet == 0m
        ? "#CBD5E1"
        : (ThucTeTrongKet > 0m ? "#0F172A" : "#DC2626");

    public string ToolTipChiTiet =>
        $"{(LaTatCa ? "Tổng toàn kỳ đang chọn" : $"Ngày {NgayHienThi}")}\n" +
        $"• Thu tiền mặt: {ThuTienMat:N0} VNĐ\n" +
        $"• Chi tiền mặt: {ChiTienMat:N0} VNĐ\n" +
        $"• TM tạm giữ (chờ duyệt): {TienMatTamGiu:N0} VNĐ\n" +
        $"• Thực tế trong két: {ThucTeTrongKet:N0} VNĐ\n" +
        $"• Thu chuyển khoản (gồm tạm giữ): {(ThuVietQR + VietQRTamGiu):N0} VNĐ\n" +
        $"• Chi chuyển khoản: {ChiChuyenKhoan:N0} VNĐ";

    public SoQuyNgayRowVM(SoQuyNgayDto dto)
    {
        LaTatCa = false;
        Ngay = dto.Ngay.Date;
        ThuTienMat = dto.ThuTienMatChinhThuc;
        ChiTienMat = dto.ChiTienMatChinhThuc;
        TienMatTamGiu = dto.TienMatTamGiuChoDuyet;
        ThucTeTrongKet = dto.ChenhLechTienMatThucTeTrongKet;
        ThuVietQR = dto.ThuVietQRChinhThuc;
        VietQRTamGiu = dto.VietQRTamGiuChoDuyet;
        ChiChuyenKhoan = dto.ChiChuyenKhoan;
    }

    private SoQuyNgayRowVM(
        decimal thuTm,
        decimal chiTm,
        decimal tmTamGiu,
        decimal thucTeKet,
        decimal thuQr,
        decimal qrTamGiu,
        decimal chiCk)
    {
        LaTatCa = true;
        Ngay = null;
        ThuTienMat = thuTm;
        ChiTienMat = chiTm;
        TienMatTamGiu = tmTamGiu;
        ThucTeTrongKet = thucTeKet;
        ThuVietQR = thuQr;
        VietQRTamGiu = qrTamGiu;
        ChiChuyenKhoan = chiCk;
    }

    public static SoQuyNgayRowVM TaoDongTatCa(IReadOnlyList<SoQuyNgayDto> ds) =>
        new(
            ds.Sum(x => x.ThuTienMatChinhThuc),
            ds.Sum(x => x.ChiTienMatChinhThuc),
            ds.Sum(x => x.TienMatTamGiuChoDuyet),
            ds.Sum(x => x.ChenhLechTienMatThucTeTrongKet),
            ds.Sum(x => x.ThuVietQRChinhThuc),
            ds.Sum(x => x.VietQRTamGiuChoDuyet),
            ds.Sum(x => x.ChiChuyenKhoan));
}

internal sealed class ChungTuQuyRowVM
{
    public long MaPhieu { get; }
    public string LoaiPhieuApi { get; }
    public bool LaPhieuThu => string.Equals(LoaiPhieuApi, "PhieuThu", StringComparison.Ordinal);
    public string SoChungTu { get; }
    public DateTime NgayLap { get; }
    public string TenDoiTac { get; }
    public string ChungTuGoc { get; }
    public bool LaPhieuDocLap { get; }
    public string HinhThucHienThi { get; }
    public decimal SoTien { get; }
    public string SoTienCoDauHienThi => DaHuy
        ? $"{SoTien:N0}"
        : (LaPhieuThu ? $"+{SoTien:N0}" : $"−{SoTien:N0}");
    public string MauSoTien { get; }
    public bool DaHuy { get; }
    public string TenTrangThai { get; }
    public string MauNenTrangThai { get; }
    public string MauChuTrangThai { get; }
    public string NguoiLap { get; }
    public string GhiChuHienThi { get; }
    public DateTime? NgayXacNhanSaoKe { get; }

    public string ThongTinPhuNguon => $"{ChungTuGoc} • {NguoiLap}";
    public Visibility HienNutHuy { get; }
    public bool CoTheHuy => !DaHuy && LaPhieuDocLap;
    public string ToolTipNutHuy => DaHuy
        ? "Phiếu này đã được hủy trước đó"
        : (!LaPhieuDocLap
            ? $"Phiếu gắn chứng từ gốc ({ChungTuGoc}) — vui lòng hủy từ Hóa đơn / Phiếu thu mua gốc"
            : "Hủy phiếu độc lập và tự động hoàn hồi công nợ");

    public string ToolTipChiTiet =>
        $"{(LaPhieuThu ? "Phiếu thu" : "Phiếu chi")}: {SoChungTu}\n" +
        $"• Thời gian: {NgayLap:dd/MM/yyyy HH:mm}\n" +
        $"• Đối tác: {TenDoiTac}\n" +
        $"• Chứng từ gốc: {ChungTuGoc}\n" +
        $"• Hình thức: {HinhThucHienThi}\n" +
        $"• Số tiền: {SoTien:N0} VNĐ\n" +
        $"• Trạng thái: {TenTrangThai}" +
        (NgayXacNhanSaoKe.HasValue ? $" (Khớp sao kê: {NgayXacNhanSaoKe:dd/MM/yyyy HH:mm})" : string.Empty) +
        $"\n• Người lập: {NguoiLap}\n" +
        $"• Ghi chú: {GhiChuHienThi}";

    public ChungTuQuyRowVM(PhieuThuDto pt, bool isOwner)
    {
        MaPhieu = pt.MaPT;
        LoaiPhieuApi = "PhieuThu";
        SoChungTu = pt.SoPhieuThu;
        NgayLap = pt.NgayThu;
        TenDoiTac = pt.TenKH;
        LaPhieuDocLap = !pt.MaHD.HasValue;
        ChungTuGoc = string.IsNullOrWhiteSpace(pt.SoHoaDon) ? "Gạch nợ độc lập" : pt.SoHoaDon;
        HinhThucHienThi = pt.HinhThucTT == PaymentMethods.VietQR ? "Chuyển khoản" : "Tiền mặt";
        SoTien = pt.SoTien;
        MauSoTien = pt.TrangThai == 2 ? "#94A3B8" : "#15803D";
        DaHuy = pt.TrangThai == 2;
        TenTrangThai = pt.TrangThai == 2
            ? "Đã hủy"
            : (pt.HinhThucTT == PaymentMethods.VietQR && !pt.DaXacNhanSaoKe ? "Chờ sao kê" : "Hiệu lực");
        MauNenTrangThai = pt.TrangThai == 2
            ? "#FEE2E2"
            : (pt.HinhThucTT == PaymentMethods.VietQR && !pt.DaXacNhanSaoKe ? "#FEF3C7" : "#DCFCE7");
        MauChuTrangThai = pt.TrangThai == 2
            ? "#DC2626"
            : (pt.HinhThucTT == PaymentMethods.VietQR && !pt.DaXacNhanSaoKe ? "#B45309" : "#15803D");
        NguoiLap = pt.NguoiLap;
        GhiChuHienThi = pt.TrangThai == 2 && !string.IsNullOrWhiteSpace(pt.LyDoHuy)
            ? $"Hủy: {pt.LyDoHuy}"
            : (string.IsNullOrWhiteSpace(pt.GhiChu) ? "—" : pt.GhiChu);
        NgayXacNhanSaoKe = pt.NgayXacNhanSaoKe;
        HienNutHuy = isOwner ? Visibility.Visible : Visibility.Collapsed;
    }

    public ChungTuQuyRowVM(PhieuChiDto pc, bool isOwner)
    {
        MaPhieu = pc.MaPC;
        LoaiPhieuApi = "PhieuChi";
        SoChungTu = pc.SoPhieuChi;
        NgayLap = pc.NgayChi;
        TenDoiTac = pc.TenNCC;
        LaPhieuDocLap = !pc.MaPTM.HasValue;
        ChungTuGoc = string.IsNullOrWhiteSpace(pc.SoPhieuThuMua) ? "Trả nợ độc lập" : pc.SoPhieuThuMua;
        HinhThucHienThi = pc.HinhThucTT == PaymentMethods.ChuyenKhoan ? "Chuyển khoản" : "Tiền mặt";
        SoTien = pc.SoTien;
        MauSoTien = pc.TrangThai == 2 ? "#94A3B8" : "#DC2626";
        DaHuy = pc.TrangThai == 2;
        TenTrangThai = pc.TrangThai == 2 ? "Đã hủy" : "Hiệu lực";
        MauNenTrangThai = pc.TrangThai == 2 ? "#FEE2E2" : "#DCFCE7";
        MauChuTrangThai = pc.TrangThai == 2 ? "#DC2626" : "#15803D";
        NguoiLap = pc.NguoiLap;
        GhiChuHienThi = pc.TrangThai == 2 && !string.IsNullOrWhiteSpace(pc.LyDoHuy)
            ? $"Hủy: {pc.LyDoHuy}"
            : (string.IsNullOrWhiteSpace(pc.GhiChu) ? "—" : pc.GhiChu);
        HienNutHuy = isOwner ? Visibility.Visible : Visibility.Collapsed;
    }
}

internal sealed class VietQrRowVM : INotifyPropertyChanged
{
    private bool _isSelected;

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public long MaPT { get; }
    public string SoPhieuThu { get; }
    public DateTime NgayThu { get; }
    public string TenKH { get; }
    public string SoHoaDonHienThi { get; }
    public decimal SoTien { get; }
    public string NguoiThu { get; }
    public string ThongTinPhuNguon => $"{SoHoaDonHienThi} • {NguoiThu}";
    public string ThoiGianChoHienThi { get; }
    public string MauNenCanhBao { get; }
    public string MauChuCanhBao { get; }
    public string GhiChu { get; }
    public bool DaXacNhan { get; }

    public string ToolTipChiTiet =>
        $"{SoPhieuThu} — {TenKH}\n" +
        $"• Ngày thu: {NgayThu:dd/MM/yyyy HH:mm}\n" +
        $"• Nguồn: {SoHoaDonHienThi}\n" +
        $"• Người thu: {NguoiThu}\n" +
        $"• Số tiền: {SoTien:N0} VNĐ\n" +
        $"• Trạng thái: {ThoiGianChoHienThi}\n" +
        $"• Ghi chú: {GhiChu}";

    public VietQrRowVM(VietQRChuaDoiSoatDto dto)
    {
        MaPT = dto.MaPT;
        SoPhieuThu = dto.SoPhieuThu;
        NgayThu = dto.NgayThu;
        TenKH = dto.TenKH;
        SoHoaDonHienThi = string.IsNullOrWhiteSpace(dto.SoHoaDon) ? "Phiếu thu nợ" : dto.SoHoaDon;
        SoTien = dto.SoTien;
        NguoiThu = dto.NguoiThu;
        ThoiGianChoHienThi = dto.CanhBaoQuaHan24h ? $"Quá hạn ({dto.SoGioChoXacNhan}h)" : $"Chờ {dto.SoGioChoXacNhan}h";
        MauNenCanhBao = dto.CanhBaoQuaHan24h ? "#FEE2E2" : "#FEF3C7";
        MauChuCanhBao = dto.CanhBaoQuaHan24h ? "#DC2626" : "#B45309";
        GhiChu = string.IsNullOrWhiteSpace(dto.GhiChu) ? "—" : dto.GhiChu;
        DaXacNhan = false;
    }

    public VietQrRowVM(PhieuThuDto pt)
    {
        MaPT = pt.MaPT;
        SoPhieuThu = pt.SoPhieuThu;
        NgayThu = pt.NgayThu;
        TenKH = pt.TenKH;
        SoHoaDonHienThi = string.IsNullOrWhiteSpace(pt.SoHoaDon) ? "Phiếu thu nợ" : pt.SoHoaDon;
        SoTien = pt.SoTien;
        NguoiThu = pt.NguoiLap;
        ThoiGianChoHienThi = pt.NgayXacNhanSaoKe.HasValue
            ? $"Khớp {pt.NgayXacNhanSaoKe.Value:dd/MM HH:mm}"
            : "Đã xác nhận";
        MauNenCanhBao = "#DCFCE7";
        MauChuCanhBao = "#15803D";
        GhiChu = string.IsNullOrWhiteSpace(pt.GhiChu) ? "—" : pt.GhiChu;
        DaXacNhan = true;
    }
}

internal sealed class SoCongNoRowVM
{
    public DateTime NgayGhiNhan { get; }
    public string TenLoaiDoiTuong { get; }
    public string MauChuDoiTuong { get; }
    public string TenDoiTuongHienThi { get; }
    public string TenGiaoDich { get; }
    public string SoChungTu { get; }
    public decimal DuNoTruoc { get; }
    public decimal PhatSinhTang { get; }
    public decimal PhatSinhGiam { get; }
    public decimal DuNoSau { get; }
    public string TenNguoiThucHienHienThi { get; }
    public string GhiChu { get; }

    public string NghiepVuVaNguoiThucHien => $"{TenGiaoDich} • {TenNguoiThucHienHienThi}";
    public string DuNoTruocHienThi => DuNoTruoc == 0m ? "—" : $"{DuNoTruoc:N0}";
    public string PhatSinhTangHienThi => PhatSinhTang == 0m ? "—" : $"+{PhatSinhTang:N0}";
    public string PhatSinhGiamHienThi => PhatSinhGiam == 0m ? "—" : $"−{PhatSinhGiam:N0}";
    public string DuNoSauHienThi => $"{DuNoSau:N0}";

    public string MauPhatSinhTang => PhatSinhTang == 0m ? "#CBD5E1" : "#DC2626";
    public string MauPhatSinhGiam => PhatSinhGiam == 0m ? "#CBD5E1" : "#15803D";

    public string ToolTipChiTiet =>
        $"{TenDoiTuongHienThi} ({TenLoaiDoiTuong})\n" +
        $"• Chứng từ: {SoChungTu} — {TenGiaoDich}\n" +
        $"• Thời gian: {NgayGhiNhan:dd/MM/yyyy HH:mm}\n" +
        $"• Dư nợ trước: {DuNoTruoc:N0} VNĐ\n" +
        $"• Phát sinh tăng: {PhatSinhTang:N0} VNĐ\n" +
        $"• Phát sinh giảm: {PhatSinhGiam:N0} VNĐ\n" +
        $"• Dư nợ sau: {DuNoSau:N0} VNĐ\n" +
        $"• Người thực hiện: {TenNguoiThucHienHienThi}\n" +
        $"• Ghi chú: {GhiChu}";

    public static string DichLoaiGiaoDich(string? loai) => loai switch
    {
        "HOA_DON" => "Hóa đơn ghi nợ",
        "PHIEU_THU" => "Phiếu thu nợ",
        "HUY_HOA_DON" => "Hủy hóa đơn",
        "HUY_PHIEU_THU" => "Hủy phiếu thu",
        "PHIEU_THU_MUA" => "Thu mua ghi nợ",
        "PHIEU_CHI" => "Phiếu chi trả nợ",
        "HUY_PTM" => "Hủy thu mua",
        "HUY_PHIEU_CHI" => "Hủy phiếu chi",
        _ => loai ?? string.Empty
    };

    public SoCongNoRowVM(SoCongNoDto dto)
    {
        NgayGhiNhan = dto.NgayGhiNhan;
        bool laKh = dto.MaKH.HasValue;
        TenLoaiDoiTuong = laKh ? "Khách hàng" : "Nhà cung cấp";
        MauChuDoiTuong = laKh ? "#0070F4" : "#15803D";
        TenDoiTuongHienThi = !string.IsNullOrWhiteSpace(dto.TenDoiTuong)
            ? dto.TenDoiTuong
            : (laKh ? $"KH #{dto.MaKH}" : $"NCC #{dto.MaNCC}");
        TenGiaoDich = DichLoaiGiaoDich(dto.LoaiGiaoDich);
        SoChungTu = dto.SoChungTu;
        DuNoTruoc = dto.DuNoTruoc;
        PhatSinhTang = dto.PhatSinhTang;
        PhatSinhGiam = dto.PhatSinhGiam;
        DuNoSau = dto.DuNoSau;
        TenNguoiThucHienHienThi = !string.IsNullOrWhiteSpace(dto.TenNguoiThucHien)
            ? dto.TenNguoiThucHien
            : $"NV #{dto.NguoiThucHien}";
        GhiChu = string.IsNullOrWhiteSpace(dto.GhiChu) ? "—" : dto.GhiChu;
    }
}
