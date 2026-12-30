using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GUI.Services;

namespace GUI.Views;

public partial class winDoiMatKhau : Window
{
    public winDoiMatKhau()
    {
        InitializeComponent();
        Loaded += (_, _) => pwd_HienTai.Focus();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = false;
                e.Handled = true;
            }
        };
    }

    private static string LayGiaTriMatKhau(PasswordBox pwd, TextBox txt)
        => txt.Visibility == Visibility.Visible ? txt.Text : pwd.Password;

    private static void ChuyenCheDoHienMatKhau(PasswordBox pwd, TextBox txt, Button eyeBtn)
    {
        if (txt.Visibility == Visibility.Collapsed)
        {
            txt.Text = pwd.Password;
            pwd.Visibility = Visibility.Collapsed;
            txt.Visibility = Visibility.Visible;
            eyeBtn.Opacity = 1.0;
            txt.Focus();
            txt.CaretIndex = txt.Text.Length;
        }
        else
        {
            pwd.Password = txt.Text;
            txt.Visibility = Visibility.Collapsed;
            pwd.Visibility = Visibility.Visible;
            eyeBtn.Opacity = 0.65;
            pwd.Focus();
        }
    }

    private void btn_EyeHienTai_Click(object sender, RoutedEventArgs e)
        => ChuyenCheDoHienMatKhau(pwd_HienTai, txt_HienTai, btn_EyeHienTai);

    private void btn_EyeMoi_Click(object sender, RoutedEventArgs e)
        => ChuyenCheDoHienMatKhau(pwd_Moi, txt_Moi, btn_EyeMoi);

    private void btn_EyeXacNhan_Click(object sender, RoutedEventArgs e)
        => ChuyenCheDoHienMatKhau(pwd_XacNhan, txt_XacNhan, btn_EyeXacNhan);

    private async void btn_Luu_Click(object sender, RoutedEventArgs e)
    {
        string cu = LayGiaTriMatKhau(pwd_HienTai, txt_HienTai);
        string moi = LayGiaTriMatKhau(pwd_Moi, txt_Moi);
        string xacNhan = LayGiaTriMatKhau(pwd_XacNhan, txt_XacNhan);

        if (string.IsNullOrEmpty(cu))
        {
            MessageBox.Show("Vui lòng nhập mật khẩu hiện tại.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            (txt_HienTai.Visibility == Visibility.Visible ? (Control)txt_HienTai : pwd_HienTai).Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(moi) || moi.Length < 6)
        {
            MessageBox.Show("Mật khẩu mới phải có ít nhất 6 ký tự.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            (txt_Moi.Visibility == Visibility.Visible ? (Control)txt_Moi : pwd_Moi).Focus();
            return;
        }

        if (cu == moi)
        {
            MessageBox.Show("Mật khẩu mới không được trùng với mật khẩu hiện tại.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            (txt_Moi.Visibility == Visibility.Visible ? (Control)txt_Moi : pwd_Moi).Focus();
            return;
        }

        if (moi != xacNhan)
        {
            MessageBox.Show("Xác nhận mật khẩu mới không khớp.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            (txt_XacNhan.Visibility == Visibility.Visible ? (Control)txt_XacNhan : pwd_XacNhan).Focus();
            return;
        }

        btn_Luu.IsEnabled = false;
        try
        {
            await ApiClient.Instance.ChangePasswordAsync(cu, moi);
            MessageBox.Show("Đổi mật khẩu thành công!", "Thành công", MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể đổi mật khẩu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_Luu.IsEnabled = true;
        }
    }

    private void btn_Huy_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
