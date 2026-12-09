using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using GUI.Views;

namespace GUI;

public partial class MainWindow : Window
{
    private readonly Dictionary<Button, Func<UserControl>> _dsManHinh;
    private readonly Dictionary<Type, UserControl> _cacheManHinh = new();
    private Button? _btnDangChon;
    private Button? _btnTruocKhiPOS;
    private string _vaiTroHienTai = "ChuSoHuu";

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

        ApDungPhanQuyen(_vaiTroHienTai);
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
        else if (view is ucTongQuan tongQuanView)
        {
            tongQuanView.CanhBaoTongHopChanged += CapNhatCanhBaoTon;
            CapNhatCanhBaoTon(tongQuanView.TongSoCanhBao);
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
