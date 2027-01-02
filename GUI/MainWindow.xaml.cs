using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GUI.BLL;
using GUI.Services;
using GUI.Views;
using Seafood.Shared.Contracts;

namespace GUI;

public partial class MainWindow : Window
{
    private readonly Dictionary<Button, (Type ViewType, Func<UserControl> Factory)> _dsManHinh;
    private readonly Dictionary<Type, UserControl> _cacheManHinh = new();
    private readonly HashSet<string> _thongBaoDaAn = new();
    private readonly DispatcherTimer _timerDongBoThongBao;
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
        KhoDuLieuChung.DonChoXuLyThayDoi += CapNhatCanhBaoTuKhoChung;
        _timerDongBoThongBao = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _timerDongBoThongBao.Tick += async (_, _) => await DongBoDonChoXuLyNenAsync();
        _timerDongBoThongBao.Start();
        Closed += (_, _) =>
        {
            _timerDongBoThongBao.Stop();
            KhoDuLieuChung.DuLieuThayDoi -= CapNhatCanhBaoTuKhoChung;
            KhoDuLieuChung.DonChoXuLyThayDoi -= CapNhatCanhBaoTuKhoChung;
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

    private static string TaoKhoaThongBaoTuChoi(HoaDonChoXuLyDto don)
        => $"TUCHOI:{don.MaHD}:{don.NgayDuyet?.Ticks ?? 0}";

    private static async Task DongBoDonChoXuLyNenAsync()
    {
        try
        {
            await KhoDuLieuChung.LamMoiDonChoXuLyAsync();
        }
        catch
        {
            // Bỏ qua lỗi mạng tạm thời khi kiểm tra nền
        }
    }

    private void CapNhatCanhBaoTuKhoChung()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(CapNhatCanhBaoTuKhoChung);
            return;
        }
        var dsTuChoiAll = KhoDuLieuChung.LayDanhSachDonBiTuChoiNghiemThu();
        var tuChoiIds = dsTuChoiAll.Select(x => x.MaHD).ToHashSet();
        int soTon = KhoDuLieuChung.LayDanhSachCanhBaoTonKho().Count(x => !_thongBaoDaAn.Contains($"TON:{x.MaMH}"));
        int soTuChoi = dsTuChoiAll.Count(x => !_thongBaoDaAn.Contains(TaoKhoaThongBaoTuChoi(x)));
        int soDangGiao = KhoDuLieuChung.DsDonSiDangGiao.Count(x => !tuChoiIds.Contains(x.MaHD) && !_thongBaoDaAn.Contains($"GIAO:{x.MaHD}"));
        int soHoan = SessionContext.IsOwner
            ? KhoDuLieuChung.LayDanhSachChoDuyetHoanHang().Count(x => !_thongBaoDaAn.Contains($"HOAN:{x.MaHD}"))
            : 0;
        CapNhatCanhBaoTon(soTon + soTuChoi + soDangGiao + soHoan);
        if (pop_ThongBao.IsOpen)
            NapDanhSachThongBao();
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

    private void pop_ThongBao_Opened(object? sender, EventArgs e)
    {
        // Disable hit-testing while open so clicking the bell closes via StaysOpen="False" without re-firing Click
        btn_CanhBaoTon.IsHitTestVisible = false;
        btn_CanhBaoTon.Background = new SolidColorBrush(Color.FromRgb(219, 234, 254));
        ico_ChuongThongBao.Fill = (Brush)FindResource("PrimaryBlueBrush");
    }

