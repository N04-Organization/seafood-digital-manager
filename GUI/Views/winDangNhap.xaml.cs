using System.Windows;
using GUI.BLL;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class winDangNhap : Window
{
    public winDangNhap()
    {
        InitializeComponent();
        //lbl_ApiUrl.Text = $"Máy chủ API: {ApiClient.Instance.BaseUrl}";
        Loaded += (_, _) => txt_TenDangNhap.Focus();
    }

    private async void btn_DangNhap_Click(object sender, RoutedEventArgs e)
    {
        string tenDangNhap = txt_TenDangNhap.Text.Trim();
        string matKhau = pwd_MatKhau.Password;

        if (string.IsNullOrEmpty(tenDangNhap) || string.IsNullOrEmpty(matKhau))
        {
            HienLoi("Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.");
            return;
        }

        lbl_Loi.Visibility = Visibility.Collapsed;
        btn_DangNhap.IsEnabled = false;
        btn_DangNhap.Content = "Đang kết nối...";

        try
        {
            LoginResponse res = await ApiClient.Instance.LoginAsync(tenDangNhap, matKhau);
            SessionContext.SetSession(res);
            await KhoDuLieuChung.NapTuApiAsync();
            DialogResult = true;
        }
        catch (Exception ex)
        {
            SessionContext.Clear();
            HienLoi(ex.Message);
        }
        finally
        {
            btn_DangNhap.IsEnabled = true;
            btn_DangNhap.Content = "Đăng nhập";
        }
    }

    private void HienLoi(string message)
    {
        lbl_Loi.Text = message;
        lbl_Loi.Visibility = Visibility.Visible;
    }
}
