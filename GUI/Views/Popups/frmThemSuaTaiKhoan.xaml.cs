using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views.Popups;

public partial class frmThemSuaTaiKhoan : Window
{
    private static readonly Brush CheDoThemBgBrush = TaoBrushDongBang(219, 234, 254);
    private static readonly Brush CheDoThemFgBrush = TaoBrushDongBang(0, 112, 244);
    private static readonly Brush CheDoSuaBgBrush = TaoBrushDongBang(220, 252, 231);
    private static readonly Brush CheDoSuaFgBrush = TaoBrushDongBang(21, 128, 61);

    private static Brush TaoBrushDongBang(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private readonly int? _maNDDangSua;
    private bool _dangLuu;

    public int? MaNDKetQua { get; private set; }

    public frmThemSuaTaiKhoan(NguoiDungDto? nguoiDungSua = null, bool focusMatKhau = false)
    {
        InitializeComponent();

        if (nguoiDungSua is null)
        {
            Title = "Tạo tài khoản mới";
            lbl_TieuDe.Text = "Tạo tài khoản mới";
            lbl_BadgeCheDo.Text = "Tạo mới";
            bd_BadgeCheDo.Background = CheDoThemBgBrush;
            lbl_BadgeCheDo.Foreground = CheDoThemFgBrush;
            ChonComboBoxTag(UserRoles.NhanVien);

            Loaded += (_, _) => txt_TenDangNhap.Focus();
        }
        else
        {
            _maNDDangSua = nguoiDungSua.MaND;
            Title = focusMatKhau
                ? $"Đặt lại mật khẩu — {nguoiDungSua.TenDangNhap}"
                : $"Chỉnh sửa tài khoản #{nguoiDungSua.MaND}";
            lbl_TieuDe.Text = focusMatKhau
                ? $"Đặt lại mật khẩu ({nguoiDungSua.TenDangNhap})"
                : $"Chỉnh sửa tài khoản #{nguoiDungSua.MaND}";
            lbl_BadgeCheDo.Text = focusMatKhau ? "Đặt lại MK" : "Chỉnh sửa";
            bd_BadgeCheDo.Background = CheDoSuaBgBrush;
            lbl_BadgeCheDo.Foreground = CheDoSuaFgBrush;

            txt_TenDangNhap.Text = nguoiDungSua.TenDangNhap;
            txt_TenDangNhap.IsReadOnly = true;
            txt_HoTenUser.Text = nguoiDungSua.HoTen;
            txt_SdtUser.Text = nguoiDungSua.SoDienThoai ?? string.Empty;
            lbl_NhanMatKhau.Text = focusMatKhau
                ? "Mật khẩu mới * (tối thiểu 6 ký tự)"
                : "Đặt lại mật khẩu mới (để trống nếu giữ nguyên)";
            chk_TrangThaiUser.IsChecked = nguoiDungSua.TrangThai;
            ChonComboBoxTag(nguoiDungSua.VaiTro);

            bool laChinhMinh = SessionContext.CurrentUser?.MaND == nguoiDungSua.MaND;
            cbo_VaiTroUser.IsEnabled = !laChinhMinh;
            chk_TrangThaiUser.IsEnabled = !laChinhMinh;

            if (laChinhMinh)
            {
                lbl_ThongTinBaoMatUser.Text = "Đây là tài khoản Quản trị đang đăng nhập — hệ thống khóa tự hạ quyền hoặc tự vô hiệu hóa để tránh mất quyền truy cập.";
            }
            else
            {
                lbl_ThongTinBaoMatUser.Text = nguoiDungSua.KhoaDenLuc.HasValue && nguoiDungSua.KhoaDenLuc.Value > DateTime.Now
                    ? $"Đang tạm khóa đến {nguoiDungSua.KhoaDenLuc.Value:HH:mm dd/MM} (sai {nguoiDungSua.SoLanDangNhapSai} lần). Lưu với 'Đang hoạt động' để mở khóa ngay."
                    : $"Số lần đăng nhập sai gần đây: {nguoiDungSua.SoLanDangNhapSai}. {(nguoiDungSua.BatBuocDoiMatKhau ? "Đang yêu cầu đổi mật khẩu." : "Trạng thái bình thường.")}";
            }

            Loaded += (_, _) =>
            {
                if (focusMatKhau)
                {
                    FocusOAnMatKhau();
                }
                else
                {
                    txt_HoTenUser.Focus();
                    txt_HoTenUser.CaretIndex = txt_HoTenUser.Text.Length;
                }
            };
        }

        PreviewKeyDown += FrmThemSuaTaiKhoan_PreviewKeyDown;
    }

    private void ChonComboBoxTag(string tag)
    {
        foreach (object item in cbo_VaiTroUser.Items)
        {
            if (item is ComboBoxItem cbi && string.Equals(cbi.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                cbo_VaiTroUser.SelectedItem = cbi;
                return;
            }
        }
    }

    private void FrmThemSuaTaiKhoan_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && cbo_VaiTroUser.IsDropDownOpen)
        {
            cbo_VaiTroUser.IsDropDownOpen = false;
            e.Handled = true;
        }
    }

    private string LayMatKhauDangNhap()
        => pwd_MatKhauUser.Visibility == Visibility.Visible
            ? pwd_MatKhauUser.Password
            : txt_MatKhauUserHien.Text;

