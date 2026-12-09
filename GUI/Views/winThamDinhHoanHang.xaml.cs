using System.Windows;
using GUI.DTO;

namespace GUI.Views;

public partial class winThamDinhHoanHang : Window
{
    public string HuongXuLyDaChon { get; private set; } = string.Empty;

    public winThamDinhHoanHang(ChoDuyetHoanHangDTO donHoan)
    {
        InitializeComponent();

        lbl_ThongTinHoaDon.Text = $"{donHoan.MaHoaDon} • {donHoan.TenKhachHang} ({donHoan.SoLuongHoanHienThi})";
        lbl_ChiTietSanPham.Text = $"Mặt hàng hoàn: {donHoan.ChiTietSanPham} — Giá trị dự kiến: {donHoan.GiaTriDuKien:N0} đ";
        lbl_LyDoHoan.Text = $"Lý do: {donHoan.LyDoHoan}";
    }

    private void btn_XacNhanThamDinh_Click(object sender, RoutedEventArgs e)
    {
        if (rad_TaiNhapBe.IsChecked == true)
        {
            HuongXuLyDaChon = "Tái nhập kho bể & giảm trừ công nợ";
        }
        else if (rad_HaCapThanhLy.IsChecked == true)
        {
            HuongXuLyDaChon = "Hạ cấp ướp đá thanh lý";
        }
        else
        {
            HuongXuLyDaChon = "Xuất hủy hao hụt";
        }

        DialogResult = true;
    }

    private void btn_HuyBo_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}

