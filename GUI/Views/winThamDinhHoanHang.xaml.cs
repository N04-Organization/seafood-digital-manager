using System.Windows;
using System.Windows.Input;
using GUI.DTO;

namespace GUI.Views;

public partial class winThamDinhHoanHang : Window
{
    public byte MaHuongXuLy { get; private set; } = 1;
    public int? MaMHDichDaChon { get; private set; }
    public string HuongXuLyDaChon { get; private set; } = string.Empty;
    public string GhiChuThamDinh => txt_GhiChuThamDinh.Text.Trim();
    public bool LaTuChoiNghiemThu { get; private set; }

    public winThamDinhHoanHang(ChoDuyetHoanHangDTO donHoan, IEnumerable<MatHangDTO>? dsMaThanhLy = null)
    {
        InitializeComponent();

        lbl_ThongTinHoaDon.Text = $"{donHoan.MaHoaDon} • {donHoan.TenKhachHang} ({donHoan.SoLuongHoanHienThi})";
        lbl_ChiTietSanPham.Text = $"Chi tiết: {donHoan.ChiTietSanPham} — Tổng thực nhận: {donHoan.GiaTriDuKien:N0} VNĐ";
        lbl_LyDoHoan.Text = donHoan.LyDoHoan;

        List<MatHangDTO> dsDich = (dsMaThanhLy ?? Array.Empty<MatHangDTO>())
            .OrderByDescending(m => m.LaHangThanhLy)
            .ThenBy(m => m.MaSKU)
            .ToList();
        cbo_MaMHDich.ItemsSource = dsDich;
        if (dsDich.Count > 0) cbo_MaMHDich.SelectedIndex = 0;

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = false;
                e.Handled = true;
            }
        };
    }

    private void HuongXuLy_Checked(object sender, RoutedEventArgs e)
    {
        if (pnl_MaDichThanhLy is null || rad_HaCapThanhLy is null) return;
        pnl_MaDichThanhLy.Visibility = rad_HaCapThanhLy.IsChecked == true
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void btn_XacNhanThamDinh_Click(object sender, RoutedEventArgs e)
    {
        LaTuChoiNghiemThu = false;
        MaMHDichDaChon = null;

        if (rad_TaiNhapBe.IsChecked == true)
        {
            MaHuongXuLy = 1;
            HuongXuLyDaChon = "Tái nhập kho bể & giảm trừ công nợ";
        }
        else if (rad_HaCapThanhLy.IsChecked == true)
        {
            if (cbo_MaMHDich.SelectedItem is not MatHangDTO mhDich)
            {
                MessageBox.Show("Vui lòng chọn mã hàng thanh lý đích!", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            MaHuongXuLy = 2;
            MaMHDichDaChon = mhDich.MaMH;
            HuongXuLyDaChon = $"Hạ cấp chuyển sang mã thanh lý: {mhDich.TenMH}";
        }
        else
        {
            MaHuongXuLy = 3;
            HuongXuLyDaChon = "Xuất hủy hao hụt";
        }

        DialogResult = true;
    }

    private void btn_TuChoiNghiemThu_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(txt_GhiChuThamDinh.Text))
        {
            MessageBox.Show("Vui lòng nhập lý do từ chối nghiệm thu vào ô ghi chú.", "Thiếu lý do", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_GhiChuThamDinh.Focus();
            return;
        }

        LaTuChoiNghiemThu = true;
        DialogResult = true;
    }

    private void btn_HuyBo_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
