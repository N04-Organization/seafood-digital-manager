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

    private void ApDungPhanQuyenHienThi() { }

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

    private void LocVaHienThiKhachHang()
    {
        string kw = (txt_TimKhachHang.Text ?? string.Empty).Trim();

        IEnumerable<KhachHangDto> q = _dsKhachHang;
        if (chk_HienKHDaNgung.IsChecked != true)
        {
            q = q.Where(x => x.TrangThai);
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

        IEnumerable<NhaCungCapDto> q = _dsNhaCungCap;
        if (chk_HienNCCDaNgung.IsChecked != true)
        {
            q = q.Where(x => x.TrangThai);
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

    private async void btn_LamMoiKH_Click(object sender, RoutedEventArgs e)
    {
        _dangDatLaiBoLoc = true;
        txt_TimKhachHang.Text = string.Empty;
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

    private void chk_ChiConNoKH_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded && !_dangDatLaiBoLoc) LocVaHienThiKhachHang();
    }

    private void chk_HienKHDaNgung_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded && !_dangDatLaiBoLoc) LocVaHienThiKhachHang();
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
            ? [txt_TimKhachHang, chk_ChiConNoKH, chk_HienKHDaNgung, btn_LamMoiKH, btn_SuaKH, btn_ThemMoiKH]
            : [txt_TimNCC, chk_ChiConNoNCC, chk_HienNCCDaNgung, btn_LamMoiNCC, btn_SuaNCC, btn_ThemMoiNCC];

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
