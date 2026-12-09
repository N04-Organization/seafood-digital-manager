using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GUI.BLL;
using GUI.Views;

namespace GUI;

public partial class MainWindow : Window
{
    private readonly Dictionary<Button, Func<UserControl>> _dsManHinh;
    private readonly Dictionary<Type, UserControl> _cacheManHinh = new();
    private Button? _btnDangChon;
    private Button? _btnTruocKhiPOS;
    private string _vaiTroHienTai = "ChuSoHuu";
    private readonly DispatcherTimer _dongHo = new();

    public event EventHandler? DoiMatKhauRequested;
    public event EventHandler? DangXuatRequested;

    public MainWindow()
    {
        InitializeComponent();

        // Điểm đăng ký tập trung các màn hình con: thành viên chỉ cần gắn UserControl tại đây.
        _dsManHinh = new Dictionary<Button, Func<UserControl>>
        {
            [btn_NavTongQuan] = () => new ucTongQuan(),
            [btn_NavHangHoa] = () => new ucHangHoaGia(),
            [btn_NavThuMua] = () => new ucThuMua(),
            [btn_NavDonHang] = () => new ucDonHang(),
            [btn_NavDoiTac] = () => new ucDoiTac(),
            [btn_NavCongNo] = () => new ucCongNoThuChi(),
            [btn_NavBaoCao] = () => new ucBaoCao(),
            [btn_NavHeThong] = () => new ucHeThong()
        };

        KhoDuLieuChung.DuLieuThayDoi += CapNhatCanhBaoTuKhoChung;
        Closed += (_, _) =>
        {
            KhoDuLieuChung.DuLieuThayDoi -= CapNhatCanhBaoTuKhoChung;
            _dongHo.Stop();
        };

        ApDungPhanQuyen(_vaiTroHienTai);
        CapNhatCanhBaoTuKhoChung();
        KhoiDongDongHo();
    }

