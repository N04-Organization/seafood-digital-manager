using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using GUI.BLL;
using GUI.Services;
using GUI.Views;
using Seafood.Shared.Contracts;

namespace GUI;

public partial class MainWindow : Window
{
    private readonly Dictionary<Button, (Type ViewType, Func<UserControl> Factory)> _dsManHinh;
    private readonly Dictionary<Type, UserControl> _cacheManHinh = new();
    private Button? _btnDangChon;
    private Button? _btnTruocKhiPOS;
    private string _vaiTroHienTai = UserRoles.NhanVien;

    public event EventHandler? DoiMatKhauRequested;
    public event EventHandler? DangXuatRequested;

    public MainWindow()
    {
        InitializeComponent();

        // Điểm đăng ký tập trung các màn hình con (kèm Type để tra cache KHÔNG khởi tạo thừa)
        _dsManHinh = new Dictionary<Button, (Type, Func<UserControl>)>
        {
            [btn_NavTongQuan] = (typeof(ucTongQuan), TaoManHinhTongQuan),
            [btn_NavHangHoa]  = (typeof(ucHangHoaGia), () => new ucHangHoaGia()),
            [btn_NavThuMua]   = (typeof(ucThuMua), () => new ucThuMua()),
            [btn_NavDonHang]  = (typeof(ucDonHang), () => new ucDonHang()),
            [btn_NavDoiTac]   = (typeof(ucDoiTac), TaoManHinhDoiTac),
            [btn_NavCongNo]   = (typeof(ucCongNoThuChi), () => new ucCongNoThuChi()),
            [btn_NavBaoCao]   = (typeof(ucBaoCao), TaoManHinhBaoCao),
            [btn_NavHeThong]  = (typeof(ucHeThong), () => new ucHeThong())
        };

        KhoDuLieuChung.DuLieuThayDoi += CapNhatCanhBaoTuKhoChung;
        Closed += (_, _) =>
        {
            KhoDuLieuChung.DuLieuThayDoi -= CapNhatCanhBaoTuKhoChung;
            _cacheManHinh.Clear();
        };

        ApDungPhanQuyen(SessionContext.VaiTro, SessionContext.HoTen);
        CapNhatCanhBaoTuKhoChung();
        bd_CanhBaoRamTop.Visibility = SessionContext.IsInMemoryMode ? Visibility.Visible : Visibility.Collapsed;
        Loaded += async (_, _) => await KiemTraCheDoRamNenAsync();
    }

    private async Task KiemTraCheDoRamNenAsync()
    {
        try
        {
            var (ok, data, _, _) = await ApiClient.Instance.CheckHealthDetailedAsync();
            bool isRam = ok && string.Equals(data?.Mode, "IN_MEMORY_RAM", StringComparison.OrdinalIgnoreCase);
            SessionContext.IsInMemoryMode = isRam;
            bd_CanhBaoRamTop.Visibility = isRam ? Visibility.Visible : Visibility.Collapsed;
        }
        catch
        {
            // Bỏ qua nếu kiểm tra nền lỗi tạm thời
        }
    }

    private UserControl TaoManHinhTongQuan()
    {
        ucTongQuan tq = new();
        tq.YeuCauChuyenManHinh += dich =>
        {
            switch (dich)
            {
                case "HangHoa" when btn_NavHangHoa.Visibility == Visibility.Visible:
                    ChuyenManHinh(LayManHinh(_dsManHinh[btn_NavHangHoa]), btn_NavHangHoa);
                    break;
                case "DonHang_TraCuu" when btn_NavDonHang.Visibility == Visibility.Visible:
                    if (LayManHinh(_dsManHinh[btn_NavDonHang]) is ucDonHang dh0)
                    {
                        ChuyenManHinh(dh0, btn_NavDonHang);
                        dh0.MoTab(0);
                    }
                    break;
                case "DonHang_NghiemThu" when btn_NavDonHang.Visibility == Visibility.Visible:
                case "DonHang_DuyetHoan" when btn_NavDonHang.Visibility == Visibility.Visible:
                    if (LayManHinh(_dsManHinh[btn_NavDonHang]) is ucDonHang dh1)
                    {
                        ChuyenManHinh(dh1, btn_NavDonHang);
                        dh1.MoTab(1);
                    }
                    break;
                case "POS" when btn_MoBanHangPOS.Visibility == Visibility.Visible:
                    MoCheDoPOS();
                    break;
                case "ThuMua" when btn_NavThuMua.Visibility == Visibility.Visible:
                    ChuyenManHinh(LayManHinh(_dsManHinh[btn_NavThuMua]), btn_NavThuMua);
                    break;
                case "CongNo" when btn_NavCongNo.Visibility == Visibility.Visible:
                    ChuyenManHinh(LayManHinh(_dsManHinh[btn_NavCongNo]), btn_NavCongNo);
                    break;
            }
        };
        return tq;
    }