    private void FocusOAnMatKhau()
    {
        if (pwd_MatKhauUser.Visibility == Visibility.Visible)
        {
            pwd_MatKhauUser.Focus();
        }
        else
        {
            txt_MatKhauUserHien.Focus();
            txt_MatKhauUserHien.CaretIndex = txt_MatKhauUserHien.Text.Length;
        }
    }

    private void btn_HienAnMatKhau_Click(object sender, RoutedEventArgs e)
    {
        if (pwd_MatKhauUser.Visibility == Visibility.Visible)
        {
            txt_MatKhauUserHien.Text = pwd_MatKhauUser.Password;
            pwd_MatKhauUser.Visibility = Visibility.Collapsed;
            txt_MatKhauUserHien.Visibility = Visibility.Visible;
            btn_HienAnMatKhau.Content = "🙈";
            txt_MatKhauUserHien.Focus();
            txt_MatKhauUserHien.CaretIndex = txt_MatKhauUserHien.Text.Length;
        }
        else
        {
            pwd_MatKhauUser.Password = txt_MatKhauUserHien.Text;
            txt_MatKhauUserHien.Visibility = Visibility.Collapsed;
            pwd_MatKhauUser.Visibility = Visibility.Visible;
            btn_HienAnMatKhau.Content = "👁";
            pwd_MatKhauUser.Focus();
        }
    }

    private static bool LaKyTuUsernameHopLe(char ch)
        => (ch >= 'a' && ch <= 'z')
        || (ch >= 'A' && ch <= 'Z')
        || (ch >= '0' && ch <= '9')
        || ch is '.' or '_' or '-';

    private void TenDangNhap_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!e.Text.All(LaKyTuUsernameHopLe))
            e.Handled = true;
    }

    private void ChiSo_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!e.Text.All(char.IsDigit))
            e.Handled = true;
    }

    private async void btn_LuuUser_Click(object sender, RoutedEventArgs e)
    {
        if (_dangLuu) return;

        string username = (txt_TenDangNhap.Text ?? string.Empty).Trim();
        string hoTen = (txt_HoTenUser.Text ?? string.Empty).Trim();
        string sdt = (txt_SdtUser.Text ?? string.Empty).Trim();
        string matKhau = LayMatKhauDangNhap();
        string vaiTro = (cbo_VaiTroUser.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? UserRoles.NhanVien;
        bool trangThai = chk_TrangThaiUser.IsChecked == true;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(hoTen))
        {
            MessageBox.Show("Vui lòng nhập đầy đủ Tên đăng nhập và Họ tên.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            (string.IsNullOrWhiteSpace(username) ? txt_TenDangNhap : txt_HoTenUser).Focus();
            return;
        }

        if (_maNDDangSua is null && (username.Length < 3 || !username.All(LaKyTuUsernameHopLe)))
        {
            MessageBox.Show(
                "Tên đăng nhập phải từ 3–40 ký tự, chỉ gồm chữ không dấu, số, dấu chấm (.), gạch dưới (_) hoặc gạch ngang (-).",
                "Tên đăng nhập không hợp lệ",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            txt_TenDangNhap.Focus();
            return;
        }

        if (!string.IsNullOrEmpty(sdt) && (sdt.Length < 9 || sdt.Length > 15 || !sdt.All(char.IsDigit)))
        {
            MessageBox.Show("Số điện thoại phải gồm từ 9 đến 15 chữ số.", "Số điện thoại không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_SdtUser.Focus();
            return;
        }

        if (_maNDDangSua == SessionContext.CurrentUser?.MaND && (!trangThai || vaiTro != UserRoles.ChuSoHuu))
        {
            MessageBox.Show("Không thể tự khóa hoặc tự hạ quyền tài khoản Quản trị đang đăng nhập!",
                "Bảo vệ tài khoản Admin", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (_maNDDangSua is null && string.IsNullOrWhiteSpace(matKhau))
        {
            MessageBox.Show("Vui lòng nhập mật khẩu (tối thiểu 6 ký tự) khi tạo tài khoản mới.", "Thiếu mật khẩu", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusOAnMatKhau();
            return;
        }

        if (!string.IsNullOrWhiteSpace(matKhau) && matKhau.Length < 6)
        {
            MessageBox.Show("Mật khẩu phải có ít nhất 6 ký tự.", "Mật khẩu yếu", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusOAnMatKhau();
            return;
        }

        _dangLuu = true;
        btn_LuuUser.IsEnabled = false;
        try
        {
            CreatedIdResponse res = await ApiClient.Instance.SaveUserAsync(new SaveNguoiDungRequest(
                _maNDDangSua,
                username,
                string.IsNullOrWhiteSpace(matKhau) ? null : matKhau,
                hoTen,
                string.IsNullOrWhiteSpace(sdt) ? null : sdt,
                vaiTro,
                trangThai));

            MaNDKetQua = res.Id;
            MessageBox.Show($"Đã lưu tài khoản \"{username}\" ({hoTen}) thành công!", "Lưu tài khoản", MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lưu tài khoản", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangLuu = false;
            btn_LuuUser.IsEnabled = true;
        }
    }

    private void btn_HuyBo_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
