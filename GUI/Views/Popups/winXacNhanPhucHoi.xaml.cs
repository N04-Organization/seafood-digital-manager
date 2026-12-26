using System.IO;
using System.Windows;

namespace GUI.Views.Popups;

public partial class winXacNhanPhucHoi : Window
{
    public string MatKhauXacNhan { get; private set; } = string.Empty;
    public bool SaoLuuTruocKhiPhucHoi => chk_SaoLuuAnToan.IsChecked == true;

    public winXacNhanPhucHoi(string fullPath, string? metaInfo = null)
    {
        InitializeComponent();
        lbl_TenTep.Text = Path.GetFileName(fullPath.Replace('\\', '/'));
        lbl_ThongTinTep.Text = string.IsNullOrWhiteSpace(metaInfo)
            ? $"Đường dẫn: {fullPath}"
            : $"{metaInfo}\nĐường dẫn: {fullPath}";

        Loaded += (_, _) => pwd_MatKhauChu.Focus();
    }

    private string LayMatKhau()
        => pwd_MatKhauChu.Visibility == Visibility.Visible
            ? pwd_MatKhauChu.Password
            : txt_MatKhauChuHien.Text;

    private void Input_Changed(object sender, RoutedEventArgs e)
    {
        bool duMatKhau = !string.IsNullOrWhiteSpace(LayMatKhau());
        bool dungCumTu = string.Equals((txt_CumTuXacNhan.Text ?? string.Empty).Trim(), "PHUC HOI", StringComparison.OrdinalIgnoreCase);
        btn_XacNhan.IsEnabled = duMatKhau && dungCumTu;
    }

    private void btn_HienAnMk_Click(object sender, RoutedEventArgs e)
    {
        if (pwd_MatKhauChu.Visibility == Visibility.Visible)
        {
            txt_MatKhauChuHien.Text = pwd_MatKhauChu.Password;
            pwd_MatKhauChu.Visibility = Visibility.Collapsed;
            txt_MatKhauChuHien.Visibility = Visibility.Visible;
            btn_HienAnMk.Content = "🙈";
            txt_MatKhauChuHien.Focus();
            txt_MatKhauChuHien.CaretIndex = txt_MatKhauChuHien.Text.Length;
        }
        else
        {
            pwd_MatKhauChu.Password = txt_MatKhauChuHien.Text;
            txt_MatKhauChuHien.Visibility = Visibility.Collapsed;
            pwd_MatKhauChu.Visibility = Visibility.Visible;
            btn_HienAnMk.Content = "👁";
            pwd_MatKhauChu.Focus();
        }
    }

    private void btn_XacNhan_Click(object sender, RoutedEventArgs e)
    {
        MatKhauXacNhan = LayMatKhau();
        DialogResult = true;
    }

    private void btn_Huy_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
