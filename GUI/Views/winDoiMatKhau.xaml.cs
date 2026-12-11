using System.Windows;
using GUI.Services;

namespace GUI.Views;

public partial class winDoiMatKhau : Window
{
    public winDoiMatKhau()
    {
        InitializeComponent();
        Loaded += (_, _) => pwd_HienTai.Focus();
    }

    private async void btn_Luu_Click(object sender, RoutedEventArgs e)
    {
        string cu = pwd_HienTai.Password;
        string moi = pwd_Moi.Password;
        string xacNhan = pwd_XacNhan.Password;

        if (string.IsNullOrWhiteSpace(moi) || moi.Length < 6)
        {
            MessageBox.Show("Mật khẩu mới phải có ít nhất 6 ký tự.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (moi != xacNhan)
        {
            MessageBox.Show("Xác nhận mật khẩu mới không khớp.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        btn_Luu.IsEnabled = false;
        try
        {
            await ApiClient.Instance.ChangePasswordAsync(cu, moi);
            SessionContext.BatBuocDoiMatKhau = false;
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