    private void pop_ThongBao_Closed(object? sender, EventArgs e)
    {
        btn_CanhBaoTon.ClearValue(BackgroundProperty);
        ico_ChuongThongBao.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "TextSecondaryBrush");
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,
            () => btn_CanhBaoTon.IsHitTestVisible = true);
    }

    private void btn_CanhBaoTon_Click(object sender, RoutedEventArgs e)
    {
        if (pop_ThongBao.IsOpen)
        {
            pop_ThongBao.IsOpen = false;
            return;
        }

        NapDanhSachThongBao();
        pop_ThongBao.IsOpen = true;
        _ = DongBoDonChoXuLyNenAsync();
    }

    private void btn_XoaTatCaThongBao_Click(object sender, RoutedEventArgs e)
    {
        foreach (var item in KhoDuLieuChung.LayDanhSachCanhBaoTonKho())
            _thongBaoDaAn.Add($"TON:{item.MaMH}");
        foreach (var item in KhoDuLieuChung.LayDanhSachDonBiTuChoiNghiemThu())
            _thongBaoDaAn.Add(TaoKhoaThongBaoTuChoi(item));
        foreach (var item in KhoDuLieuChung.DsDonSiDangGiao)
            _thongBaoDaAn.Add($"GIAO:{item.MaHD}");
        if (SessionContext.IsOwner)
        {
            foreach (var item in KhoDuLieuChung.LayDanhSachChoDuyetHoanHang())
                _thongBaoDaAn.Add($"HOAN:{item.MaHD}");
        }
        CapNhatCanhBaoTuKhoChung();
        NapDanhSachThongBao();
    }

    private void NapDanhSachThongBao()
    {
        pnl_DanhSachThongBao.Children.Clear();

        var dsTuChoiAll = btn_NavDonHang.Visibility == Visibility.Visible
            ? KhoDuLieuChung.LayDanhSachDonBiTuChoiNghiemThu()
            : new();
        var tuChoiIds = dsTuChoiAll.Select(x => x.MaHD).ToHashSet();

        var dsTuChoi = dsTuChoiAll
            .Where(x => !_thongBaoDaAn.Contains(TaoKhoaThongBaoTuChoi(x)))
            .ToList();
        var dsTon = btn_NavHangHoa.Visibility == Visibility.Visible
            ? KhoDuLieuChung.LayDanhSachCanhBaoTonKho().Where(x => !_thongBaoDaAn.Contains($"TON:{x.MaMH}")).ToList()
            : new();
        var dsGiao = btn_NavDonHang.Visibility == Visibility.Visible
            ? KhoDuLieuChung.DsDonSiDangGiao.Where(x => !tuChoiIds.Contains(x.MaHD) && !_thongBaoDaAn.Contains($"GIAO:{x.MaHD}")).ToList()
            : new();
        var dsHoan = SessionContext.IsOwner && btn_NavDonHang.Visibility == Visibility.Visible
            ? KhoDuLieuChung.LayDanhSachChoDuyetHoanHang().Where(x => !_thongBaoDaAn.Contains($"HOAN:{x.MaHD}")).ToList()
            : new();

        int tongHien = dsTuChoi.Count + dsTon.Count + dsGiao.Count + dsHoan.Count;
        btn_XoaTatCaThongBao.IsEnabled = tongHien > 0;

        if (tongHien == 0)
        {
            StackPanel empty = new()
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 28, 0, 24)
            };
            empty.Children.Add(new TextBlock
            {
                Text = "Không có thông báo mới",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                HorizontalAlignment = HorizontalAlignment.Center
            });

            if (_thongBaoDaAn.Count > 0)
            {
                Button btnKhoiPhuc = new()
                {
                    Content = "Hiện lại thông báo đã xoá",
                    Margin = new Thickness(0, 10, 0, 0),
                    Height = 28,
                    Padding = new Thickness(12, 0, 12, 0),
                    FontSize = 12,
                    Style = (Style)FindResource("SecondaryButtonStyle"),
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                btnKhoiPhuc.Click += (_, _) =>
                {
                    _thongBaoDaAn.Clear();
                    CapNhatCanhBaoTuKhoChung();
                    NapDanhSachThongBao();
                };
                empty.Children.Add(btnKhoiPhuc);
            }

            pnl_DanhSachThongBao.Children.Add(empty);
            return;
        }

        if (dsTuChoi.Count > 0)
        {
            ThemTieuDeNhomThongBao("Đơn hàng • Bị từ chối nghiệm thu", "#DC2626");
            foreach (var don in dsTuChoi)
            {
                string key = TaoKhoaThongBaoTuChoi(don);
                ThemTheThongBao(
                    key,
                    (don.NgayDuyet ?? don.NgayLap).ToString("HH:mm dd/MM"),
                    "M12,2L1,21H23M12,6L19.53,19H4.47M11,10V14H13V10M11,16V18H13V16",
                    "#FEE2E2", "#DC2626",
                    $"{don.SoHoaDon} — {don.TenKH}",
                    $"Chủ sở hữu từ chối nghiệm thu • Lý do: {don.LyDoTuChoi}",
                    "Nhấn để mở và nghiệm thu lại đơn này",
                    () => MoTabDonHangChoXuLy(don.MaHD));
            }
        }

        if (dsTon.Count > 0)
        {
            ThemTieuDeNhomThongBao("Kho hàng • Sắp hết tồn", "#DC2626");
            foreach (var ton in dsTon)
            {
                string key = $"TON:{ton.MaMH}";
                ThemTheThongBao(
                    key,
                    "Hiện tại",
                    "M12,2L1,21H23M12,6L19.53,19H4.47M11,10V14H13V10M11,16V18H13V16",
                    "#FEE2E2", "#DC2626",
                    ton.TenSKU,
                    $"Tồn còn {ton.SoLuongTon:0.###} kg (ngưỡng {ton.NguongTonToiThieu:0.###} kg)",
                    $"{ton.MaSKU} • {ton.KhoBeMacDinh}",
                    () =>
                    {
                        pop_ThongBao.IsOpen = false;
                        pnl_NavBar.Visibility = Visibility.Visible;
                        cc_MainContent.Margin = new Thickness(16, 14, 16, 14);
                        ChuyenManHinh(LayManHinh(_dsManHinh[btn_NavHangHoa]), btn_NavHangHoa);
                    });
            }
        }

        if (dsGiao.Count > 0)
        {
            ThemTieuDeNhomThongBao("Đơn hàng • Chờ nghiệm thu", "#0070F4");
            foreach (var don in dsGiao)
            {
                string key = $"GIAO:{don.MaHD}";
                ThemTheThongBao(
                    key,
                    don.NgayLap.ToString("HH:mm dd/MM"),
                    "M18,18.5A1.5,1.5 0 0,1 16.5,17A1.5,1.5 0 0,1 18,15.5A1.5,1.5 0 0,1 19.5,17A1.5,1.5 0 0,1 18,18.5M19.5,9.5L21.46,12H17V9.5M6,18.5A1.5,1.5 0 0,1 4.5,17A1.5,1.5 0 0,1 6,15.5A1.5,1.5 0 0,1 7.5,17A1.5,1.5 0 0,1 6,18.5M20,8H17V4H3C1.89,4 1,4.89 1,6V17H3A3,3 0 0,0 6,20A3,3 0 0,0 9,17H15A3,3 0 0,0 18,20A3,3 0 0,0 21,17H23V12L20,8Z",
                    "#DBEAFE", "#0070F4",
                    $"{don.SoHoaDon} — {don.TenKH}",
                    $"Đơn sỉ đang giao • Tổng: {don.TongTien:N0} VNĐ",
                    "Nhấn để mở danh sách chờ nghiệm thu",
                    () => MoTabDonHangChoXuLy());
            }
        }

        if (dsHoan.Count > 0)
        {
            ThemTieuDeNhomThongBao("Đơn hàng • Chờ duyệt hoàn", "#D97706");
            foreach (var hoan in dsHoan)
            {
                string key = $"HOAN:{hoan.MaHD}";
                ThemTheThongBao(
                    key,
                    hoan.NgayGui.ToString("HH:mm dd/MM"),
                    "M12.5,8C9.85,8 7.45,9 5.6,10.6L2,7V16H11L7.38,12.38C8.77,11.22 10.54,10.5 12.5,10.5C16.04,10.5 19.05,12.81 20.1,16L22.47,15.22C21.08,11.03 17.15,8 12.5,8Z",
                    "#FEF3C7", "#D97706",
                    $"{hoan.MaHoaDon} — {hoan.TenKhachHang}",
                    $"Hoàn {hoan.SoLuongHoanKg:0.###} kg • Giá trị: {hoan.GiaTriDuKien:N0} VNĐ",
                    hoan.LyDoHoan,
                    () => MoTabDonHangChoXuLy());
            }
        }
    }

    private void MoTabDonHangChoXuLy(long? chonMaHD = null)
    {
        pop_ThongBao.IsOpen = false;
        pnl_NavBar.Visibility = Visibility.Visible;
        cc_MainContent.Margin = new Thickness(16, 14, 16, 14);
        if (LayManHinh(_dsManHinh[btn_NavDonHang]) is ucDonHang dh)
        {
            ChuyenManHinh(dh, btn_NavDonHang);
            dh.MoTab(1, chonMaHD);
        }
    }

    private void ThemTieuDeNhomThongBao(string tieuDe, string hexDot)
    {
        StackPanel header = new()
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(2, pnl_DanhSachThongBao.Children.Count == 0 ? 2 : 10, 2, 6)
        };
        header.Children.Add(new Border
        {
            Width = 8,
            Height = 8,
            CornerRadius = new CornerRadius(4),
            Background = (Brush)new BrushConverter().ConvertFromString(hexDot)!,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 7, 0)
        });
        header.Children.Add(new TextBlock
        {
            Text = tieuDe,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
            VerticalAlignment = VerticalAlignment.Center
        });
        pnl_DanhSachThongBao.Children.Add(header);
    }

    private void ThemTheThongBao(
        string key,
        string thoiGian,
        string iconPathData,
        string iconBgHex,
        string iconFgHex,
        string tieuDe,
        string noiDung,
        string phuDe,
        Action onClick)
    {
        Brush normalBg = new SolidColorBrush(Color.FromRgb(248, 250, 252));
        Brush hoverBg = new SolidColorBrush(Color.FromRgb(239, 246, 255));

        Border card = new()
        {
            Background = normalBg,
            BorderBrush = (Brush)FindResource("BorderLightBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 9, 10, 10),
            Margin = new Thickness(0, 0, 0, 8),
            Cursor = Cursors.Hand
        };
        card.MouseEnter += (_, _) => card.Background = hoverBg;
        card.MouseLeave += (_, _) => card.Background = normalBg;

        StackPanel body = new();

        DockPanel topRow = new() { LastChildFill = false, Margin = new Thickness(0, 0, 0, 6) };
        topRow.Children.Add(new TextBlock
        {
            Text = thoiGian,
            FontSize = 11,
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
            VerticalAlignment = VerticalAlignment.Center
        });

        Button btnClose = new()
        {
            Content = "✕",
            Width = 22,
            Height = 22,
            FontSize = 11,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
            Cursor = Cursors.Hand,
            ToolTip = "Ẩn thông báo này"
        };
        DockPanel.SetDock(btnClose, Dock.Right);
        btnClose.Click += (_, e) =>
        {
            e.Handled = true;
            _thongBaoDaAn.Add(key);
            CapNhatCanhBaoTuKhoChung();
            NapDanhSachThongBao();
        };
        topRow.Children.Add(btnClose);
        body.Children.Add(topRow);

        Grid contentRow = new();
        contentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        contentRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Border iconBadge = new()
        {
            Width = 34,
            Height = 34,
            CornerRadius = new CornerRadius(8),
            Background = (Brush)new BrushConverter().ConvertFromString(iconBgHex)!,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 1, 10, 0),
            Child = new System.Windows.Shapes.Path
            {
                Width = 17,
                Height = 17,
                Stretch = Stretch.Uniform,
                Fill = (Brush)new BrushConverter().ConvertFromString(iconFgHex)!,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Data = Geometry.Parse(iconPathData)
            }
        };
        Grid.SetColumn(iconBadge, 0);
        contentRow.Children.Add(iconBadge);

        StackPanel textCol = new();
        textCol.Children.Add(new TextBlock
        {
            Text = tieuDe,
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("TextPrimaryBrush"),
            TextWrapping = TextWrapping.Wrap
        });
        textCol.Children.Add(new TextBlock
        {
            Text = noiDung,
            FontSize = 12,
            Foreground = (Brush)FindResource("TextPrimaryBrush"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 0)
        });
        textCol.Children.Add(new TextBlock
        {
            Text = phuDe,
            FontSize = 11,
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 0, 0)
        });
        Grid.SetColumn(textCol, 1);
        contentRow.Children.Add(textCol);

        body.Children.Add(contentRow);
        card.Child = body;

        card.MouseLeftButtonUp += (_, e) =>
        {
            if (e.OriginalSource is DependencyObject dep)
            {
                DependencyObject? cur = dep;
                while (cur is not null)
                {
                    if (cur == btnClose) return;
                    cur = VisualTreeHelper.GetParent(cur);
                }
            }
            onClick();
        };

        pnl_DanhSachThongBao.Children.Add(card);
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
