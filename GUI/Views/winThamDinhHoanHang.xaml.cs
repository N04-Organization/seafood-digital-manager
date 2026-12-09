using System.Windows;
using GUI.DTO;

namespace GUI.Views;

public partial class winThamDinhHoanHang : Window
{
    public int MaHuongXuLy { get; private set; } = 1;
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
            MaHuongXuLy = 1;
            HuongXuLyDaChon = "Tái nhập kho bể & giảm trừ công nợ";
        }
        else if (rad_HaCapThanhLy.IsChecked == true)
        {
            MaHuongXuLy = 2;
            HuongXuLyDaChon = "Hạ cấp ướp đá thanh lý";
        }
        else
        {
            MaHuongXuLy = 3;
            HuongXuLyDaChon = "Xuất hủy hao hụt";
        }

        DialogResult = true;
    }

    private void btn_HuyBo_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}