    private void KhoiDongDongHo()
    {
        lbl_ThoiGianHeThong.Text = DateTime.Now.ToString("dd/MM/yyyy  •  HH:mm:ss");
        _dongHo.Interval = TimeSpan.FromSeconds(1);
        _dongHo.Tick += (_, _) => lbl_ThoiGianHeThong.Text = DateTime.Now.ToString("dd/MM/yyyy  •  HH:mm:ss");
        _dongHo.Start();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        Key phim = e.Key == Key.System ? e.SystemKey : e.Key;

        // Esc: Đang ở POS -> quay lại quản lý; đang ở phân hệ khác -> quay về Tổng quan
        if (phim == Key.Escape)
        {
            if (Keyboard.FocusedElement is DependencyObject focused)
            {
                DependencyObject? cur = focused;
                while (cur is not null)
                {
                    if (cur is ComboBox { IsDropDownOpen: true }
                        || (cur is ComboBoxItem cbi && ItemsControl.ItemsControlFromItemContainer(cbi) is ComboBox { IsDropDownOpen: true }))
                        return;
                    cur = VisualTreeHelper.GetParent(cur);
                }
            }

            if (cc_MainContent.Content is ucBanHangPOS)
            {
                ThoatCheDoPOS();
                e.Handled = true;
                return;
            }

            if (_btnDangChon != btn_NavTongQuan && btn_NavTongQuan.Visibility == Visibility.Visible)
            {
                ChuyenManHinh(LayManHinh(_dsManHinh[btn_NavTongQuan]), btn_NavTongQuan);
                e.Handled = true;
                return;
            }
        }

        // F10: Bật/tắt nhanh chế độ Bán hàng POS
        if (phim == Key.F10 && btn_MoBanHangPOS.Visibility == Visibility.Visible)
        {
            if (cc_MainContent.Content is ucBanHangPOS)
                ThoatCheDoPOS();
            else
                MoCheDoPOS();
            e.Handled = true;
            return;
        }

        // Ctrl + 1 -> Ctrl + 8: Chuyển nhanh giữa 8 phân hệ
        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            Button? nutDich = phim switch
            {
                Key.D1 or Key.NumPad1 => btn_NavTongQuan,
                Key.D2 or Key.NumPad2 => btn_NavHangHoa,
                Key.D3 or Key.NumPad3 => btn_NavThuMua,
                Key.D4 or Key.NumPad4 => btn_NavDonHang,
                Key.D5 or Key.NumPad5 => btn_NavDoiTac,
                Key.D6 or Key.NumPad6 => btn_NavCongNo,
                Key.D7 or Key.NumPad7 => btn_NavBaoCao,
                Key.D8 or Key.NumPad8 => btn_NavHeThong,
                _ => null
            };

            if (nutDich is not null && nutDich.Visibility == Visibility.Visible && _dsManHinh.TryGetValue(nutDich, out Func<UserControl>? factory))
            {
                pnl_NavBar.Visibility = Visibility.Visible;
                cc_MainContent.Margin = new Thickness(16, 14, 16, 14);
                ChuyenManHinh(LayManHinh(factory), nutDich);
                e.Handled = true;
            }
        }
    }

    private void CapNhatCanhBaoTuKhoChung()
    {
        CapNhatCanhBaoTon(KhoDuLieuChung.TinhTongSoCanhBao());
    }

    public void ChuyenManHinh(UserControl viewMoi, Button? btnActive)
    {
        cc_MainContent.Content = viewMoi;

        foreach (Button btn in _dsManHinh.Keys)
        {
            btn.Tag = null;
        }

        if (btnActive is not null)
        {
            btnActive.Tag = "Active";
            _btnDangChon = btnActive;
        }
        else
        {
            _btnDangChon = null;
        }
    }

    private UserControl LayManHinh(Func<UserControl> factory, bool taoMoi = false)
    {
        UserControl view = factory();
        Type loaiView = view.GetType();

        if (!taoMoi && _cacheManHinh.TryGetValue(loaiView, out UserControl? cached))
        {
            return cached;
        }

        if (view is ucBanHangPOS posView)
        {
            posView.QuayLaiQuanLyRequested += (_, _) => ThoatCheDoPOS();
        }
        else if (view is ucHangHoaGia hangHoaView)
        {
            hangHoaView.ApDungPhanQuyen(_vaiTroHienTai);
        }

        if (!taoMoi)
        {
            _cacheManHinh[loaiView] = view;
        }

        return view;
    }

    private void BtnNav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || !_dsManHinh.TryGetValue(btn, out Func<UserControl>? factory))
        {
            return;
        }

        pnl_NavBar.Visibility = Visibility.Visible;
        cc_MainContent.Margin = new Thickness(16, 14, 16, 14);
        ChuyenManHinh(LayManHinh(factory), btn);
    }

    private void btn_MoBanHangPOS_Click(object sender, RoutedEventArgs e)
    {
        MoCheDoPOS();
    }

    public void MoCheDoPOS()
    {
        if (_btnDangChon is not null)
        {
            _btnTruocKhiPOS = _btnDangChon;
        }

        pnl_NavBar.Visibility = Visibility.Collapsed;
        cc_MainContent.Margin = new Thickness(0);
        ChuyenManHinh(LayManHinh(() => new ucBanHangPOS()), null);
    }

    public void ThoatCheDoPOS()
    {
        pnl_NavBar.Visibility = Visibility.Visible;
        cc_MainContent.Margin = new Thickness(16, 14, 16, 14);

        Button? btnMucTieu = _btnTruocKhiPOS is { Visibility: Visibility.Visible }
            ? _btnTruocKhiPOS
            : _dsManHinh.Keys.FirstOrDefault(b => b.Visibility == Visibility.Visible);

        if (btnMucTieu is not null)
        {
            ChuyenManHinh(LayManHinh(_dsManHinh[btnMucTieu]), btnMucTieu);
        }
    }

    public void ApDungPhanQuyen(string vaiTro)
    {
        _vaiTroHienTai = vaiTro;

        if (_cacheManHinh.TryGetValue(typeof(ucHangHoaGia), out UserControl? cachedView) &&
            cachedView is ucHangHoaGia hangHoaView)
        {
            hangHoaView.ApDungPhanQuyen(vaiTro);
        }

        if (vaiTro == "ChuSoHuu")
        {
            foreach (Button btn in _dsManHinh.Keys)
            {
                btn.Visibility = Visibility.Visible;
            }

            btn_MoBanHangPOS.Visibility = Visibility.Visible;
            lbl_TenNguoiDung.Text = "Quản trị viên";
            lbl_VaiTro.Text = "Chủ sở hữu";

            pnl_NavBar.Visibility = Visibility.Visible;
            cc_MainContent.Margin = new Thickness(16, 14, 16, 14);
            ChuyenManHinh(LayManHinh(_dsManHinh[btn_NavTongQuan]), btn_NavTongQuan);
            return;
        }

        if (vaiTro == "NhanVien")
        {
            foreach (Button btn in _dsManHinh.Keys)
            {
                btn.Visibility = Visibility.Visible;
            }

            btn_NavBaoCao.Visibility = Visibility.Collapsed;
            btn_NavHeThong.Visibility = Visibility.Collapsed;
            btn_MoBanHangPOS.Visibility = Visibility.Visible;

            lbl_TenNguoiDung.Text = "Nhân viên bán hàng";
            lbl_VaiTro.Text = "Nhân viên";

            _btnTruocKhiPOS = btn_NavTongQuan;
            MoCheDoPOS();
            return;
        }

        // Vai trò không xác định: ẩn các tab quản trị nhạy cảm.
        btn_NavBaoCao.Visibility = Visibility.Collapsed;
        btn_NavHeThong.Visibility = Visibility.Collapsed;
        lbl_VaiTro.Text = vaiTro;
        pnl_NavBar.Visibility = Visibility.Visible;
        cc_MainContent.Margin = new Thickness(16, 14, 16, 14);
        ChuyenManHinh(LayManHinh(_dsManHinh[btn_NavTongQuan]), btn_NavTongQuan);
    }

    public void CapNhatCanhBaoTon(int soLuong)
    {
        lbl_SoCanhBao.Text = soLuong > 99 ? "99+" : soLuong.ToString();
        bd_CanhBaoBadge.Visibility = soLuong > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void btn_CanhBaoTon_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            $"Hiện có {lbl_SoCanhBao.Text} cảnh báo tồn kho / đơn chờ duyệt.",
            "Cảnh báo tồn kho",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void btn_HoTro_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "Phần mềm Quản lý Thu mua và Phân phối Thủy Hải Sản.\nChọn từng phân hệ trên thanh menu xanh để thao tác.",
            "Hướng dẫn nhanh",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void btn_TaiKhoan_Click(object sender, RoutedEventArgs e)
    {
        if (btn_TaiKhoan.ContextMenu is null)
        {
            return;
        }

        btn_TaiKhoan.ContextMenu.PlacementTarget = btn_TaiKhoan;
        btn_TaiKhoan.ContextMenu.Placement = PlacementMode.Bottom;
        btn_TaiKhoan.ContextMenu.IsOpen = true;
    }

    private void MenuDoiMatKhau_Click(object sender, RoutedEventArgs e)
    {
        DoiMatKhauRequested?.Invoke(this, EventArgs.Empty);
        if (DoiMatKhauRequested is null)
        {
            MessageBox.Show("Chức năng Đổi mật khẩu sẽ được tích hợp từ module Hệ thống.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void MenuDangXuat_Click(object sender, RoutedEventArgs e)
    {
        DangXuatRequested?.Invoke(this, EventArgs.Empty);
        if (DangXuatRequested is null)
        {
            MessageBox.Show("Chức năng Đăng xuất sẽ được tích hợp cùng màn hình Đăng nhập.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
