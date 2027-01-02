using System.Windows;
using GUI.BLL;
using GUI.Services;
using GUI.Views.Popups;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class winDangNhap : Window
{
    public winDangNhap()
    {
        InitializeComponent();
        CapNhatNhanMayChu();
        Loaded += (_, _) => txt_TenDangNhap.Focus();
    }

    private void CapNhatNhanMayChu()
    {
        lbl_ApiUrl.Text = $"Máy chủ: {ApiClient.Instance.BaseUrl}";
        lbl_ApiUrl.ToolTip = ApiClient.Instance.BaseUrl;
    }


    private void btn_CauHinhLan_Click(object sender, RoutedEventArgs e)
    {
        winCauHinhMayChuLan dlg = new() { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            CapNhatNhanMayChu();
            lbl_Loi.Visibility = Visibility.Collapsed;
        }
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