    private UserControl TaoManHinhDoiTac()
    {
        ucDoiTac dt = new();
        dt.YeuCauMoCongNo += async (tabIndex, maKH, maNCC) =>
        {
            if (btn_NavCongNo.Visibility != Visibility.Visible) return;
            if (LayManHinh(_dsManHinh[btn_NavCongNo]) is ucCongNoThuChi cn)
            {
                ChuyenManHinh(cn, btn_NavCongNo);
                try
                {
                    await cn.MoTabVaChonDoiTuongAsync(tabIndex, maKH, maNCC);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Không thể mở công nợ đối tượng", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        };
        return dt;
    }

    private UserControl TaoManHinhBaoCao()
    {
        ucBaoCao bc = new();
        bc.YeuCauMoDoiSoat += (_, _) =>
        {
            if (btn_NavHeThong.Visibility != Visibility.Visible) return;
            if (LayManHinh(_dsManHinh[btn_NavHeThong]) is ucHeThong ht)
            {
                ChuyenManHinh(ht, btn_NavHeThong);
                ht.MoTabKetNoi();
            }
        };
        return bc;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        Key phim = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            Key.DeadCharProcessed => e.DeadCharProcessedKey,
            _ => e.Key
        };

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

            if (cc_MainContent.Content is ucThuMua thuMua && thuMua.ThuXuLyPhimEsc())
            {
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

        if (phim == Key.F10 && btn_MoBanHangPOS.Visibility == Visibility.Visible)
        {
            if (cc_MainContent.Content is ucBanHangPOS)
                ThoatCheDoPOS();
            else
                MoCheDoPOS();
            e.Handled = true;
            return;
        }

        ModifierKeys mods = Keyboard.Modifiers;
        if ((mods & ModifierKeys.Shift) == 0 &&
            ((mods & ModifierKeys.Control) == ModifierKeys.Control || (mods & ModifierKeys.Alt) == ModifierKeys.Alt))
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

            if (nutDich is not null && nutDich.Visibility == Visibility.Visible && _dsManHinh.TryGetValue(nutDich, out var entry))
            {
                pnl_NavBar.Visibility = Visibility.Visible;
                cc_MainContent.Margin = new Thickness(16, 14, 16, 14);
                ChuyenManHinh(LayManHinh(entry), nutDich);
                _ = DongBoKhoChungNenAsync();
                e.Handled = true;
            }
        }
    }

    private void CapNhatCanhBaoTuKhoChung()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(CapNhatCanhBaoTuKhoChung);
            return;
        }
        int soTon = KhoDuLieuChung.LayDanhSachCanhBaoTonKho().Count;
        int soDangGiao = KhoDuLieuChung.SoDonSiDangGiao;
        int soHoan = SessionContext.IsOwner ? KhoDuLieuChung.LayDanhSachChoDuyetHoanHang().Count : 0;
        CapNhatCanhBaoTon(soTon + soDangGiao + soHoan);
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

    private UserControl LayManHinh((Type ViewType, Func<UserControl> Factory) entry, bool taoMoi = false)
    {
        if (!taoMoi && _cacheManHinh.TryGetValue(entry.ViewType, out UserControl? cached))
        {
            return cached;
        }

        UserControl view = entry.Factory();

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
            _cacheManHinh[entry.ViewType] = view;
        }

        return view;
    }

