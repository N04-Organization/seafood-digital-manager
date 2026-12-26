using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GUI.BLL;
using Seafood.Shared.Contracts;

namespace GUI.Views.Popups;

public partial class frmXemTruocPhieuThuMua : Window
{
    private readonly string _soPhieu;
    private readonly bool _daHuy;

    public frmXemTruocPhieuThuMua(PhieuThuMuaDetailDto detail)
    {
        InitializeComponent();

        PhieuThuMuaSummaryDto h = detail.Header;
        _soPhieu = h.SoPhieu;
        _daHuy = h.TrangThai == 2;

        CauHinhHeThongDTO cfg = CauHinhHeThongBLL.HienTai;
        lbl_TenCuaHangIn.Text = cfg.TenCuaHang.ToUpperInvariant();
        lbl_ThongTinCuaHangIn.Text = $"ĐC: {cfg.DiaChi} • SĐT: {CauHinhHeThongBLL.DinhDangSoDienThoai(cfg.SoDienThoai)} • MST: {cfg.MaSoThue}";

        List<ChiTietThuMuaItem> items = detail.ChiTiet.Select((c, i) => new ChiTietThuMuaItem
        {
            STT = i + 1,
            MaMHId = c.MaMH,
            MaMH = c.MaSKU,
            TenMH = c.TenMH,
            SoLuongDecimal = c.SoLuong,
            DonGiaDecimal = c.DonGiaNhap,
            ThanhTienDecimal = c.ThanhTien,
            Soluong = (double)c.SoLuong,
            Giabanngay = c.DonGiaNhap.ToString("N0"),
            Thanhtien = c.ThanhTien.ToString("N0")
        }).ToList();

        decimal tongKg = detail.ChiTiet.Sum(c => c.SoLuong);

        lbl_MaPhieuIn.Text = $"Số phiếu: {h.SoPhieu}";
        lbl_ThuongLaiIn.Text = $"Thương lái / NCC: {h.TenNCC}";
        lbl_NgayNhapIn.Text = $"Ngày nhập: {h.NgayNhap:dd/MM/yyyy HH:mm}";
        string tenHttt = h.HinhThucTT switch
        {
            "TienMat" => "Tiền mặt",
            "ChuyenKhoan" => "Chuyển khoản",
            "GhiNo" => "Ghi nợ NCC",
            _ => string.IsNullOrWhiteSpace(h.HinhThucTT) ? "Chưa rõ" : h.HinhThucTT
        };
        lbl_ThanhToanIn.Text = $"Thanh toán: {tenHttt}";
        lbl_NguoiLapIn.Text = $"Người lập: {(string.IsNullOrWhiteSpace(h.TenNV) ? "Nhân viên" : h.TenNV)}";
        lbl_GhiChuIn.Text = string.IsNullOrWhiteSpace(h.GhiChu) ? string.Empty : $"Ghi chú: {h.GhiChu}";
        lbl_GhiChuIn.Visibility = string.IsNullOrWhiteSpace(h.GhiChu) ? Visibility.Collapsed : Visibility.Visible;

        lbl_TongKgIn.Text = $"Tổng trọng lượng: {tongKg:0.###} kg ({items.Count} mặt hàng)";
        lbl_DaTraConNoIn.Text = $"Đã thanh toán: {h.DaThanhToan:N0} VNĐ • Còn nợ NCC: {h.ConNo:N0} VNĐ";
        lbl_TongTienIn.Text = $"Tổng tiền: {h.TongTien:N0} VNĐ";

        if (_daHuy)
        {
            lbl_TrangThaiIn.Text = "ĐÃ HỦY";
            lbl_TrangThaiIn.Foreground = new SolidColorBrush(Color.FromRgb(185, 28, 28));
            bd_TrangThaiIn.Background = new SolidColorBrush(Color.FromRgb(254, 226, 226));
        }

        dg_ChiTietIn.ItemsSource = items;

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
        };
    }

    private void btn_InPhieu_Click(object sender, RoutedEventArgs e)
    {
        if (_daHuy)
        {
            MessageBoxResult xn = MessageBox.Show(
                $"Phiếu {_soPhieu} đã ở trạng thái ĐÃ HỦY.\nBạn vẫn muốn in bản lưu có dấu ĐÃ HỦY?",
                "Xác nhận in phiếu đã hủy",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (xn != MessageBoxResult.Yes) return;
        }

        try
        {
            PrintDialog printDialog = new();
            if (printDialog.ShowDialog() == true)
            {
                printDialog.PrintVisual(pnl_NoiDungIn, $"PhieuThuMua_{_soPhieu}");
                MessageBox.Show($"Đã gửi lệnh in phiếu {_soPhieu} thành công!", "In phiếu thu mua", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể in phiếu {_soPhieu}: {ex.Message}", "Lỗi in ấn", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void btn_Dong_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
