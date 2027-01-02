using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GUI.BLL;
using GUI.Services;
using GUI.Views.Popups;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class ucDoiTac : UserControl
{
    private static readonly Brush QuyenChuBgBrush = TaoBrushDongBang(239, 246, 255);
    private static readonly Brush QuyenChuFgBrush = TaoBrushDongBang(29, 78, 216);
    private static readonly Brush QuyenNvBgBrush = TaoBrushDongBang(254, 243, 199);
    private static readonly Brush QuyenNvFgBrush = TaoBrushDongBang(146, 64, 14);

    private static Brush TaoBrushDongBang(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private List<KhachHangDto> _dsKhachHang = new();
    private List<NhaCungCapDto> _dsNhaCungCap = new();
    private int? _maKHDangSua;
    private int? _maNCCDangSua;
    private bool _dangDatLaiBoLoc;
    private bool _dangTaiDuLieu;
    private bool _dangTuCapNhat;
    private int _phienBanDaNap = -1;

    /// <summary>Yêu cầu MainWindow chuyển sang màn hình Công nợ & Sổ quỹ: (tabIndex, maKH, maNCC).</summary>
    public event Action<int, int?, int?>? YeuCauMoCongNo;

    public ucDoiTac()
    {
        InitializeComponent();
        Unloaded += (_, _) => KhoDuLieuChung.DuLieuThayDoi -= OnKhoChungThayDoi;
        PreviewKeyDown += UcDoiTac_PreviewKeyDown;
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= OnKhoChungThayDoi;
        KhoDuLieuChung.DuLieuThayDoi += OnKhoChungThayDoi;

        ApDungPhanQuyenHienThi();
        if (_phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
            await TaiDuLieuAsync();

        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (tab_DoiTac.SelectedItem is TabItem activeTab) activeTab.Focus();
        });
    }

    private void OnKhoChungThayDoi()
    {
        if (!IsLoaded || _dangTuCapNhat || _phienBanDaNap == KhoDuLieuChung.PhienBanDuLieu) return;
        _ = Dispatcher.InvokeAsync(async () =>
        {
            if (IsVisible && !_dangTuCapNhat && _phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
            {
                await TaiDuLieuAsync();
            }
        });
    }

    private void ApDungPhanQuyenHienThi()
    {
        bool isOwner = SessionContext.IsOwner;
        bd_QuyenDoiTac.Background = isOwner ? QuyenChuBgBrush : QuyenNvBgBrush;
        lbl_QuyenDoiTac.Foreground = isOwner ? QuyenChuFgBrush : QuyenNvFgBrush;
        lbl_QuyenDoiTac.Text = isOwner ? "Quyền: Chủ sở hữu" : "Quyền: Nhân viên (Khách lẻ & NCC)";
    }

    public async Task TaiDuLieuAsync()
    {
        if (!SessionContext.IsAuthenticated || _dangTaiDuLieu) return;

        _dangTaiDuLieu = true;
        try
        {
            // Luôn tải đủ cả đối tác đã ngừng để KPI Phải thu / Phải trả không bỏ sót công nợ cũ
            Task<List<KhachHangDto>> tKh = ApiClient.Instance.GetCustomersAsync(loai: null, onlyActive: false);
            Task<List<NhaCungCapDto>> tNcc = ApiClient.Instance.GetSuppliersAsync(onlyActive: false);
            await Task.WhenAll(tKh, tNcc);

            _dsKhachHang = tKh.Result;
            _dsNhaCungCap = tNcc.Result;

            LocVaHienThiKhachHang();
            LocVaHienThiNhaCungCap();
            CapNhatKpiHeader();
            _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể tải danh sách đối tác", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangTaiDuLieu = false;
        }
    }

    private void CapNhatKpiHeader()
    {
        int khHoatDong = _dsKhachHang.Count(x => x.TrangThai);
        int nccHoatDong = _dsNhaCungCap.Count(x => x.TrangThai);
        decimal tongPhaiThu = _dsKhachHang.Sum(x => x.DuNoPhaiThu);
        decimal tongPhaiTra = _dsNhaCungCap.Sum(x => x.DuNoPhaiTra);

        lbl_KpiKhachHang.Text = $"{khHoatDong} khách hàng";
        lbl_KpiPhaiThu.Text = $"Phải thu: {tongPhaiThu:N0} VNĐ";
        lbl_KpiNhaCungCap.Text = $"{nccHoatDong} nhà cung cấp";
        lbl_KpiPhaiTra.Text = $"Phải trả: {tongPhaiTra:N0} VNĐ";
    }

    private void LocVaHienThiKhachHang()
    {
        string kw = (txt_TimKhachHang.Text ?? string.Empty).Trim();
        string loai = (cbo_LocLoaiKH.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? string.Empty;

        IEnumerable<KhachHangDto> q = _dsKhachHang;
        if (chk_HienKHDaNgung.IsChecked != true)
        {
            q = q.Where(x => x.TrangThai);
        }
        if (!string.IsNullOrEmpty(loai))
        {
            q = q.Where(x => string.Equals(x.LoaiKhachHang, loai, StringComparison.OrdinalIgnoreCase));
        }
        if (chk_ChiConNoKH.IsChecked == true)
        {
            q = q.Where(x => x.DuNoPhaiThu > 0m);
        }
        if (!string.IsNullOrEmpty(kw))
        {
            q = q.Where(x =>
                x.TenKH.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(x.SoDienThoai) && x.SoDienThoai.Contains(kw, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrEmpty(x.DiaChi) && x.DiaChi.Contains(kw, StringComparison.OrdinalIgnoreCase)));
        }

        List<KhachHangRowVM> rows = q.Select(x => new KhachHangRowVM(x)).ToList();
        dg_KhachHang.ItemsSource = rows;
        bd_TrongKhachHang.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        KhachHangRowVM? match = _maKHDangSua.HasValue
            ? rows.FirstOrDefault(r => r.MaKH == _maKHDangSua.Value)
            : null;

        if (match is not null)
        {
            dg_KhachHang.SelectedItem = match;
        }
        else if (rows.Count > 0)
        {
            dg_KhachHang.SelectedItem = rows[0];
        }
        else
        {
            _maKHDangSua = null;
            btn_SuaKH.IsEnabled = false;
        }
    }

    private void LocVaHienThiNhaCungCap()
    {
        string kw = (txt_TimNCC.Text ?? string.Empty).Trim();
        string loai = (cbo_LocLoaiNCC.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? string.Empty;

        IEnumerable<NhaCungCapDto> q = _dsNhaCungCap;
        if (chk_HienNCCDaNgung.IsChecked != true)
        {
            q = q.Where(x => x.TrangThai);
        }
        if (!string.IsNullOrEmpty(loai))
        {
            q = q.Where(x => string.Equals(x.LoaiNCC, loai, StringComparison.OrdinalIgnoreCase));
        }
        if (chk_ChiConNoNCC.IsChecked == true)
        {
            q = q.Where(x => x.DuNoPhaiTra > 0m);
        }
        if (!string.IsNullOrEmpty(kw))
        {
            q = q.Where(x =>
                x.TenNCC.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(x.SoDienThoai) && x.SoDienThoai.Contains(kw, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrEmpty(x.NganHang) && x.NganHang.Contains(kw, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrEmpty(x.SoTaiKhoan) && x.SoTaiKhoan.Contains(kw, StringComparison.OrdinalIgnoreCase)));
        }

        List<NhaCungCapRowVM> rows = q.Select(x => new NhaCungCapRowVM(x)).ToList();
        dg_NhaCungCap.ItemsSource = rows;
        bd_TrongNhaCungCap.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        NhaCungCapRowVM? match = _maNCCDangSua.HasValue
            ? rows.FirstOrDefault(r => r.MaNCC == _maNCCDangSua.Value)
            : null;

        if (match is not null)
        {
            dg_NhaCungCap.SelectedItem = match;
        }
        else if (rows.Count > 0)
        {
            dg_NhaCungCap.SelectedItem = rows[0];
        }
        else
        {
            _maNCCDangSua = null;
            btn_SuaNCC.IsEnabled = false;
        }
    }

    private void dg_KhachHang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_KhachHang.SelectedItem is KhachHangRowVM row)
        {
            _maKHDangSua = row.MaKH;
            btn_SuaKH.IsEnabled = true;
        }
        else
        {
            _maKHDangSua = null;
            btn_SuaKH.IsEnabled = false;
        }
    }

    private void dg_NhaCungCap_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_NhaCungCap.SelectedItem is NhaCungCapRowVM row)
        {
            _maNCCDangSua = row.MaNCC;
            btn_SuaNCC.IsEnabled = true;
        }
        else
        {
            _maNCCDangSua = null;
            btn_SuaNCC.IsEnabled = false;
        }
    }

    private async Task MoPopupKhachHangAsync(KhachHangDto? kh)
    {
        frmThemDoiTac popup = kh is null ? new(laNhaCungCap: false) : new(kh);
        popup.Owner = Window.GetWindow(this);

        bool? ketQua = popup.ShowDialog();
        if (popup.YeuCauMoCongNo is { } yeuCau)
        {
            YeuCauMoCongNo?.Invoke(yeuCau.TabIndex, yeuCau.MaKH, yeuCau.MaNCC);
            return;
        }

        if (ketQua != true || !popup.MaDoiTacKetQua.HasValue) return;

        _maKHDangSua = popup.MaDoiTacKetQua.Value;
        _dangTuCapNhat = true;
        try
        {
            await TaiDuLieuAsync();
            await KhoDuLieuChung.NapTuApiAsync();
            _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Đã lưu khách hàng nhưng chưa đồng bộ được dữ liệu dùng chung do lỗi kết nối máy chủ.\nChi tiết: {ex.Message}",
                "Lỗi đồng bộ dữ liệu",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            _dangTuCapNhat = false;
        }
    }

    private async Task MoPopupNhaCungCapAsync(NhaCungCapDto? ncc)
    {
        frmThemDoiTac popup = ncc is null ? new(laNhaCungCap: true) : new(ncc);
        popup.Owner = Window.GetWindow(this);

        bool? ketQua = popup.ShowDialog();
        if (popup.YeuCauMoCongNo is { } yeuCau)
        {
            YeuCauMoCongNo?.Invoke(yeuCau.TabIndex, yeuCau.MaKH, yeuCau.MaNCC);
            return;
        }

        if (ketQua != true || !popup.MaDoiTacKetQua.HasValue) return;

        _maNCCDangSua = popup.MaDoiTacKetQua.Value;
        _dangTuCapNhat = true;
        try
        {
            await TaiDuLieuAsync();
            await KhoDuLieuChung.NapTuApiAsync();
            _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Đã lưu nhà cung cấp nhưng chưa đồng bộ được dữ liệu dùng chung do lỗi kết nối máy chủ.\nChi tiết: {ex.Message}",
                "Lỗi đồng bộ dữ liệu",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            _dangTuCapNhat = false;
        }
    }

    private void txt_TimKhachHang_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimKH.Visibility = string.IsNullOrEmpty(txt_TimKhachHang.Text) ? Visibility.Visible : Visibility.Collapsed;
        if (!_dangDatLaiBoLoc) LocVaHienThiKhachHang();
    }

    private void cbo_LocLoaiKH_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded && !_dangDatLaiBoLoc) LocVaHienThiKhachHang();
    }

    private void chk_ChiConNoKH_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded && !_dangDatLaiBoLoc) LocVaHienThiKhachHang();
    }

    private void chk_HienKHDaNgung_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded && !_dangDatLaiBoLoc) LocVaHienThiKhachHang();
    }

    private async void btn_LamMoiKH_Click(object sender, RoutedEventArgs e)
    {
        _dangDatLaiBoLoc = true;
        txt_TimKhachHang.Text = string.Empty;
        cbo_LocLoaiKH.SelectedIndex = 0;
        chk_ChiConNoKH.IsChecked = false;
        chk_HienKHDaNgung.IsChecked = false;
        _dangDatLaiBoLoc = false;
        await TaiDuLieuAsync();
    }

    private async void btn_ThemMoiKH_Click(object sender, RoutedEventArgs e)
        => await MoPopupKhachHangAsync(null);

    private async void btn_SuaKH_Click(object sender, RoutedEventArgs e)
    {
        if (dg_KhachHang.SelectedItem is KhachHangRowVM row)
            await MoPopupKhachHangAsync(row.Goc);
    }

    private async void dg_KhachHang_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (TimDataGridRow(e.OriginalSource as DependencyObject) is not null && dg_KhachHang.SelectedItem is KhachHangRowVM row)
            await MoPopupKhachHangAsync(row.Goc);
    }

    private void txt_TimNCC_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimNCC.Visibility = string.IsNullOrEmpty(txt_TimNCC.Text) ? Visibility.Visible : Visibility.Collapsed;
        if (!_dangDatLaiBoLoc) LocVaHienThiNhaCungCap();
    }

    private void cbo_LocLoaiNCC_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded && !_dangDatLaiBoLoc) LocVaHienThiNhaCungCap();
    }

    private void chk_ChiConNoNCC_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded && !_dangDatLaiBoLoc) LocVaHienThiNhaCungCap();
    }

    private void chk_HienNCCDaNgung_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded && !_dangDatLaiBoLoc) LocVaHienThiNhaCungCap();
    }

    private async void btn_LamMoiNCC_Click(object sender, RoutedEventArgs e)
    {
        _dangDatLaiBoLoc = true;
        txt_TimNCC.Text = string.Empty;
        cbo_LocLoaiNCC.SelectedIndex = 0;
        chk_ChiConNoNCC.IsChecked = false;
        chk_HienNCCDaNgung.IsChecked = false;
        _dangDatLaiBoLoc = false;
        await TaiDuLieuAsync();
    }

    private async void btn_ThemMoiNCC_Click(object sender, RoutedEventArgs e)
        => await MoPopupNhaCungCapAsync(null);

    private async void btn_SuaNCC_Click(object sender, RoutedEventArgs e)
    {
        if (dg_NhaCungCap.SelectedItem is NhaCungCapRowVM row)
            await MoPopupNhaCungCapAsync(row.Goc);
    }

    private async void dg_NhaCungCap_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (TimDataGridRow(e.OriginalSource as DependencyObject) is not null && dg_NhaCungCap.SelectedItem is NhaCungCapRowVM row)
            await MoPopupNhaCungCapAsync(row.Goc);
    }

    private static DataGridRow? TimDataGridRow(DependencyObject? source)
    {
        while (source is not null && source is not DataGridRow)
            source = VisualTreeHelper.GetParent(source);
        return source as DataGridRow;
    }

    private void btn_KpiKhachHang_Click(object sender, RoutedEventArgs e)
    {
        tab_DoiTac.SelectedIndex = 0;
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () => tab_KhachHang.Focus());
    }

    private void btn_KpiPhaiThu_Click(object sender, RoutedEventArgs e) => YeuCauMoCongNo?.Invoke(0, null, null);

    private void btn_KpiNhaCungCap_Click(object sender, RoutedEventArgs e)
    {
        tab_DoiTac.SelectedIndex = 1;
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () => tab_NhaCungCap.Focus());
    }

    private void btn_KpiPhaiTra_Click(object sender, RoutedEventArgs e) => YeuCauMoCongNo?.Invoke(0, null, null);

    // --- ĐIỀU HƯỚNG BÀN PHÍM 4 CHIỀU (ĐỒNG BỘ TOÀN HỆ THỐNG) ---
    private static void FocusControl(Control ctrl)
    {
        ctrl.Focus();
        if (ctrl is TextBox tb) tb.CaretIndex = tb.Text.Length;
    }

    private static Control? TimControlHopLe(Control[] list, int curIdx, int step)
    {
        for (int i = curIdx + step; i >= 0 && i < list.Length; i += step)
            if (list[i].IsEnabled && list[i].IsVisible)
                return list[i];
        return null;
    }

    private static void FocusDataGridRow(DataGrid grid, int index)
    {
        if (grid.Items.Count == 0) return;
        index = Math.Clamp(index, 0, grid.Items.Count - 1);
        grid.SelectedIndex = index;
        grid.ScrollIntoView(grid.Items[index]);
        DataGridRow? row = grid.ItemContainerGenerator.ContainerFromIndex(index) as DataGridRow;
        if (row is null)
        {
            grid.UpdateLayout();
            row = grid.ItemContainerGenerator.ContainerFromIndex(index) as DataGridRow;
        }
        if (row is not null)
            row.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        else
            grid.Focus();
    }

    private void UcDoiTac_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        Key phim = e.Key == Key.System
            ? e.SystemKey
            : e.Key == Key.ImeProcessed
                ? e.ImeProcessedKey
                : e.Key == Key.DeadCharProcessed
                    ? e.DeadCharProcessedKey
                    : e.Key;

        // 1. ComboBox đang xổ danh sách: ↑/↓ xoay vòng đầu <-> cuối, Enter chốt, ←/→ đóng & chuyển ô
        ComboBox? openCombo = cbo_LocLoaiKH.IsDropDownOpen ? cbo_LocLoaiKH
            : cbo_LocLoaiNCC.IsDropDownOpen ? cbo_LocLoaiNCC
            : null;
        if (openCombo is not null)
        {
            if (phim is Key.Down or Key.Up && openCombo.Items.Count > 0)
            {
                int count = openCombo.Items.Count;
                int cur = Keyboard.FocusedElement is ComboBoxItem fi
                    ? openCombo.ItemContainerGenerator.IndexFromContainer(fi)
                    : Math.Max(0, openCombo.SelectedIndex);
                if (cur < 0) cur = Math.Max(0, openCombo.SelectedIndex);
                int next = phim == Key.Down ? (cur + 1) % count : (cur - 1 + count) % count;
                if (openCombo.ItemContainerGenerator.ContainerFromIndex(next) is ComboBoxItem ni)
                {
                    ni.BringIntoView();
                    ni.Focus();
                    e.Handled = true;
                }
            }
            else if (phim == Key.Enter)
            {
                if (Keyboard.FocusedElement is ComboBoxItem fi)
                {
                    int idx = openCombo.ItemContainerGenerator.IndexFromContainer(fi);
                    if (idx >= 0) openCombo.SelectedIndex = idx;
                }
                openCombo.IsDropDownOpen = false;
                e.Handled = true;
            }
            else if (phim is Key.Left or Key.Right)
            {
                Control[] row = openCombo == cbo_LocLoaiKH
                    ? [txt_TimKhachHang, cbo_LocLoaiKH, chk_ChiConNoKH, chk_HienKHDaNgung, btn_LamMoiKH, btn_SuaKH, btn_ThemMoiKH]
                    : [txt_TimNCC, cbo_LocLoaiNCC, chk_ChiConNoNCC, chk_HienNCCDaNgung, btn_LamMoiNCC, btn_SuaNCC, btn_ThemMoiNCC];
                int idx = Array.IndexOf(row, openCombo);
                Control? target = TimControlHopLe(row, idx, phim == Key.Left ? -1 : 1);
                if (target is not null)
                {
                    openCombo.IsDropDownOpen = false;
                    _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () => FocusControl(target));
                    e.Handled = true;
                }
            }
            return;
        }

        if (phim is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter)) return;

        // 2. Di chuyển giữa 2 Tab
        TabItem[] tabs = [tab_KhachHang, tab_NhaCungCap];
        int tabIdx = Array.FindIndex(tabs, t => t.IsFocused);
        if (tabIdx >= 0)
        {
            if (phim == Key.Left && tabIdx > 0)
            {
                tab_DoiTac.SelectedIndex = tabIdx - 1;
                tabs[tabIdx - 1].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Right && tabIdx < tabs.Length - 1)
            {
                tab_DoiTac.SelectedIndex = tabIdx + 1;
                tabs[tabIdx + 1].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Down)
            {
                FocusControl(tab_DoiTac.SelectedItem == tab_KhachHang ? txt_TimKhachHang : txt_TimNCC);
                e.Handled = true;
            }
            return;
        }

        bool isTabKH = tab_DoiTac.SelectedItem == tab_KhachHang;
        TabItem activeTab = isTabKH ? tab_KhachHang : tab_NhaCungCap;
        DataGrid activeGrid = isTabKH ? dg_KhachHang : dg_NhaCungCap;
        Control[] filterRow = isTabKH
            ? [txt_TimKhachHang, cbo_LocLoaiKH, chk_ChiConNoKH, chk_HienKHDaNgung, btn_LamMoiKH, btn_SuaKH, btn_ThemMoiKH]
            : [txt_TimNCC, cbo_LocLoaiNCC, chk_ChiConNoNCC, chk_HienNCCDaNgung, btn_LamMoiNCC, btn_SuaNCC, btn_ThemMoiNCC];

        // 3. Thanh bộ lọc
        int fIdx = Array.FindIndex(filterRow, c => c.IsKeyboardFocusWithin);
        if (fIdx >= 0)
        {
            if (phim == Key.Up) { activeTab.Focus(); e.Handled = true; }
            else if (phim == Key.Down)
            {
                if (activeGrid.Items.Count > 0) FocusDataGridRow(activeGrid, Math.Max(0, activeGrid.SelectedIndex));
                e.Handled = true;
            }
            else if (phim is Key.Left or Key.Right)
            {
                if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                {
                    if (phim == Key.Left && tb.CaretIndex > 0) return;
                    if (phim == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                }
                Control? ke = TimControlHopLe(filterRow, fIdx, phim == Key.Left ? -1 : 1);
                if (ke is not null) { FocusControl(ke); e.Handled = true; }
            }
            else if (phim == Key.Enter && filterRow[fIdx] is ComboBox combo) { combo.IsDropDownOpen = true; e.Handled = true; }
            else if (phim == Key.Enter && filterRow[fIdx] is CheckBox chk) { chk.IsChecked = !(chk.IsChecked == true); e.Handled = true; }
            return;
        }

        // 4. Bảng danh sách
        if (activeGrid.IsKeyboardFocusWithin)
        {
            int cur = activeGrid.SelectedIndex;
            if (phim == Key.Up)
            {
                if (cur > 0) FocusDataGridRow(activeGrid, cur - 1);
                else FocusControl(filterRow[0]);
                e.Handled = true;
            }
            else if (phim == Key.Down && cur < activeGrid.Items.Count - 1)
            {
                FocusDataGridRow(activeGrid, cur + 1);
                e.Handled = true;
            }
            else if (phim == Key.Enter)
            {
                if (isTabKH && dg_KhachHang.SelectedItem is KhachHangRowVM khRow)
                    _ = MoPopupKhachHangAsync(khRow.Goc);
                else if (!isTabKH && dg_NhaCungCap.SelectedItem is NhaCungCapRowVM nccRow)
                    _ = MoPopupNhaCungCapAsync(nccRow.Goc);
                e.Handled = true;
            }
            return;
        }

        // Dự phòng: mất focus -> quay về Tab đang chọn
        if (phim is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            activeTab.Focus();
            e.Handled = true;
        }
    }

    private sealed class KhachHangRowVM
    {
        public KhachHangDto Goc { get; }
        public int MaKH => Goc.MaKH;
        public string MaHienThi => $"KH-{Goc.MaKH:D3}";
        public string TenKH => Goc.TenKH;
        public decimal DuNoPhaiThu => Goc.DuNoPhaiThu;
        public string SoDienThoaiHienThi => string.IsNullOrWhiteSpace(Goc.SoDienThoai) ? "—" : Goc.SoDienThoai;
        public string DiaChiHienThi => string.IsNullOrWhiteSpace(Goc.DiaChi) ? "—" : Goc.DiaChi;
        public Visibility HienThiMacDinh => Goc.LaMacDinh ? Visibility.Visible : Visibility.Collapsed;

        public string TenLoaiHienThi => Goc.LoaiKhachHang switch
        {
            CustomerTypes.DaiLy => "Đại lý",
            CustomerTypes.NhaHang => "Nhà hàng",
            _ => "Khách lẻ"
        };

        public string MauNenLoai => Goc.LoaiKhachHang switch
        {
            CustomerTypes.DaiLy => "#EFF6FF",
            CustomerTypes.NhaHang => "#F5F3FF",
            _ => "#F1F5F9"
        };

        public string MauChuLoai => Goc.LoaiKhachHang switch
        {
            CustomerTypes.DaiLy => "#0070F4",
            CustomerTypes.NhaHang => "#7C3AED",
            _ => "#475569"
        };

        public string MauDuNo => Goc.DuNoPhaiThu > 0m ? "#D97706" : "#64748B";
        public string TenTrangThai => Goc.TrangThai ? "Hoạt động" : "Ngưng HĐ";
        public string MauNenTrangThai => Goc.TrangThai ? "#DCFCE7" : "#FEE2E2";
        public string MauChuTrangThai => Goc.TrangThai ? "#15803D" : "#DC2626";

        public KhachHangRowVM(KhachHangDto goc) => Goc = goc;
    }

    private sealed class NhaCungCapRowVM
    {
        public NhaCungCapDto Goc { get; }
        public int MaNCC => Goc.MaNCC;
        public string MaHienThi => $"NCC-{Goc.MaNCC:D3}";
        public string TenNCC => Goc.TenNCC;
        public decimal DuNoPhaiTra => Goc.DuNoPhaiTra;
        public string SoDienThoaiHienThi => string.IsNullOrWhiteSpace(Goc.SoDienThoai) ? "—" : Goc.SoDienThoai;
        public string TaiKhoanHienThi =>
            string.IsNullOrWhiteSpace(Goc.NganHang) && string.IsNullOrWhiteSpace(Goc.SoTaiKhoan)
                ? "—"
                : $"{Goc.NganHang} • {Goc.SoTaiKhoan}".Trim(' ', '•');

        public string TenLoaiHienThi => Goc.LoaiNCC == "HoNuoi" ? "Hộ nuôi" : "Thương lái";
        public string MauNenLoai => Goc.LoaiNCC == "HoNuoi" ? "#F0FDF4" : "#ECFEFF";
        public string MauChuLoai => Goc.LoaiNCC == "HoNuoi" ? "#15803D" : "#0E7490";

        public string MauDuNo => Goc.DuNoPhaiTra > 0m ? "#DC2626" : "#64748B";
        public string TenTrangThai => Goc.TrangThai ? "Hoạt động" : "Ngưng HĐ";
        public string MauNenTrangThai => Goc.TrangThai ? "#DCFCE7" : "#FEE2E2";
        public string MauChuTrangThai => Goc.TrangThai ? "#15803D" : "#DC2626";

        public NhaCungCapRowVM(NhaCungCapDto goc) => Goc = goc;
    }
}
