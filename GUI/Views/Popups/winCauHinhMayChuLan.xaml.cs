using System.Windows;
using System.Windows.Media;
using GUI.Services;

namespace GUI.Views.Popups;

public partial class winCauHinhMayChuLan : Window
{
    private static readonly SolidColorBrush OkBg = Freeze(240, 253, 244);
    private static readonly SolidColorBrush OkBorder = Freeze(187, 247, 208);
    private static readonly SolidColorBrush OkFg = Freeze(21, 128, 61);
    private static readonly SolidColorBrush ErrBg = Freeze(254, 242, 242);
    private static readonly SolidColorBrush ErrBorder = Freeze(254, 202, 202);
    private static readonly SolidColorBrush ErrFg = Freeze(185, 28, 28);

    private bool _dangKiemTra;

    public string? SavedBaseUrl { get; private set; }

    public winCauHinhMayChuLan()
    {
        InitializeComponent();
        txt_ApiUrl.Text = ApiClient.Instance.BaseUrl;
        Loaded += (_, _) =>
        {
            txt_ApiUrl.Focus();
            txt_ApiUrl.CaretIndex = txt_ApiUrl.Text.Length;
        };
    }

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private async void btn_KiemTra_Click(object sender, RoutedEventArgs e)
    {
        if (_dangKiemTra) return;
        string url = (txt_ApiUrl.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(url))
        {
            HienTrangThai(false, "Vui lòng nhập địa chỉ máy chủ API.");
            return;
        }

        _dangKiemTra = true;
        btn_KiemTra.IsEnabled = false;
        btn_KiemTra.Content = "Đang kiểm tra...";
        try
        {
            var (ok, data, latencyMs, err) = await ApiClient.Instance.CheckHealthDetailedAsync(url);
            if (ok)
            {
                string modeText = data?.Mode == "IN_MEMORY_RAM" ? "Chế độ kiểm thử RAM" : "SQL Server";
                string serverTime = data is null ? string.Empty : $" • Giờ máy chủ: {data.ServerTime:HH:mm:ss dd/MM/yyyy}";
                HienTrangThai(true, $"Kết nối thành công ({latencyMs} ms) — {modeText}{serverTime}");
            }
            else
            {
                HienTrangThai(false, $"Không thể kết nối tới {url}.\nChi tiết: {err}");
            }
        }
        finally
        {
            btn_KiemTra.IsEnabled = true;
            btn_KiemTra.Content = "Kiểm tra kết nối";
            _dangKiemTra = false;
        }
    }

    private void btn_MacDinhLocal_Click(object sender, RoutedEventArgs e)
    {
        txt_ApiUrl.Text = "http://localhost:5200";
        txt_ApiUrl.Focus();
        txt_ApiUrl.CaretIndex = txt_ApiUrl.Text.Length;
    }

    private void btn_Luu_Click(object sender, RoutedEventArgs e)
    {
        string url = (txt_ApiUrl.Text ?? string.Empty).Trim();
        try
        {
            ApiClient.Instance.CapNhatBaseUrl(url, luuVaoCauHinh: true);
            SavedBaseUrl = ApiClient.Instance.BaseUrl;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            HienTrangThai(false, ex.Message);
            txt_ApiUrl.Focus();
        }
    }

    private void btn_Huy_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void HienTrangThai(bool ok, string message)
    {
        bd_KetQua.Background = ok ? OkBg : ErrBg;
        bd_KetQua.BorderBrush = ok ? OkBorder : ErrBorder;
        lbl_KetQua.Foreground = ok ? OkFg : ErrFg;
        lbl_KetQua.Text = message;
    }
}
