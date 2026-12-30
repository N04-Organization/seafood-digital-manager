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
        Loaded += async (_, _) =>
        {
            txt_TenDangNhap.Focus();
            await KiemTraCheDoMayChuAsync();
        };
    }

    private void CapNhatNhanMayChu()
    {
        lbl_ApiUrl.Text = $"Máy chủ: {ApiClient.Instance.BaseUrl}";
        lbl_ApiUrl.ToolTip = ApiClient.Instance.BaseUrl;
    }

    private async Task KiemTraCheDoMayChuAsync()
    {
        try
        {
            var (ok, data, _, _) = await ApiClient.Instance.CheckHealthDetailedAsync();
            bool isRam = ok && string.Equals(data?.Mode, "IN_MEMORY_RAM", StringComparison.OrdinalIgnoreCase);
            SessionContext.IsInMemoryMode = isRam;
            bd_CanhBaoRam.Visibility = isRam ? Visibility.Visible : Visibility.Collapsed;
        }
        catch
        {
            bd_CanhBaoRam.Visibility = Visibility.Collapsed;
        }
    }

    private async void btn_CauHinhLan_Click(object sender, RoutedEventArgs e)
    {
        winCauHinhMayChuLan dlg = new() { Owner = this };
        if (dlg.ShowDialog() == true)
        {
            CapNhatNhanMayChu();
            lbl_Loi.Visibility = Visibility.Collapsed;
            await KiemTraCheDoMayChuAsync();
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
            await KiemTraCheDoMayChuAsync();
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
