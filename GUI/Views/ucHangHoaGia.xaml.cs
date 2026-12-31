using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GUI.BLL;
using GUI.DTO;
using GUI.Services;
using GUI.Views.Popups;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class ucHangHoaGia : UserControl
{
    private List<NhomHangDTO> _dsNhomHang = new();
    private List<KhoBeDTO> _dsKhoBe = new();
    private List<MatHangDTO> _dsMatHang = new();
    private List<BangGiaNgayItemDTO> _dsBangGiaNgay = new();

    private string _vaiTroHienTai = SessionContext.VaiTro;
    private bool _dangNapBoLoc;
    private bool _dangDongBoGiaInline;
    private bool _dangTuCapNhat;
    private bool _dangTaiLai;
    private int _phienBanDaNap = -1;

    public ucHangHoaGia()
    {
        InitializeComponent();

        TaiDuLieuTuKhoChung();
        KhoiTaoBoLoc();
        LamMoiTatCaDuLieu();

        Loaded += ucHangHoaGia_Loaded;
        Unloaded += ucHangHoaGia_Unloaded;
        PreviewKeyDown += UcHangHoaGia_PreviewKeyDown;
    }

    private void UcHangHoaGia_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        Key phim = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            Key.DeadCharProcessed => e.DeadCharProcessedKey,
            _ => e.Key
        };

        if (phim == Key.F3)
        {
            if (tab_Chinh.SelectedItem == tab_MatHang)
                txt_TimMatHang.Focus();
            else if (tab_Chinh.SelectedItem == tab_BangGiaNgay)
                txt_TimBangGia.Focus();
            e.Handled = true;
            return;
        }

        ComboBox? openCombo = cbo_LocNhomHang.IsDropDownOpen ? cbo_LocNhomHang
                            : cbo_LocTrangThai.IsDropDownOpen ? cbo_LocTrangThai
                            : cbo_LocNhomBangGia.IsDropDownOpen ? cbo_LocNhomBangGia
                            : null;
        if (openCombo is not null)
        {
            if (phim is Key.Down or Key.Up && openCombo.Items.Count > 0)
            {
                int count = openCombo.Items.Count;
                int curItemIdx = Keyboard.FocusedElement is ComboBoxItem focusedItem
                    ? openCombo.ItemContainerGenerator.IndexFromContainer(focusedItem)
                    : Math.Max(0, openCombo.SelectedIndex);
                if (curItemIdx < 0) curItemIdx = Math.Max(0, openCombo.SelectedIndex);

                int nextIdx = phim == Key.Down
                    ? (curItemIdx + 1) % count
                    : (curItemIdx - 1 + count) % count;

                if (openCombo.ItemContainerGenerator.ContainerFromIndex(nextIdx) is ComboBoxItem nextItem)
                {
                    nextItem.BringIntoView();
                    nextItem.Focus();
                    e.Handled = true;
                }
            }
            else if (phim == Key.Enter)
            {
                if (Keyboard.FocusedElement is ComboBoxItem focusedItem)
                {
                    int idx = openCombo.ItemContainerGenerator.IndexFromContainer(focusedItem);
                    if (idx >= 0) openCombo.SelectedIndex = idx;
                }
                openCombo.IsDropDownOpen = false;
                e.Handled = true;
            }
            else if (phim is Key.Left or Key.Right)
            {
                Control[] row = openCombo == cbo_LocNhomBangGia
                    ? [txt_TimBangGia, cbo_LocNhomBangGia, txt_GhiChuBangGia, btn_DatLaiBangGia, btn_LuuBangGiaNgay]
                    : [txt_TimMatHang, cbo_LocNhomHang, cbo_LocTrangThai, btn_LamMoiLoc];
                int idx = Array.IndexOf(row, openCombo);
                int step = phim == Key.Left ? -1 : 1;
                Control? target = TimControlHopLe(row, idx, step);
                if (target is not null)
                {
                    openCombo.IsDropDownOpen = false;
                    Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () => FocusControl(target));
                    e.Handled = true;
                }
            }
            return;
        }

        if (Keyboard.FocusedElement is DependencyObject foc)
        {
            DependencyObject? cur = foc;
            while (cur is not null)
            {
                if (cur is ComboBox { IsDropDownOpen: true }
                    || (cur is ComboBoxItem cbi && ItemsControl.ItemsControlFromItemContainer(cbi) is ComboBox { IsDropDownOpen: true }))
                    return;
                cur = VisualTreeHelper.GetParent(cur);
            }
        }

        if (Keyboard.FocusedElement is TextBox activeInlineTb &&
            activeInlineTb != txt_TimMatHang &&
            activeInlineTb != txt_TimBangGia &&
            activeInlineTb != txt_GhiChuBangGia)
        {
            return;
        }

        if (phim is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter or Key.Delete))
            return;

        TabItem[] visibleTabs = new[] { tab_MatHang, tab_BangGiaNgay }
            .Where(t => t.Visibility == Visibility.Visible)
            .ToArray();
        int tabIdx = Array.FindIndex(visibleTabs, t => t.IsFocused);
        if (tabIdx >= 0)
        {
            if (phim == Key.Left && tabIdx > 0)
            {
                tab_Chinh.SelectedItem = visibleTabs[tabIdx - 1];
                visibleTabs[tabIdx - 1].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Right && tabIdx < visibleTabs.Length - 1)
            {
                tab_Chinh.SelectedItem = visibleTabs[tabIdx + 1];
                visibleTabs[tabIdx + 1].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Down)
            {
                FocusControl(tab_Chinh.SelectedItem == tab_MatHang ? txt_TimMatHang : txt_TimBangGia);
                e.Handled = true;
            }
            return;
        }

        if (tab_Chinh.SelectedItem == tab_MatHang)
        {
            Control[] actionBtns = [btn_ThemMatHang, btn_SuaMatHang, btn_KhoaMatHang, btn_KiemKeThanhLy, btn_QuanLyNhomHang, btn_XemLichSuGia, btn_TaiLaiMatHang];
            Control[] filterControls = [txt_TimMatHang, cbo_LocNhomHang, cbo_LocTrangThai, btn_LamMoiLoc];
            int filterIdx = Array.FindIndex(filterControls, c => c.IsKeyboardFocusWithin);
            if (filterIdx >= 0)
            {
                if (phim == Key.Up)
                {
                    tab_MatHang.Focus();
                    e.Handled = true;
                }
                else if (phim == Key.Down)
                {
                    Control? firstBtn = TimControlHopLe(actionBtns, -1, 1);
                    if (firstBtn is not null) firstBtn.Focus();
                    else if (dg_MatHang.Items.Count > 0) FocusDataGridRow(dg_MatHang, Math.Max(0, dg_MatHang.SelectedIndex));
                    e.Handled = true;
                }
                else if (phim == Key.Left && filterIdx > 0)
                {
                    filterControls[filterIdx - 1].Focus();
                    e.Handled = true;
                }
                else if (phim == Key.Right && filterIdx < filterControls.Length - 1)
                {
                    if (filterControls[filterIdx] is TextBox searchBox && searchBox.CaretIndex < searchBox.Text.Length)
                        return;
                    filterControls[filterIdx + 1].Focus();
                    e.Handled = true;
                }
                else if (phim == Key.Enter && filterControls[filterIdx] is ComboBox combo)
                {
                    combo.IsDropDownOpen = true;
                    e.Handled = true;
                }
                return;
            }

            int btnIdx = Array.FindIndex(actionBtns, b => b.IsFocused);
            if (btnIdx >= 0)
            {
                if (phim is Key.Left or Key.Right)
                {
                    Control? ke = TimControlHopLe(actionBtns, btnIdx, phim == Key.Left ? -1 : 1);
                    if (ke is not null)
                    {
                        ke.Focus();
                        e.Handled = true;
                    }
                }
                else if (phim == Key.Up)
                {
                    FocusControl(txt_TimMatHang);
                    e.Handled = true;
                }
                else if (phim == Key.Down && dg_MatHang.Items.Count > 0)
                {
                    FocusDataGridRow(dg_MatHang, Math.Max(0, dg_MatHang.SelectedIndex));
                    e.Handled = true;
                }
                return;
            }

            if (dg_MatHang.IsKeyboardFocusWithin)
            {
                int cur = dg_MatHang.SelectedIndex;
                int total = dg_MatHang.Items.Count;
                if (phim == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_MatHang, cur - 1);
                    else
                    {
                        Control? firstBtn = TimControlHopLe(actionBtns, -1, 1);
                        if (firstBtn is not null) firstBtn.Focus();
                        else FocusControl(txt_TimMatHang);
                    }
                    e.Handled = true;
                }
                else if (phim == Key.Down && cur < total - 1)
                {
                    FocusDataGridRow(dg_MatHang, cur + 1);
                    e.Handled = true;
                }
                else if (phim == Key.Enter && dg_MatHang.SelectedItem is MatHangDTO)
                {
                    if (_vaiTroHienTai == UserRoles.ChuSoHuu)
                        _ = MoPopupSuaMatHangAsync();
                    e.Handled = true;
                }
                else if (phim == Key.Delete && _vaiTroHienTai == UserRoles.ChuSoHuu && dg_MatHang.SelectedItem is MatHangDTO mhXoa)
                {
                    _ = XoaMatHangAsync(mhXoa);
                    e.Handled = true;
                }
                return;
            }
        }
        else if (tab_Chinh.SelectedItem == tab_BangGiaNgay)
        {
            Control[] toolbar = [txt_TimBangGia, cbo_LocNhomBangGia, txt_GhiChuBangGia, btn_DatLaiBangGia, btn_LuuBangGiaNgay];
            int tbIdx = Array.FindIndex(toolbar, c => c.IsKeyboardFocusWithin);
            if (tbIdx >= 0)
            {
                if (phim == Key.Up)
                {
                    tab_BangGiaNgay.Focus();
                    e.Handled = true;
                }
                else if (phim == Key.Down && dg_BangGiaNgay.Items.Count > 0)
                {
                    FocusDataGridRow(dg_BangGiaNgay, Math.Max(0, dg_BangGiaNgay.SelectedIndex));
                    e.Handled = true;
                }
                else if (phim is Key.Left or Key.Right)
                {
                    if (toolbar[tbIdx] is TextBox tb && !tb.IsReadOnly)
                    {
                        if (phim == Key.Left && tb.CaretIndex > 0) return;
                        if (phim == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                    }
                    Control? ke = TimControlHopLe(toolbar, tbIdx, phim == Key.Left ? -1 : 1);
                    if (ke is not null)
                    {
                        FocusControl(ke);
                        e.Handled = true;
                    }
                }
                else if (phim == Key.Enter && toolbar[tbIdx] is ComboBox combo)
                {
                    combo.IsDropDownOpen = true;
                    e.Handled = true;
                }
                return;
            }

            if (dg_BangGiaNgay.IsKeyboardFocusWithin)
            {
                int cur = dg_BangGiaNgay.SelectedIndex;
                int total = dg_BangGiaNgay.Items.Count;
                if (phim == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_BangGiaNgay, cur - 1);
                    else FocusControl(txt_TimBangGia);
                    e.Handled = true;
                }
                else if (phim == Key.Down && cur < total - 1)
                {
                    FocusDataGridRow(dg_BangGiaNgay, cur + 1);
                    e.Handled = true;
                }
                else if (phim == Key.Enter && dg_BangGiaNgay.SelectedItem is BangGiaNgayItemDTO dong)
                {
                    MatHangDTO? mh = _dsMatHang.FirstOrDefault(x => string.Equals(x.MaSKU, dong.MaSKU, StringComparison.OrdinalIgnoreCase));
                    if (mh is not null) _ = MoPopupLichSuGiaAsync(mh);
                    e.Handled = true;
                }
                return;
            }
        }

        if (phim is Key.Down or Key.Up or Key.Left or Key.Right)
        {
            if (tab_Chinh.SelectedItem is TabItem activeTab && activeTab.Visibility == Visibility.Visible)
                activeTab.Focus();
            else
                tab_MatHang.Focus();
            e.Handled = true;
        }
    }

    private static void FocusControl(Control ctrl)
    {
        ctrl.Focus();
        if (ctrl is TextBox tb)
            tb.CaretIndex = tb.Text.Length;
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
        {
            row.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next));
            row.Focus();
        }
        else
        {
            grid.Focus();
        }
    }

    private void ucHangHoaGia_Loaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
        KhoDuLieuChung.DuLieuThayDoi += KhoDuLieuChung_DuLieuThayDoi;

        if (_phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
        {
            LamMoiTatCaDuLieu();
        }

        Dispatcher.BeginInvoke(() =>
        {
            if (tab_Chinh.SelectedItem is TabItem activeTab && activeTab.Visibility == Visibility.Visible)
                activeTab.Focus();
            else
                tab_MatHang.Focus();
        });
    }

    private void ucHangHoaGia_Unloaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
    }

    private void KhoDuLieuChung_DuLieuThayDoi()
    {
        if (_dangTuCapNhat) return;
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(() =>
            {
                TaiDuLieuTuKhoChung();
                LamMoiTatCaDuLieu();
            });
            return;
        }
        TaiDuLieuTuKhoChung();
        LamMoiTatCaDuLieu();
    }

    private void TaiDuLieuTuKhoChung()
    {
        _dsNhomHang = KhoDuLieuChung.DsNhomHang;
        _dsKhoBe = KhoDuLieuChung.DsKhoBe;
        _dsMatHang = KhoDuLieuChung.DsMatHang;
    }

    private void KhoiTaoBoLoc()
    {
        _dangNapBoLoc = true;

        cbo_LocTrangThai.ItemsSource = new List<KeyValuePair<string, string>>
        {
            new("ALL", "Tất cả trạng thái"),
            new("DangBan", "Đang bán"),
            new("SapHetTon", "Sắp hết tồn kho"),
            new("ThanhLy", "Hàng ngộp / Thanh lý"),
            new("DaKhoa", "Đã khóa")
        };
        cbo_LocTrangThai.SelectedIndex = 0;

        NapLaiBoLocNhom();
        _dangNapBoLoc = false;
    }

    private void NapLaiBoLocNhom()
    {
        string? nhomDangChon = cbo_LocNhomHang.SelectedValue as string;
        string? nhomBangGiaDangChon = cbo_LocNhomBangGia.SelectedValue as string;

        List<NhomHangDTO> dsNhomLoc = new() { new NhomHangDTO { MaNhom = "ALL", TenNhom = "Tất cả nhóm hàng" } };
        dsNhomLoc.AddRange(_dsNhomHang);

        cbo_LocNhomHang.ItemsSource = dsNhomLoc;
        cbo_LocNhomHang.SelectedValue = dsNhomLoc.Any(x => x.MaNhom == nhomDangChon) ? nhomDangChon! : "ALL";

        cbo_LocNhomBangGia.ItemsSource = dsNhomLoc;
        cbo_LocNhomBangGia.SelectedValue = dsNhomLoc.Any(x => x.MaNhom == nhomBangGiaDangChon) ? nhomBangGiaDangChon! : "ALL";
    }

    private void LamMoiTatCaDuLieu()
    {
        TaiDuLieuTuKhoChung();
        HangHoaGiaBLL.DongBoThongKeNhomVaKhoBe(_dsNhomHang, _dsKhoBe, _dsMatHang);
        NapLaiBoLocNhom();

        ApDungLocMatHang();
        KhoiTaoBangGiaNgay();
        _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
    }

    private async Task DongBoLaiTuApiAsync()
    {
        _dangTuCapNhat = true;
        try
        {
            await KhoDuLieuChung.NapTuApiAsync();
        }
        finally
        {
            _dangTuCapNhat = false;
        }
        LamMoiTatCaDuLieu();
    }

    private void ApDungLocMatHang()
    {
        string? maNhom = cbo_LocNhomHang.SelectedValue as string;
        string? trangThai = cbo_LocTrangThai.SelectedValue as string;

        List<MatHangDTO> ketQua = HangHoaGiaBLL.LocMatHang(
            _dsMatHang,
            txt_TimMatHang.Text,
            maNhom,
            "ALL",
            trangThai);

        dg_MatHang.ItemsSource = ketQua;
        lbl_DemKetQuaLoc.Text = $"Đang hiển thị {ketQua.Count} / {_dsMatHang.Count} mặt hàng";
        bd_TrongMatHang.Visibility = ketQua.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void KhoiTaoBangGiaNgay()
    {
        bool chiXem = _vaiTroHienTai != UserRoles.ChuSoHuu;
        _dsBangGiaNgay = _dsMatHang
            .Where(m => m.DangKinhDoanh)
            .Select(m => new BangGiaNgayItemDTO
            {
                MaMH = m.MaMH,
                MaSKU = m.MaSKU,
                TenMH = m.TenMH,
                MaNhom = m.MaNhom,
                TenNhom = m.TenNhom,
                NguongKgGiaSi = m.NguongKgGiaSi,
                GiaNhapGanNhat = m.GiaNhapGanNhat,
                GiaBanLeCu = m.GiaBanLe,
                GiaBanLeMoi = m.GiaBanLe,
                GiaBanSiCu = m.GiaBanSi,
                GiaBanSiMoi = m.GiaBanSi,
                ChiXem = chiXem
            })
            .ToList();

        LocBangGiaNgay();
    }

    private void LocBangGiaNgay()
    {
        string tuKhoa = txt_TimBangGia.Text.Trim();
        string? maNhom = cbo_LocNhomBangGia.SelectedValue as string;

        IEnumerable<BangGiaNgayItemDTO> query = _dsBangGiaNgay;

        if (!string.IsNullOrWhiteSpace(maNhom) && maNhom != "ALL")
        {
            query = query.Where(x => string.Equals(x.MaNhom, maNhom, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            query = query.Where(x =>
                x.MaSKU.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                x.TenMH.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase));
        }

        dg_BangGiaNgay.ItemsSource = query.ToList();
        CapNhatTrangThaiBangGia();
    }

    private void CapNhatTrangThaiBangGia()
    {
        int soThayDoi = _dsBangGiaNgay.Count(x => x.DaThayDoi);
        int soBanLo = _dsBangGiaNgay.Count(x => x.BienLaiLePhanTram <= 0m);

        lbl_TrangThaiBangGia.Text = soThayDoi == 0
            ? $"Chưa có dòng giá nào thay đổi.{(soBanLo > 0 ? $" ({soBanLo} mặt hàng biên lãi ≤ 0%)" : string.Empty)}"
            : $"Có {soThayDoi} mặt hàng đã điều chỉnh giá chờ lưu.{(soBanLo > 0 ? $" Cảnh báo: {soBanLo} mặt hàng biên lãi ≤ 0%!" : string.Empty)}";

        lbl_TrangThaiBangGia.Foreground = soBanLo > 0
            ? (Brush)FindResource("DangerStrongBrush")
            : (soThayDoi > 0 ? (Brush)FindResource("PrimaryBlueBrush") : (Brush)FindResource("TextPrimaryBrush"));
    }

    public void ApDungPhanQuyen(string vaiTro)
    {
        _vaiTroHienTai = vaiTro;
        bool laChuSoHuu = vaiTro == UserRoles.ChuSoHuu;

        Visibility quyenSua = laChuSoHuu ? Visibility.Visible : Visibility.Collapsed;
        btn_ThemMatHang.Visibility = quyenSua;
        btn_SuaMatHang.Visibility = quyenSua;
        btn_KhoaMatHang.Visibility = quyenSua;
        btn_KiemKeThanhLy.Visibility = quyenSua;
        btn_QuanLyNhomHang.Visibility = quyenSua;
        btn_XemLichSuGia.Visibility = quyenSua;

        col_GiaNhap.Visibility = quyenSua;
        col_XoaMatHang.Visibility = quyenSua;
        tab_BangGiaNgay.Visibility = quyenSua;
        tab_MatHang.Header = laChuSoHuu ? "Danh mục Mặt hàng" : "Tra cứu giá bán & tồn kho";

        if (!laChuSoHuu && tab_Chinh.SelectedItem == tab_BangGiaNgay)
            tab_Chinh.SelectedItem = tab_MatHang;

        btn_LuuBangGiaNgay.IsEnabled = laChuSoHuu;
        btn_DatLaiBangGia.IsEnabled = laChuSoHuu;
        txt_GhiChuBangGia.IsReadOnly = !laChuSoHuu;

        foreach (BangGiaNgayItemDTO item in _dsBangGiaNgay)
        {
            item.ChiXem = !laChuSoHuu;
        }
    }

    private async void btn_TaiLaiMatHang_Click(object sender, RoutedEventArgs e)
    {
        if (_dangTaiLai) return;
        _dangTaiLai = true;
        btn_TaiLaiMatHang.IsEnabled = false;
        try
        {
            await DongBoLaiTuApiAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể tải lại danh mục", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangTaiLai = false;
            btn_TaiLaiMatHang.IsEnabled = true;
        }
    }

    private void BoLocMatHang_Changed(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimMH.Visibility = string.IsNullOrEmpty(txt_TimMatHang.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (!_dangNapBoLoc) ApDungLocMatHang();
    }

    private void BoLocMatHang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_dangNapBoLoc) ApDungLocMatHang();
    }

    private void btn_LamMoiLoc_Click(object sender, RoutedEventArgs e)
    {
        _dangNapBoLoc = true;
        txt_TimMatHang.Text = string.Empty;
        cbo_LocNhomHang.SelectedValue = "ALL";
        cbo_LocTrangThai.SelectedValue = "ALL";
        _dangNapBoLoc = false;
        ApDungLocMatHang();
    }

    private async void btn_ThemMatHang_Click(object sender, RoutedEventArgs e)
    {
        frmThemSuaMatHang popup = new(_dsNhomHang, _dsKhoBe, _dsMatHang)
        {
            Owner = Window.GetWindow(this)
        };

        if (popup.ShowDialog() != true || popup.MatHangKetQua is null) return;

        MatHangDTO moi = popup.MatHangKetQua;
        btn_ThemMatHang.IsEnabled = false;
        try
        {
            CreatedIdResponse created = await ApiClient.Instance.CreateProductAsync(new CreateMatHangRequest(
                moi.MaSKU, moi.TenMH, moi.MaNhomId, moi.MaBeId,
                moi.NguongTonToiThieu, moi.GiaNhapGanNhat, moi.GiaBanSi, moi.GiaBanLe));

            if (moi.SoLuongTon > 0m)
            {
                decimal giaVonKhoiTao = moi.GiaNhapGanNhat > 0m ? moi.GiaNhapGanNhat : moi.GiaBanSi;
                await ApiClient.Instance.AdjustStockAsync(new DieuChinhTonRequest(
                    "TonDauKy",
                    $"Nhập tồn đầu kỳ khi tạo SKU {moi.MaSKU}",
                    [new DieuChinhTonItemRequest(created.Id, moi.SoLuongTon, giaVonKhoiTao)]));
            }

            await DongBoLaiTuApiAsync();
            MessageBox.Show($"Đã thêm mặt hàng {moi.MaSKU} thành công!", "Thành công", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể thêm mặt hàng", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_ThemMatHang.IsEnabled = true;
        }
    }

    private async void btn_SuaMatHang_Click(object sender, RoutedEventArgs e)
        => await MoPopupSuaMatHangAsync();

    private async void dg_MatHang_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vaiTroHienTai == UserRoles.ChuSoHuu)
            await MoPopupSuaMatHangAsync();
    }

    private async Task MoPopupSuaMatHangAsync()
    {
        if (_vaiTroHienTai != UserRoles.ChuSoHuu) return;

        if (dg_MatHang.SelectedItem is not MatHangDTO dangChon)
        {
            MessageBox.Show("Vui lòng chọn một mặt hàng trong danh sách để chỉnh sửa.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        frmThemSuaMatHang popup = new(_dsNhomHang, _dsKhoBe, _dsMatHang, dangChon)
        {
            Owner = Window.GetWindow(this)
        };

        if (popup.ShowDialog() != true || popup.MatHangKetQua is null) return;

        MatHangDTO moi = popup.MatHangKetQua;
        try
        {
            await ApiClient.Instance.UpdateProductAsync(dangChon.MaMH, new UpdateMatHangRequest(
                moi.MaSKU, moi.TenMH, moi.MaNhomId, moi.MaBeId, moi.NguongTonToiThieu, dangChon.DangKinhDoanh));

            if (dangChon.GiaNhapGanNhat != moi.GiaNhapGanNhat
                || dangChon.GiaBanLe != moi.GiaBanLe
                || dangChon.GiaBanSi != moi.GiaBanSi)
            {
                await ApiClient.Instance.UpdatePriceAsync(dangChon.MaMH, new UpdatePriceRequest(
                    moi.GiaNhapGanNhat, moi.GiaBanSi, moi.GiaBanLe));
            }

            await DongBoLaiTuApiAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể cập nhật mặt hàng", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void btn_QuanLyNhomHang_Click(object sender, RoutedEventArgs e)
    {
        if (_vaiTroHienTai != UserRoles.ChuSoHuu) return;
        winQuanLyNhomHang popup = new() { Owner = Window.GetWindow(this) };
        popup.ShowDialog();
        if (popup.DaThayDoi)
        {
            LamMoiTatCaDuLieu();
        }
    }

    private void btn_KiemKeThanhLy_Click(object sender, RoutedEventArgs e)
    {
        if (_vaiTroHienTai != UserRoles.ChuSoHuu) return;
        int? maMH = (dg_MatHang.SelectedItem as MatHangDTO)?.MaMH;
        winKiemKeThanhLy popup = new(maMH) { Owner = Window.GetWindow(this) };
        popup.ShowDialog();
        if (popup.DaThayDoi)
        {
            LamMoiTatCaDuLieu();
        }
    }

    private async void btn_XoaMatHang_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: MatHangDTO mh })
        {
            dg_MatHang.SelectedItem = mh;
            e.Handled = true;
            await XoaMatHangAsync(mh);
        }
    }

    private async Task XoaMatHangAsync(MatHangDTO dangChon)
    {
        if (_vaiTroHienTai != UserRoles.ChuSoHuu)
        {
            MessageBox.Show("Chỉ Chủ sở hữu mới có quyền ngừng bán hoặc xóa mặt hàng.", "Phân quyền", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (dangChon.DangKinhDoanh)
        {
            MessageBoxResult xacNhan = MessageBox.Show(
                $"Bạn muốn ngừng kinh doanh mặt hàng \"{dangChon.TenMH}\" ({dangChon.MaSKU})?\n\nLưu ý: Hệ thống bảo toàn lịch sử sổ cái nên sẽ chuyển sang trạng thái Đã khóa và ẩn khỏi màn Bán hàng & Thu mua. Bạn có thể mở bán lại bất kỳ lúc nào.",
                "Xác nhận ngừng kinh doanh",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (xacNhan != MessageBoxResult.Yes) return;

            await DoiTrangThaiMatHangAsync(dangChon, false);
        }
        else
        {
            MessageBoxResult moLai = MessageBox.Show(
                $"Mặt hàng \"{dangChon.TenMH}\" ({dangChon.MaSKU}) hiện đã ngừng kinh doanh (Đã khóa).\n\nBạn có muốn MỞ BÁN LẠI mặt hàng này không?",
                "Mặt hàng đang ngừng kinh doanh",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (moLai == MessageBoxResult.Yes)
            {
                await DoiTrangThaiMatHangAsync(dangChon, true);
            }
        }
    }

    private async void btn_KhoaMatHang_Click(object sender, RoutedEventArgs e)
    {
        if (dg_MatHang.SelectedItem is not MatHangDTO dangChon)
        {
            MessageBox.Show("Vui lòng chọn một mặt hàng để khóa hoặc mở bán.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string hanhDong = dangChon.DangKinhDoanh ? "khóa (ngừng bán)" : "mở bán lại";
        if (MessageBox.Show($"Bạn muốn {hanhDong} mặt hàng {dangChon.TenMH} ({dangChon.MaSKU})?", "Xác nhận", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        await DoiTrangThaiMatHangAsync(dangChon, !dangChon.DangKinhDoanh);
    }

    private async Task DoiTrangThaiMatHangAsync(MatHangDTO dangChon, bool trangThaiMoi)
    {
        try
        {
            await ApiClient.Instance.UpdateProductAsync(dangChon.MaMH, new UpdateMatHangRequest(
                dangChon.MaSKU, dangChon.TenMH, dangChon.MaNhomId, dangChon.MaBeId,
                dangChon.NguongTonToiThieu, trangThaiMoi));
            await DongBoLaiTuApiAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể đổi trạng thái mặt hàng", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void btn_XemLichSuGia_Click(object sender, RoutedEventArgs e)
    {
        if (dg_MatHang.SelectedItem is not MatHangDTO dangChon)
        {
            MessageBox.Show("Vui lòng chọn một mặt hàng để xem lịch sử giá.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        await MoPopupLichSuGiaAsync(dangChon);
    }

    private async void btn_LichSuDongBangGia_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: BangGiaNgayItemDTO item })
        {
            MatHangDTO? mh = _dsMatHang.FirstOrDefault(x => x.MaMH == item.MaMH);
            if (mh is not null) await MoPopupLichSuGiaAsync(mh);
        }
    }

    private async Task MoPopupLichSuGiaAsync(MatHangDTO mh)
    {
        try
        {
            List<LichSuBangGiaDto> apiRows = await ApiClient.Instance.GetPriceHistoryAsync(mh.MaMH);
            List<LichSuGiaDTO> dsLichSu = HangHoaGiaBLL.ChuyenDoiLichSuGia(mh.MaSKU, apiRows);
            frmLichSuGia popup = new(mh, dsLichSu) { Owner = Window.GetWindow(this) };
            popup.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể tải lịch sử giá", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void BoLocBangGia_Changed(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimBangGia.Visibility = string.IsNullOrEmpty(txt_TimBangGia.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (!_dangNapBoLoc) LocBangGiaNgay();
    }

    private void cbo_LocNhomBangGia_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_dangNapBoLoc) LocBangGiaNgay();
    }

    private void txt_GhiChuBangGia_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderGhiChuGia.Visibility = string.IsNullOrEmpty(txt_GhiChuBangGia.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void txt_GiaLeInline_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_dangDongBoGiaInline || sender is not TextBox { Tag: BangGiaNgayItemDTO item } tb) return;
        if (TryParseTienSoNguyen(tb.Text, out decimal giaMoi))
        {
            item.GiaBanLeMoi = giaMoi;
            CapNhatTrangThaiBangGia();
        }
    }

    private void txt_GiaLeInline_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox { Tag: BangGiaNgayItemDTO item } tb) return;
        if (TryParseTienSoNguyen(tb.Text, out decimal giaMoi) && giaMoi > 0m)
            item.GiaBanLeMoi = giaMoi;

        _dangDongBoGiaInline = true;
        tb.Text = item.GiaBanLeMoi.ToString("0", CultureInfo.InvariantCulture);
        _dangDongBoGiaInline = false;
        CapNhatTrangThaiBangGia();
    }

    private void txt_GiaSiInline_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_dangDongBoGiaInline || sender is not TextBox { Tag: BangGiaNgayItemDTO item } tb) return;
        if (TryParseTienSoNguyen(tb.Text, out decimal giaMoi))
        {
            item.GiaBanSiMoi = giaMoi;
            CapNhatTrangThaiBangGia();
        }
    }

    private void txt_GiaSiInline_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox { Tag: BangGiaNgayItemDTO item } tb) return;
        if (TryParseTienSoNguyen(tb.Text, out decimal giaMoi) && giaMoi > 0m)
            item.GiaBanSiMoi = giaMoi;

        _dangDongBoGiaInline = true;
        tb.Text = item.GiaBanSiMoi.ToString("0", CultureInfo.InvariantCulture);
        _dangDongBoGiaInline = false;
        CapNhatTrangThaiBangGia();
    }

    private static bool TryParseTienSoNguyen(string? text, out decimal giaTri)
    {
        giaTri = 0m;
        if (string.IsNullOrWhiteSpace(text)) return false;
        string clean = new(text.Where(char.IsDigit).ToArray());
        return decimal.TryParse(clean, NumberStyles.Integer, CultureInfo.InvariantCulture, out giaTri);
    }

    private void btn_DatLaiBangGia_Click(object sender, RoutedEventArgs e) => KhoiTaoBangGiaNgay();

    private async void btn_LuuBangGiaNgay_Click(object sender, RoutedEventArgs e)
    {
        List<BangGiaNgayItemDTO> dongThayDoi = _dsBangGiaNgay.Where(x => x.DaThayDoi).ToList();
        if (dongThayDoi.Count == 0)
        {
            MessageBox.Show("Chưa có mặt hàng nào được thay đổi giá.", "Bảng giá ngày", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (dongThayDoi.Any(x => x.GiaBanLeMoi <= 0m || x.GiaBanSiMoi <= 0m))
        {
            MessageBox.Show("Giá bán lẻ và giá bán sỉ phải lớn hơn 0 VNĐ.", "Kiểm tra bảng giá", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        List<BangGiaNgayItemDTO> dongBanLo = dongThayDoi.Where(x => x.BienLaiLePhanTram <= 0m).ToList();
        if (dongBanLo.Count > 0)
        {
            string dsTen = string.Join(", ", dongBanLo.Select(x => x.MaSKU));
            if (MessageBox.Show($"Các mặt hàng sau đang có biên lãi bán lẻ ≤ 0% ({dsTen}). Bạn có chắc muốn áp dụng bảng giá ngày?", "Cảnh báo bán lỗ", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
        }

        btn_LuuBangGiaNgay.IsEnabled = false;
        try
        {
            foreach (BangGiaNgayItemDTO item in dongThayDoi)
            {
                await ApiClient.Instance.UpdatePriceAsync(item.MaMH, new UpdatePriceRequest(
                    item.GiaNhapGanNhat, item.GiaBanSiMoi, item.GiaBanLeMoi));
            }

            txt_GhiChuBangGia.Text = string.Empty;
            await DongBoLaiTuApiAsync();
            MessageBox.Show($"Đã lưu bảng giá ngày cho {dongThayDoi.Count} mặt hàng và ghi nhận vào Lịch sử bảng giá.", "Thành công", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lưu bảng giá", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_LuuBangGiaNgay.IsEnabled = _vaiTroHienTai == UserRoles.ChuSoHuu;
        }
    }
}