    private async void BtnNav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || !_dsManHinh.TryGetValue(btn, out var entry))
        {
            return;
        }

        pnl_NavBar.Visibility = Visibility.Visible;
        cc_MainContent.Margin = new Thickness(16, 14, 16, 14);
        ChuyenManHinh(LayManHinh(entry), btn);

        await DongBoKhoChungNenAsync();
    }

    private static async Task DongBoKhoChungNenAsync()
    {
        try
        {
            await KhoDuLieuChung.NapNeuCanAsync(TimeSpan.FromSeconds(45));
        }
        catch
        {
            // Giữ dữ liệu hiện có nếu mất kết nối tạm thời
        }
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
        ChuyenManHinh(LayManHinh((typeof(ucBanHangPOS), () => new ucBanHangPOS())), null);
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

    public void ApDungPhanQuyen(string vaiTro, string? hoTen = null)
    {
        _vaiTroHienTai = vaiTro;

        if (_cacheManHinh.TryGetValue(typeof(ucHangHoaGia), out UserControl? cachedView) &&
            cachedView is ucHangHoaGia hangHoaView)
        {
            hangHoaView.ApDungPhanQuyen(vaiTro);
        }

        if (vaiTro == UserRoles.ChuSoHuu)
        {
            foreach (Button btn in _dsManHinh.Keys)
            {
                btn.Visibility = Visibility.Visible;
            }

            btn_MoBanHangPOS.Visibility = Visibility.Visible;
            string tenHienThi = string.IsNullOrWhiteSpace(hoTen)
                || string.Equals(hoTen.Trim(), "Chủ sở hữu", StringComparison.OrdinalIgnoreCase)
                || string.Equals(hoTen.Trim(), "Chủ sở hữu hệ thống", StringComparison.OrdinalIgnoreCase)
                ? "Quản trị viên"
                : hoTen.Trim();
            lbl_TenNguoiDung.Text = tenHienThi;
            lbl_VaiTro.Text = "Chủ sở hữu";

            pnl_NavBar.Visibility = Visibility.Visible;
            cc_MainContent.Margin = new Thickness(16, 14, 16, 14);
            ChuyenManHinh(LayManHinh(_dsManHinh[btn_NavTongQuan]), btn_NavTongQuan);
            return;
        }

        if (vaiTro == UserRoles.NhanVien)
        {
            foreach (Button btn in _dsManHinh.Keys)
            {
                btn.Visibility = Visibility.Visible;
            }

            btn_NavBaoCao.Visibility = Visibility.Collapsed;
            btn_NavHeThong.Visibility = Visibility.Collapsed;
            btn_MoBanHangPOS.Visibility = Visibility.Visible;

            lbl_TenNguoiDung.Text = string.IsNullOrWhiteSpace(hoTen) ? "Nhân viên" : hoTen;
            lbl_VaiTro.Text = "Nhân viên";

            _btnTruocKhiPOS = btn_NavTongQuan;
            MoCheDoPOS();
            return;
        }

        btn_NavBaoCao.Visibility = Visibility.Collapsed;
        btn_NavHeThong.Visibility = Visibility.Collapsed;
        lbl_TenNguoiDung.Text = string.IsNullOrWhiteSpace(hoTen) ? "Người dùng" : hoTen;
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
        int soTon = KhoDuLieuChung.LayDanhSachCanhBaoTonKho().Count;
        int soDangGiao = KhoDuLieuChung.SoDonSiDangGiao;
        int soHoan = SessionContext.IsOwner ? KhoDuLieuChung.LayDanhSachChoDuyetHoanHang().Count : 0;

        mnu_CanhBao.Items.Clear();

        if (soTon == 0 && soDangGiao == 0 && soHoan == 0)
        {
            mnu_CanhBao.Items.Add(new MenuItem
            {
                Header = "✓ Không có cảnh báo vận hành",
                IsEnabled = false
            });
        }
        else
        {
            if (soTon > 0 && btn_NavHangHoa.Visibility == Visibility.Visible)
            {
                MenuItem itemTon = new() { Header = $"📦 Mặt hàng sắp hết tồn ({soTon})  →" };
                itemTon.Click += (_, _) =>
                {
                    pnl_NavBar.Visibility = Visibility.Visible;
                    cc_MainContent.Margin = new Thickness(16, 14, 16, 14);
                    ChuyenManHinh(LayManHinh(_dsManHinh[btn_NavHangHoa]), btn_NavHangHoa);
                };
                mnu_CanhBao.Items.Add(itemTon);
            }

            if (soDangGiao > 0 && btn_NavDonHang.Visibility == Visibility.Visible)
            {
                MenuItem itemGiao = new() { Header = $"🚚 Đơn sỉ chờ nghiệm thu ({soDangGiao})  →" };
                itemGiao.Click += (_, _) =>
                {
                    pnl_NavBar.Visibility = Visibility.Visible;
                    cc_MainContent.Margin = new Thickness(16, 14, 16, 14);
                    if (LayManHinh(_dsManHinh[btn_NavDonHang]) is ucDonHang dh)
                    {
                        ChuyenManHinh(dh, btn_NavDonHang);
                        dh.MoTab(1);
                    }
                };
                mnu_CanhBao.Items.Add(itemGiao);
            }

            if (soHoan > 0 && SessionContext.IsOwner && btn_NavDonHang.Visibility == Visibility.Visible)
            {
                MenuItem itemHoan = new() { Header = $"↩ Đơn sỉ chờ duyệt hoàn ({soHoan})  →" };
                itemHoan.Click += (_, _) =>
                {
                    pnl_NavBar.Visibility = Visibility.Visible;
                    cc_MainContent.Margin = new Thickness(16, 14, 16, 14);
                    if (LayManHinh(_dsManHinh[btn_NavDonHang]) is ucDonHang dh)
                    {
                        ChuyenManHinh(dh, btn_NavDonHang);
                        dh.MoTab(1);
                    }
                };
                mnu_CanhBao.Items.Add(itemHoan);
            }
        }

        mnu_CanhBao.PlacementTarget = btn_CanhBaoTon;
        mnu_CanhBao.Placement = PlacementMode.Bottom;
        mnu_CanhBao.IsOpen = true;
    }

    private void btn_HoTro_Click(object sender, RoutedEventArgs e)
    {
        string noiDung = SessionContext.IsOwner
            ? $"Phần mềm Quản lý Thu mua và Phân phối Thủy Hải Sản.\nAPI đang kết nối: {ApiClient.Instance.BaseUrl}\n\nPhím tắt điều hướng:\n• F10: Bật / Tắt Bán hàng (POS)\n• Ctrl + 1 → 8 (hoặc Alt + 1 → 8): Chuyển nhanh phân hệ\n• Esc: Quay lại màn hình Tổng quan\n\nPhím tắt trong POS:\n• F2: Đổi Bán lẻ / Bán sỉ  •  F3: Tìm hàng\n• F4: Chọn khách  •  F8: Hóa đơn mới  •  F9: Thanh toán"
            : "Phần mềm Quản lý Thu mua và Phân phối Thủy Hải Sản.\n\nPhím tắt điều hướng (Nhân viên):\n• F10: Bật / Tắt Bán hàng (POS)\n• Ctrl + 1 → 6 (hoặc Alt + 1 → 6): Chuyển nhanh phân hệ\n• Esc: Quay lại màn hình Tổng quan\n\nPhím tắt trong POS:\n• F2: Đổi Bán lẻ / Bán sỉ  •  F3: Tìm hàng\n• F4: Chọn khách  •  F8: Hóa đơn mới  •  F9: Thanh toán\n• ↑ / ↓ / ← / → & Enter: Di chuyển & chọn nhanh";
        MessageBox.Show(
            noiDung,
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
        winDoiMatKhau popup = new() { Owner = this };
        popup.ShowDialog();
    }

    private void MenuDangXuat_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Bạn có chắc muốn đăng xuất khỏi phiên làm việc hiện tại?", "Đăng xuất",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        _cacheManHinh.Clear();
        DangXuatRequested?.Invoke(this, EventArgs.Empty);
    }
}
