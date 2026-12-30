using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GUI.BLL;
using Seafood.Shared.Contracts;

namespace GUI.Views.Popups;

public partial class frmXemTruocHoaDon : Window
{
    private readonly string _soHoaDon;

    public frmXemTruocHoaDon(HoaDonDetailDto detail)
    {
        InitializeComponent();

        HoaDonSummaryDto h = detail.Header;
        _soHoaDon = h.SoHoaDon;

        CauHinhHeThongDTO cfg = CauHinhHeThongBLL.HienTai;
        lbl_TenCuaHangIn.Text = cfg.TenCuaHang.ToUpperInvariant();
        lbl_ThongTinCuaHangIn.Text = $"ĐC: {cfg.DiaChi}  •  SĐT: {CauHinhHeThongBLL.DinhDangSoDienThoai(cfg.SoDienThoai)}  •  MST: {cfg.MaSoThue}";
        lbl_CauChaoCuoiIn.Text = string.IsNullOrWhiteSpace(cfg.CauChaoCuoiHoaDon)
            ? "Cảm ơn quý khách! Hẹn gặp lại."
            : cfg.CauChaoCuoiHoaDon;

        lbl_SoHoaDonIn.Text = $"Số hóa đơn: {h.SoHoaDon}";
        lbl_KhachHangIn.Text = $"Khách hàng: {h.TenKH}";
        lbl_NgayLapIn.Text = $"Ngày lập: {h.NgayLap:dd/MM/yyyy HH:mm}";
        lbl_LoaiDonIn.Text = $"Loại đơn: {(h.LoaiDon == "BanSi" ? "Bán sỉ (Giao hàng)" : "Bán lẻ tại quầy")}";
        lbl_NhanVienIn.Text = $"Nhân viên: {h.TenNV}";
        lbl_GhiChuIn.Text = string.IsNullOrWhiteSpace(h.GhiChu) ? string.Empty : $"Ghi chú: {h.GhiChu}";
        lbl_GhiChuIn.Visibility = string.IsNullOrWhiteSpace(h.GhiChu) ? Visibility.Collapsed : Visibility.Visible;

        string tenHttt = h.TrangThai == 3 && h.TongTien == 0m && string.IsNullOrWhiteSpace(h.HinhThucTT)
            ? "Miễn thanh toán (Giảm 100%)"
            : h.HinhThucTT switch
            {
                "TienMat" => "Tiền mặt",
                "VietQR" => "Chuyển khoản (VietQR)",
                "ChuyenKhoan" => "Chuyển khoản",
                "GhiNo" => "Ghi nợ",
                _ => string.IsNullOrWhiteSpace(h.HinhThucTT) ? "Chưa chốt" : h.HinhThucTT
            };

        decimal tongGiam = 0m;
        foreach (ChiTietHoaDonDto c in detail.ChiTiet)
        {
            (_, decimal giam, _) = TinhGiaPOSBLL.TinhTienDong(c.SoLuongThucNhan, c.DonGiaBan, c.PhanTramGiamGia);
            tongGiam += giam;
        }

        lbl_ThanhToanIn.Text = $"Hình thức thanh toán: {tenHttt}";
        lbl_DaTraConNoIn.Text = $"Đã thanh toán: {h.DaThanhToan:N0} VNĐ  •  Còn nợ: {h.ConNo:N0} VNĐ";
        if (tongGiam > 0m)
        {
            List<decimal> mucGiam = detail.ChiTiet.Select(c => c.PhanTramGiamGia).Distinct().ToList();
            bool dongMucGiam = mucGiam.Count == 1 && mucGiam[0] > 0m;
            lbl_GiamGiaIn.Text = dongMucGiam
                ? $"Giảm giá ({mucGiam[0]:0.##}%): -{tongGiam:N0} VNĐ"
                : $"Giảm giá: -{tongGiam:N0} VNĐ";
            lbl_GiamGiaIn.Visibility = Visibility.Visible;
        }
        else
        {
            lbl_GiamGiaIn.Visibility = Visibility.Collapsed;
        }
        lbl_TongTienIn.Text = $"Tổng tiền: {h.TongTien:N0} VNĐ";

        (string text, Color bg, Color fg) = h.TrangThai switch
        {
            1 => ("ĐANG GIAO", Color.FromRgb(255, 247, 237), Color.FromRgb(194, 65, 12)),
            2 => ("CHỜ DUYỆT HOÀN", Color.FromRgb(254, 243, 199), Color.FromRgb(180, 83, 9)),
            4 => ("ĐÃ HỦY", Color.FromRgb(254, 226, 226), Color.FromRgb(185, 28, 28)),
            _ => ("HOÀN TẤT", Color.FromRgb(220, 252, 231), Color.FromRgb(21, 128, 61))
        };
        lbl_TrangThaiIn.Text = text;
        bd_TrangThaiIn.Background = new SolidColorBrush(bg);
        lbl_TrangThaiIn.Foreground = new SolidColorBrush(fg);

        dg_ChiTietIn.ItemsSource = detail.ChiTiet.Select((c, i) => new
        {
            STT = i + 1,
            c.MaSKU,
            c.TenMH,
            SlXuatHienThi = $"{c.SoLuongXuat:0.###} kg",
            SlThucNhanHienThi = $"{c.SoLuongThucNhan:0.###} kg",
            DonGiaHienThi = $"{c.DonGiaBan:N0} VNĐ",
            GiamGiaHienThi = c.PhanTramGiamGia > 0m ? $"-{c.PhanTramGiamGia:0.##}%" : "—",
            ThanhTienHienThi = $"{c.ThanhTienThucTe:N0} VNĐ"
        }).ToList();

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
        };
    }

    private void btn_InHoaDon_Click(object sender, RoutedEventArgs e)
    {
        PrintDialog printDialog = new();
        if (printDialog.ShowDialog() == true)
        {
            printDialog.PrintVisual(pnl_NoiDungIn, $"HoaDon_{_soHoaDon}");
            MessageBox.Show($"Đã gửi lệnh in hóa đơn {_soHoaDon} thành công!", "In hóa đơn", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void btn_Dong_Click(object sender, RoutedEventArgs e) => Close();
}
