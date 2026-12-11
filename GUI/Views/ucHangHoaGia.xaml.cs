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
    private int _phienBanDaNap = -1;

    public ucHangHoaGia()
    {
        InitializeComponent();

        TaiDuLieuMock();
        KhoiTaoBoLoc();
        LamMoiTatCaDuLieu(phatSuKien: false);

        Loaded += ucHangHoaGia_Loaded;
        Unloaded += ucHangHoaGia_Unloaded;
        PreviewKeyDown += UcHangHoaGia_PreviewKeyDown;
    }

    private void UcHangHoaGia_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // F3: nhảy nhanh vào ô tìm kiếm của Tab đang mở
        if (e.Key == Key.F3)
        {
            if (tab_Chinh.SelectedItem == tab_MatHang)
                txt_TimMatHang.Focus();
            else if (tab_Chinh.SelectedItem == tab_BangGiaNgay)
                txt_TimBangGia.Focus();
            e.Handled = true;
            return;
        }

        // Khi bất kỳ ComboBox lọc / phân loại nào trên 3 Tab đang xổ danh sách:
        // - Phím ↑/↓ chọn dòng bên trong (xoay vòng đầu <-> cuối liên tục)
        // - Phím Enter chốt chọn và đóng danh sách
        // - Phím ←/→ tự đóng danh sách và nhảy thẳng sang ô bên trái / phải
        ComboBox? openCombo = cbo_LocNhomHang.IsDropDownOpen ? cbo_LocNhomHang
                            : cbo_LocKhoBe.IsDropDownOpen ? cbo_LocKhoBe
                            : cbo_LocTrangThai.IsDropDownOpen ? cbo_LocTrangThai
                            : cbo_LocNhomBangGia.IsDropDownOpen ? cbo_LocNhomBangGia
                            : cbo_LoaiKhoBe.IsDropDownOpen ? cbo_LoaiKhoBe
                            : null;
        if (openCombo is not null)
        {
            if (e.Key is Key.Down or Key.Up && openCombo.Items.Count > 0)
            {
                int count = openCombo.Items.Count;
                int curItemIdx = Keyboard.FocusedElement is ComboBoxItem focusedItem
                    ? openCombo.ItemContainerGenerator.IndexFromContainer(focusedItem)
                    : Math.Max(0, openCombo.SelectedIndex);
                if (curItemIdx < 0) curItemIdx = Math.Max(0, openCombo.SelectedIndex);

                int nextIdx = e.Key == Key.Down
                    ? (curItemIdx + 1) % count
                    : (curItemIdx - 1 + count) % count;

                if (openCombo.ItemContainerGenerator.ContainerFromIndex(nextIdx) is ComboBoxItem nextItem)
                {
                    nextItem.BringIntoView();
                    nextItem.Focus();
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Enter)
            {
                if (Keyboard.FocusedElement is ComboBoxItem focusedItem)
                {
                    int idx = openCombo.ItemContainerGenerator.IndexFromContainer(focusedItem);
                    if (idx >= 0) openCombo.SelectedIndex = idx;
                }
                openCombo.IsDropDownOpen = false;
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                Control[] row = openCombo == cbo_LocNhomBangGia
                    ? [txt_TimBangGia, cbo_LocNhomBangGia, txt_GhiChuBangGia, btn_DatLaiBangGia, btn_LuuBangGiaNgay]
                    : openCombo == cbo_LoaiKhoBe
                        ? [txt_MaNhom, txt_TenNhom, txt_NguongKgGiaSi, txt_MaKhoBe, txt_TenKhoBe, cbo_LoaiKhoBe, txt_SucChuaKg]
                        : [txt_TimMatHang, cbo_LocNhomHang, cbo_LocKhoBe, cbo_LocTrangThai, btn_LamMoiLoc];
                int idx = Array.IndexOf(row, openCombo);
                int step = e.Key == Key.Left ? -1 : 1;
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

        // Các TextBox nhập giá inline trong bảng dg_BangGiaNgay: không cướp phím mũi tên khi đang gõ số
        if (Keyboard.FocusedElement is TextBox activeInlineTb &&
            activeInlineTb != txt_TimMatHang &&
            activeInlineTb != txt_TimBangGia &&
            activeInlineTb != txt_GhiChuBangGia &&
            activeInlineTb != txt_MaNhom &&
            activeInlineTb != txt_TenNhom &&
            activeInlineTb != txt_NguongKgGiaSi &&
            activeInlineTb != txt_MaKhoBe &&
            activeInlineTb != txt_TenKhoBe &&
            activeInlineTb != txt_SucChuaKg)
        {
            return;
        }

        if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter or Key.Delete))
            return;

        // 1. Di chuyển giữa các Tab chức năng
        TabItem[] tabs = new[] { tab_MatHang, tab_BangGiaNgay, tab_NhomKho, tab_KiemKeTheKho }
            .Where(t => t.Visibility == Visibility.Visible)
            .ToArray();
        int tabIdx = Array.FindIndex(tabs, t => t.IsFocused);
        if (tabIdx >= 0)
        {
            if (e.Key == Key.Left && tabIdx > 0)
            {
                tab_Chinh.SelectedItem = tabs[tabIdx - 1];
                tabs[tabIdx - 1].Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Right && tabIdx < tabs.Length - 1)
            {
                tab_Chinh.SelectedItem = tabs[tabIdx + 1];
                tabs[tabIdx + 1].Focus();
                if (tabs[tabIdx + 1] == tab_KiemKeTheKho) _ = TaiTheKhoAsync();
                e.Handled = true;
            }
            else if (e.Key == Key.Down)
            {
                if (tab_Chinh.SelectedItem == tab_MatHang)
                    FocusControl(txt_TimMatHang);
                else if (tab_Chinh.SelectedItem == tab_BangGiaNgay)
                    FocusControl(txt_TimBangGia);
                else if (tab_Chinh.SelectedItem == tab_NhomKho)
                    FocusControl(txt_MaNhom);
                else if (tab_Chinh.SelectedItem == tab_KiemKeTheKho)
                    FocusControl(txt_SoKgBienDong);
                e.Handled = true;
            }
            return;
        }

        // 2. Điều hướng trong Tab 1 (Danh mục Mặt hàng)
        if (tab_Chinh.SelectedItem == tab_MatHang)
        {
            // Hàng 1: Thanh tìm kiếm & bộ lọc (Tìm theo mã/tên -> Nhóm hàng -> Kho/bể -> Trạng thái -> Đặt lại lọc)
            Control[] filterControls = [txt_TimMatHang, cbo_LocNhomHang, cbo_LocKhoBe, cbo_LocTrangThai, btn_LamMoiLoc];
            int filterIdx = Array.FindIndex(filterControls, c => c.IsKeyboardFocusWithin);
            if (filterIdx >= 0)
            {
                if (e.Key == Key.Up)
                {
                    tab_MatHang.Focus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Down)
                {
                    btn_ThemMatHang.Focus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Left && filterIdx > 0)
                {
                    filterControls[filterIdx - 1].Focus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Right && filterIdx < filterControls.Length - 1)
                {
                    // Trong ô tìm kiếm: chỉ nhảy sang ô lọc bên phải khi con trỏ ở cuối chữ (hoặc ô trống)
                    if (filterControls[filterIdx] is TextBox searchBox && searchBox.CaretIndex < searchBox.Text.Length)
                        return;

                    filterControls[filterIdx + 1].Focus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter && filterControls[filterIdx] is ComboBox combo)
                {
                    combo.IsDropDownOpen = true;
                    e.Handled = true;
                }
                return;
            }

            // Hàng 2: Các nút thao tác CRUD
            Button[] crudBtns = [btn_ThemMatHang, btn_SuaMatHang, btn_KhoaMatHang, btn_XemLichSuGia];
            int btnIdx = Array.FindIndex(crudBtns, b => b.IsFocused);
            if (btnIdx >= 0)
            {
                if (e.Key == Key.Left && btnIdx > 0)
                {
                    crudBtns[btnIdx - 1].Focus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Right && btnIdx < crudBtns.Length - 1)
                {
                    crudBtns[btnIdx + 1].Focus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Up)
                {
                    txt_TimMatHang.Focus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Down && dg_MatHang.Items.Count > 0)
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
                if (e.Key == Key.Up)
                {
                    if (cur > 0)
                        FocusDataGridRow(dg_MatHang, cur - 1);
                    else if (btn_ThemMatHang.Visibility == Visibility.Visible)
                        btn_ThemMatHang.Focus();
                    else
                        btn_XemLichSuGia.Focus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Down && cur < total - 1)
                {
                    FocusDataGridRow(dg_MatHang, cur + 1);
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter && dg_MatHang.SelectedItem is MatHangDTO)
                {
                    if (_vaiTroHienTai == UserRoles.ChuSoHuu)
                        btn_SuaMatHang_Click(btn_SuaMatHang, new RoutedEventArgs());
                    e.Handled = true;
                }
                else if (e.Key == Key.Delete && _vaiTroHienTai == UserRoles.ChuSoHuu && dg_MatHang.SelectedItem is MatHangDTO mhXoa)
                {
                    XoaMatHang(mhXoa);
                    e.Handled = true;
                }
                return;
            }
        }
        // 3. Điều hướng trong Tab 2 (Bảng giá ngày & Biên lãi)
        else if (tab_Chinh.SelectedItem == tab_BangGiaNgay)
        {
            Control[] toolbar = [txt_TimBangGia, cbo_LocNhomBangGia, txt_GhiChuBangGia, btn_DatLaiBangGia, btn_LuuBangGiaNgay];
            int tbIdx = Array.FindIndex(toolbar, c => c.IsKeyboardFocusWithin);
            if (tbIdx >= 0)
            {
                if (e.Key == Key.Up)
                {
                    tab_BangGiaNgay.Focus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Down && dg_BangGiaNgay.Items.Count > 0)
                {
                    FocusDataGridRow(dg_BangGiaNgay, Math.Max(0, dg_BangGiaNgay.SelectedIndex));
                    e.Handled = true;
                }
                else if (e.Key is Key.Left or Key.Right)
                {
                    if (toolbar[tbIdx] is TextBox tb && !tb.IsReadOnly)
                    {
                        if (e.Key == Key.Left && tb.CaretIndex > 0) return;
                        if (e.Key == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                    }
                    Control? ke = TimControlHopLe(toolbar, tbIdx, e.Key == Key.Left ? -1 : 1);
                    if (ke is not null)
                    {
                        FocusControl(ke);
                        e.Handled = true;
                    }
                }
                else if (e.Key == Key.Enter && toolbar[tbIdx] is ComboBox combo)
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
                if (e.Key == Key.Up)
                {
                    if (cur > 0)
                        FocusDataGridRow(dg_BangGiaNgay, cur - 1);
                    else
                        FocusControl(txt_TimBangGia);
                    e.Handled = true;
                }
                else if (e.Key == Key.Down && cur < total - 1)
                {
                    FocusDataGridRow(dg_BangGiaNgay, cur + 1);
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter && dg_BangGiaNgay.SelectedItem is BangGiaNgayItemDTO dong)
                {
                    MatHangDTO? mh = _dsMatHang.FirstOrDefault(x => string.Equals(x.MaSKU, dong.MaSKU, StringComparison.OrdinalIgnoreCase));
                    if (mh is not null) MoPopupLichSuGia(mh);
                    e.Handled = true;
                }
                return;
            }
        }
        // 4. Điều hướng trong Tab 3 (Nhóm hàng & Kho bể)
        else if (tab_Chinh.SelectedItem == tab_NhomKho)
        {
            Control[] inputRow = [txt_MaNhom, txt_TenNhom, txt_NguongKgGiaSi, txt_MaKhoBe, txt_TenKhoBe, cbo_LoaiKhoBe, txt_SucChuaKg];
            int inIdx = Array.FindIndex(inputRow, c => c.IsKeyboardFocusWithin);
            if (inIdx >= 0)
            {
                bool benTrai = inIdx <= 2;
                if (e.Key == Key.Up)
                {
                    tab_NhomKho.Focus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Down)
                {
                    if (benTrai)
                    {
                        if (btn_ThemNhomHang.IsEnabled) btn_ThemNhomHang.Focus();
                        else if (dg_NhomHang.Items.Count > 0) FocusDataGridRow(dg_NhomHang, Math.Max(0, dg_NhomHang.SelectedIndex));
                    }
                    else
                    {
                        if (btn_ThemKhoBe.IsEnabled) btn_ThemKhoBe.Focus();
                        else if (dg_KhoBe.Items.Count > 0) FocusDataGridRow(dg_KhoBe, Math.Max(0, dg_KhoBe.SelectedIndex));
                    }
                    e.Handled = true;
                }
                else if (e.Key is Key.Left or Key.Right)
                {
                    if (inputRow[inIdx] is TextBox tb && !tb.IsReadOnly)
                    {
                        if (e.Key == Key.Left && tb.CaretIndex > 0) return;
                        if (e.Key == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                    }
                    Control? ke = TimControlHopLe(inputRow, inIdx, e.Key == Key.Left ? -1 : 1);
                    if (ke is not null)
                    {
                        FocusControl(ke);
                        e.Handled = true;
                    }
                }
                else if (e.Key == Key.Enter && inputRow[inIdx] is ComboBox combo)
                {
                    combo.IsDropDownOpen = true;
                    e.Handled = true;
                }
                return;
            }

            Button[] btnRow = [btn_ThemNhomHang, btn_LuuNhomHang, btn_ThemKhoBe, btn_LuuKhoBe];
            int bIdx = Array.FindIndex(btnRow, b => b.IsFocused);
            if (bIdx >= 0)
            {
                bool benTrai = bIdx <= 1;
                if (e.Key == Key.Up)
                {
                    FocusControl(benTrai ? txt_MaNhom : txt_MaKhoBe);
                    e.Handled = true;
                }
                else if (e.Key == Key.Down)
                {
                    if (benTrai && dg_NhomHang.Items.Count > 0)
                        FocusDataGridRow(dg_NhomHang, Math.Max(0, dg_NhomHang.SelectedIndex));
                    else if (!benTrai && dg_KhoBe.Items.Count > 0)
                        FocusDataGridRow(dg_KhoBe, Math.Max(0, dg_KhoBe.SelectedIndex));
                    e.Handled = true;
                }
                else if (e.Key is Key.Left or Key.Right)
                {
                    Control? ke = TimControlHopLe(btnRow, bIdx, e.Key == Key.Left ? -1 : 1);
                    if (ke is not null)
                    {
                        ke.Focus();
                        e.Handled = true;
                    }
                }
                return;
            }

            if (dg_NhomHang.IsKeyboardFocusWithin)
            {
                int cur = dg_NhomHang.SelectedIndex;
                if (e.Key == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_NhomHang, cur - 1);
                    else if (btn_ThemNhomHang.IsEnabled) btn_ThemNhomHang.Focus();
                    else FocusControl(txt_MaNhom);
                    e.Handled = true;
                }
                else if (e.Key == Key.Down && cur < dg_NhomHang.Items.Count - 1)
                {
                    FocusDataGridRow(dg_NhomHang, cur + 1);
                    e.Handled = true;
                }
                else if (e.Key == Key.Right && dg_KhoBe.Items.Count > 0)
                {
                    FocusDataGridRow(dg_KhoBe, Math.Max(0, dg_KhoBe.SelectedIndex));
                    e.Handled = true;
                }
                return;
            }
            if (dg_KhoBe.IsKeyboardFocusWithin)
            {
                int cur = dg_KhoBe.SelectedIndex;
                if (e.Key == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_KhoBe, cur - 1);
                    else if (btn_ThemKhoBe.IsEnabled) btn_ThemKhoBe.Focus();
                    else FocusControl(txt_MaKhoBe);
                    e.Handled = true;
                }
                else if (e.Key == Key.Down && cur < dg_KhoBe.Items.Count - 1)
                {
                    FocusDataGridRow(dg_KhoBe, cur + 1);
                    e.Handled = true;
                }
                else if (e.Key == Key.Left && dg_NhomHang.Items.Count > 0)
                {
                    FocusDataGridRow(dg_NhomHang, Math.Max(0, dg_NhomHang.SelectedIndex));
                    e.Handled = true;
                }
                return;
            }
        }

        // Chưa focus vào đâu mà bấm phím mũi tên -> đứng ngay tại Tab đang chọn
        if (e.Key is Key.Down or Key.Up or Key.Left or Key.Right)
        {
            if (tab_Chinh.SelectedItem is TabItem activeTab)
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
        grid.UpdateLayout();
        if (grid.ItemContainerGenerator.ContainerFromIndex(index) is DataGridRow row)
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
            LamMoiTatCaDuLieu(phatSuKien: false);
        }

        Dispatcher.BeginInvoke(() =>
        {
            if (tab_Chinh.SelectedItem is TabItem activeTab)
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

    private void TaiDuLieuMock() => TaiDuLieuTuKhoChung();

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
            new("ALL", "Đang kinh doanh"),
            new("DangBan", "Hàng tươi sống"),
            new("SapHetTon", "Sắp hết tồn bể"),
            new("ThanhLy", "Hàng ngộp / Thanh lý"),
            new("DaKhoa", "Đã xóa / Đã khóa")
        };
        cbo_LocTrangThai.SelectedIndex = 0;

        cbo_LoaiKhoBe.ItemsSource = new List<string>
        {
            "Bể nước mặn",
            "Bể nước ngọt",
            "Kho lạnh / Đá vảy"
        };
        cbo_LoaiKhoBe.SelectedIndex = 0;

        NapLaiBoLocNhomVaKho();
        _dangNapBoLoc = false;
    }

    private void NapLaiBoLocNhomVaKho()
    {
        string? nhomDangChon = cbo_LocNhomHang.SelectedValue as string;
        string? khoDangChon = cbo_LocKhoBe.SelectedValue as string;
        string? nhomBangGiaDangChon = cbo_LocNhomBangGia.SelectedValue as string;

        List<NhomHangDTO> dsNhomLoc = new() { new NhomHangDTO { MaNhom = "ALL", TenNhom = "Tất cả nhóm hàng" } };
        dsNhomLoc.AddRange(_dsNhomHang);

        cbo_LocNhomHang.ItemsSource = dsNhomLoc;
        cbo_LocNhomHang.SelectedValue = dsNhomLoc.Any(x => x.MaNhom == nhomDangChon) ? nhomDangChon! : "ALL";

        cbo_LocNhomBangGia.ItemsSource = dsNhomLoc;
        cbo_LocNhomBangGia.SelectedValue = dsNhomLoc.Any(x => x.MaNhom == nhomBangGiaDangChon) ? nhomBangGiaDangChon! : "ALL";

        List<KhoBeDTO> dsKhoLoc = new() { new KhoBeDTO { MaKhoBe = "ALL", TenKhoBe = "Tất cả kho / bể" } };
        dsKhoLoc.AddRange(_dsKhoBe);

        cbo_LocKhoBe.ItemsSource = dsKhoLoc;
        cbo_LocKhoBe.SelectedValue = dsKhoLoc.Any(x => x.MaKhoBe == khoDangChon) ? khoDangChon! : "ALL";
    }

    private void LamMoiTatCaDuLieu(bool phatSuKien = false)
    {
        TaiDuLieuTuKhoChung();
        HangHoaGiaBLL.DongBoThongKeNhomVaKhoBe(_dsNhomHang, _dsKhoBe, _dsMatHang);
        NapLaiBoLocNhomVaKho();

        dg_NhomHang.ItemsSource = null;
        dg_NhomHang.ItemsSource = _dsNhomHang;

        dg_KhoBe.ItemsSource = null;
        dg_KhoBe.ItemsSource = _dsKhoBe;

        ApDungLocMatHang();
        KhoiTaoBangGiaNgay();
        NapDanhSachKiemKeVaThanhLy();
        CapNhatKpiTongQuan();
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

    private void CapNhatKpiTongQuan()
    {
        int tongDangBan = _dsMatHang.Count(m => m.DangKinhDoanh);
        int sapHetTon = _dsMatHang.Count(m => m.LaCanhBaoTon);

        lbl_KpiTongSKU.Text = $"{tongDangBan} mặt hàng đang bán";
        lbl_KpiCanhBaoTon.Text = $"{sapHetTon} sắp hết bể";
        lbl_KpiNhomKho.Text = $"{_dsNhomHang.Count} nhóm • {_dsKhoBe.Count} kho bể";
    }

    private void ApDungLocMatHang()
    {
        string? maNhom = cbo_LocNhomHang.SelectedValue as string;
        string? maKhoBe = cbo_LocKhoBe.SelectedValue as string;
        string? trangThai = cbo_LocTrangThai.SelectedValue as string;

        List<MatHangDTO> ketQua = HangHoaGiaBLL.LocMatHang(
            _dsMatHang,
            txt_TimMatHang.Text,
            maNhom,
            maKhoBe,
            trangThai);

        dg_MatHang.ItemsSource = ketQua;
        int tongTrongNhomTrangThai = string.Equals(trangThai, "DaKhoa", StringComparison.OrdinalIgnoreCase)
            ? _dsMatHang.Count(m => !m.DangKinhDoanh)
            : _dsMatHang.Count(m => m.DangKinhDoanh);
        lbl_DemKetQuaLoc.Text = $"Đang hiển thị {ketQua.Count} / {tongTrongNhomTrangThai} mặt hàng";
    }

    private void KhoiTaoBangGiaNgay()
    {
        bool chiXem = _vaiTroHienTai != "ChuSoHuu";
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

        lbl_TrangThaiQuyen.Text = laChuSoHuu
            ? "Quyền: Chủ sở hữu (Toàn quyền)"
            : "Quyền: Nhân viên (Chỉ xem giá bán)";
        bd_QuyenHan.Background = laChuSoHuu
            ? new SolidColorBrush(Color.FromRgb(239, 246, 255))
            : new SolidColorBrush(Color.FromRgb(254, 243, 199));

        Visibility quyenSua = laChuSoHuu ? Visibility.Visible : Visibility.Collapsed;
        btn_ThemMatHang.Visibility = quyenSua;
        btn_SuaMatHang.Visibility = quyenSua;
        btn_KhoaMatHang.Visibility = quyenSua;
        btn_XemLichSuGia.Visibility = quyenSua;
        col_GiaNhap.Visibility = quyenSua;
        col_XoaMatHang.Visibility = quyenSua;
        tab_BangGiaNgay.Visibility = quyenSua;
        tab_KiemKeTheKho.Visibility = quyenSua;

        btn_LuuBangGiaNgay.IsEnabled = laChuSoHuu;
        btn_DatLaiBangGia.IsEnabled = laChuSoHuu;
        txt_GhiChuBangGia.IsReadOnly = !laChuSoHuu;

        btn_ThemNhomHang.IsEnabled = laChuSoHuu;
        btn_LuuNhomHang.IsEnabled = laChuSoHuu;
        btn_ThemKhoBe.IsEnabled = laChuSoHuu;
        btn_LuuKhoBe.IsEnabled = laChuSoHuu;

        foreach (BangGiaNgayItemDTO item in _dsBangGiaNgay)
        {
            item.ChiXem = !laChuSoHuu;
        }
    }

    private void BoLocMatHang_Changed(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimMH.Visibility = string.IsNullOrEmpty(txt_TimMatHang.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (!_dangNapBoLoc)
        {
            ApDungLocMatHang();
        }
    }

    private void BoLocMatHang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_dangNapBoLoc)
        {
            ApDungLocMatHang();
        }
    }

    private void btn_LamMoiLoc_Click(object sender, RoutedEventArgs e)
    {
        _dangNapBoLoc = true;
        txt_TimMatHang.Text = string.Empty;
        cbo_LocNhomHang.SelectedValue = "ALL";
        cbo_LocKhoBe.SelectedValue = "ALL";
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

    private void btn_SuaMatHang_Click(object sender, RoutedEventArgs e) => MoPopupSuaMatHang();

    private void dg_MatHang_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vaiTroHienTai == UserRoles.ChuSoHuu)
            MoPopupSuaMatHang();
    }

    private async void MoPopupSuaMatHang()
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

    private void btn_XoaMatHang_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: MatHangDTO mh })
        {
            XoaMatHang(mh);
            e.Handled = true;
        }
    }

    private async void XoaMatHang(MatHangDTO dangChon)
    {
        if (_vaiTroHienTai != UserRoles.ChuSoHuu)
        {
            MessageBox.Show("Chỉ Chủ sở hữu mới có quyền xóa mặt hàng.", "Phân quyền", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!dangChon.DangKinhDoanh)
        {
            MessageBox.Show(
                $"Mặt hàng \"{dangChon.TenMH}\" ({dangChon.MaSKU}) đã được xóa / ngừng kinh doanh trước đó.\nBạn có thể chọn lại nút \"Khóa / Mở bán\" nếu muốn khôi phục.",
                "Thông báo",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        string canhBaoTon = dangChon.SoLuongTon > 0m
            ? $"\nLưu ý: Mặt hàng này hiện còn tồn {dangChon.SoLuongTon:0.###} kg trong kho."
            : string.Empty;

        MessageBoxResult xacNhan = MessageBox.Show(
            $"Bạn có chắc chắn muốn xóa mặt hàng \"{dangChon.TenMH}\" ({dangChon.MaSKU}) khỏi danh mục mặt hàng?{canhBaoTon}",
            "Xác nhận xóa mặt hàng",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (xacNhan != MessageBoxResult.Yes)
            return;

        try
        {
            await ApiClient.Instance.UpdateProductAsync(dangChon.MaMH, new UpdateMatHangRequest(
                dangChon.MaSKU,
                dangChon.TenMH,
                dangChon.MaNhomId,
                dangChon.MaBeId,
                dangChon.NguongTonToiThieu,
                TrangThai: false));

            await DongBoLaiTuApiAsync();
            MessageBox.Show(
                $"Đã xóa mặt hàng \"{dangChon.TenMH}\" ({dangChon.MaSKU}) khỏi danh mục đang kinh doanh.",
                "Đã xóa mặt hàng",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể xóa mặt hàng", MessageBoxButton.OK, MessageBoxImage.Error);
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

        try
        {
            await ApiClient.Instance.UpdateProductAsync(dangChon.MaMH, new UpdateMatHangRequest(
                dangChon.MaSKU, dangChon.TenMH, dangChon.MaNhomId, dangChon.MaBeId,
                dangChon.NguongTonToiThieu, !dangChon.DangKinhDoanh));
            await DongBoLaiTuApiAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể đổi trạng thái mặt hàng", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void btn_XemLichSuGia_Click(object sender, RoutedEventArgs e)
    {
        if (dg_MatHang.SelectedItem is not MatHangDTO dangChon)
        {
            MessageBox.Show("Vui lòng chọn một mặt hàng để xem lịch sử giá.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        MoPopupLichSuGia(dangChon);
    }

    private void btn_LichSuDongBangGia_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: BangGiaNgayItemDTO item })
        {
            MatHangDTO? mh = _dsMatHang.FirstOrDefault(x => x.MaMH == item.MaMH);
            if (mh is not null) MoPopupLichSuGia(mh);
        }
    }

    private async void MoPopupLichSuGia(MatHangDTO mh)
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
        if (!_dangNapBoLoc)
        {
            LocBangGiaNgay();
        }
    }

    private void cbo_LocNhomBangGia_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_dangNapBoLoc)
        {
            LocBangGiaNgay();
        }
    }

    private void txt_GhiChuBangGia_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderGhiChuGia.Visibility = string.IsNullOrEmpty(txt_GhiChuBangGia.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void txt_GiaLeInline_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_dangDongBoGiaInline || sender is not TextBox { Tag: BangGiaNgayItemDTO item } tb)
        {
            return;
        }

        if (TryParseTienSoNguyen(tb.Text, out decimal giaMoi))
        {
            item.GiaBanLeMoi = giaMoi;
            CapNhatTrangThaiBangGia();
        }
    }

    private void txt_GiaLeInline_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox { Tag: BangGiaNgayItemDTO item } tb)
        {
            return;
        }

        if (TryParseTienSoNguyen(tb.Text, out decimal giaMoi) && giaMoi > 0m)
        {
            item.GiaBanLeMoi = giaMoi;
        }

        _dangDongBoGiaInline = true;
        tb.Text = item.GiaBanLeMoi.ToString("0", CultureInfo.InvariantCulture);
        _dangDongBoGiaInline = false;
        CapNhatTrangThaiBangGia();
    }

    private void txt_GiaSiInline_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_dangDongBoGiaInline || sender is not TextBox { Tag: BangGiaNgayItemDTO item } tb)
        {
            return;
        }

        if (TryParseTienSoNguyen(tb.Text, out decimal giaMoi))
        {
            item.GiaBanSiMoi = giaMoi;
            CapNhatTrangThaiBangGia();
        }
    }

    private void txt_GiaSiInline_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox { Tag: BangGiaNgayItemDTO item } tb)
        {
            return;
        }

        if (TryParseTienSoNguyen(tb.Text, out decimal giaMoi) && giaMoi > 0m)
        {
            item.GiaBanSiMoi = giaMoi;
        }

        _dangDongBoGiaInline = true;
        tb.Text = item.GiaBanSiMoi.ToString("0", CultureInfo.InvariantCulture);
        _dangDongBoGiaInline = false;
        CapNhatTrangThaiBangGia();
    }

    private static bool TryParseTienSoNguyen(string? text, out decimal giaTri)
    {
        giaTri = 0m;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string clean = new(text.Where(char.IsDigit).ToArray());
        return decimal.TryParse(clean, NumberStyles.Integer, CultureInfo.InvariantCulture, out giaTri);
    }

    private void btn_DatLaiBangGia_Click(object sender, RoutedEventArgs e)
    {
        KhoiTaoBangGiaNgay();
    }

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
            MessageBox.Show("Giá bán lẻ và giá bán sỉ phải lớn hơn 0 đ.", "Kiểm tra bảng giá", MessageBoxButton.OK, MessageBoxImage.Warning);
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
            MessageBox.Show($"Đã lưu bảng giá ngày cho {dongThayDoi.Count} mặt hàng và ghi nhận vào Lịch sử bảng giá SQL Server.", "Thành công", MessageBoxButton.OK, MessageBoxImage.Information);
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

    private void dg_NhomHang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_NhomHang.SelectedItem is NhomHangDTO nhom)
        {
            txt_MaNhom.Text = nhom.MaNhom;
            txt_TenNhom.Text = nhom.TenNhom;
            txt_NguongKgGiaSi.Text = nhom.NguongKgGiaSi?.ToString("0.###", CultureInfo.InvariantCulture) ?? string.Empty;
        }
    }

    private async void btn_ThemNhomHang_Click(object sender, RoutedEventArgs e)
    {
        string ten = txt_TenNhom.Text.Trim();
        if (string.IsNullOrEmpty(ten))
        {
            MessageBox.Show("Vui lòng nhập Tên nhóm hàng (Mã nhóm được CSDL tự sinh).", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryParseNguongSi(txt_NguongKgGiaSi.Text, out decimal? nguongSi))
        {
            MessageBox.Show("Ngưỡng kg giá sỉ phải là số dương (hoặc để trống nếu không tự nhảy giá sỉ cho khách lẻ).", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            await ApiClient.Instance.SaveCategoryAsync(new SaveNhomHangRequest(null, ten, nguongSi, null, true));
            txt_TenNhom.Clear();
            txt_NguongKgGiaSi.Clear();
            await DongBoLaiTuApiAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể thêm nhóm hàng", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void btn_LuuNhomHang_Click(object sender, RoutedEventArgs e)
    {
        if (dg_NhomHang.SelectedItem is not NhomHangDTO nhomChon)
        {
            MessageBox.Show("Vui lòng chọn một nhóm hàng trong bảng bên dưới để cập nhật.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string ten = txt_TenNhom.Text.Trim();
        if (string.IsNullOrEmpty(ten))
        {
            MessageBox.Show("Tên nhóm hàng không được để trống.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryParseNguongSi(txt_NguongKgGiaSi.Text, out decimal? nguongSi))
        {
            MessageBox.Show("Ngưỡng kg giá sỉ phải là số dương (hoặc để trống).", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            await ApiClient.Instance.SaveCategoryAsync(new SaveNhomHangRequest(nhomChon.MaNhomId, ten, nguongSi, nhomChon.MoTa, true));
            await DongBoLaiTuApiAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể cập nhật nhóm hàng", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static bool TryParseNguongSi(string? input, out decimal? nguongSi)
    {
        nguongSi = null;
        if (string.IsNullOrWhiteSpace(input)) return true;

        string clean = input.Trim().Replace(',', '.');
        if (decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal val) && val > 0m)
        {
            nguongSi = val;
            return true;
        }

        return false;
    }

    private void dg_KhoBe_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_KhoBe.SelectedItem is KhoBeDTO kho)
        {
            txt_MaKhoBe.Text = kho.MaKhoBe;
            txt_TenKhoBe.Text = kho.TenKhoBe;
            cbo_LoaiKhoBe.SelectedItem = kho.LoaiKhoBe;
            txt_SucChuaKg.Text = kho.SucChuaKg > 0m ? kho.SucChuaKg.ToString("0.###", CultureInfo.InvariantCulture) : string.Empty;
        }
    }

    private async void btn_ThemKhoBe_Click(object sender, RoutedEventArgs e)
    {
        string ten = txt_TenKhoBe.Text.Trim();
        if (string.IsNullOrEmpty(ten))
        {
            MessageBox.Show("Vui lòng nhập Tên kho/bể (Mã kho bể được CSDL tự sinh).", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string cleanSucChua = txt_SucChuaKg.Text.Trim().Replace(',', '.');
        decimal sucChua = 0m;
        if (!string.IsNullOrEmpty(cleanSucChua)
            && (!decimal.TryParse(cleanSucChua, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out sucChua) || sucChua <= 0m))
        {
            MessageBox.Show("Sức chứa tối đa (kg) phải là số dương.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string loai = cbo_LoaiKhoBe.SelectedItem?.ToString() ?? "Bể nước mặn";
        string moTa = HangHoaGiaBLL.MaHoaMoTaKhoBe(loai, sucChua);

        try
        {
            await ApiClient.Instance.SaveTankAsync(new SaveKhoBeRequest(null, ten, moTa, true));
            txt_TenKhoBe.Clear();
            txt_SucChuaKg.Clear();
            await DongBoLaiTuApiAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể thêm kho bể", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void btn_LuuKhoBe_Click(object sender, RoutedEventArgs e)
    {
        if (dg_KhoBe.SelectedItem is not KhoBeDTO khoChon)
        {
            MessageBox.Show("Vui lòng chọn một kho/bể trong bảng bên dưới để cập nhật.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string ten = txt_TenKhoBe.Text.Trim();
        string cleanSucChua = txt_SucChuaKg.Text.Trim().Replace(',', '.');
        decimal sucChua = 0m;
        if (string.IsNullOrEmpty(ten)
            || (!string.IsNullOrEmpty(cleanSucChua)
                && (!decimal.TryParse(cleanSucChua, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out sucChua) || sucChua <= 0m)))
        {
            MessageBox.Show("Vui lòng nhập Tên kho/bể và Sức chứa (kg) hợp lệ.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string loai = cbo_LoaiKhoBe.SelectedItem?.ToString() ?? "Bể nước mặn";
        string moTa = HangHoaGiaBLL.MaHoaMoTaKhoBe(loai, sucChua);

        try
        {
            await ApiClient.Instance.SaveTankAsync(new SaveKhoBeRequest(khoChon.MaBeId, ten, moTa, true));
            await DongBoLaiTuApiAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể cập nhật kho bể", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ==================== TAB 4: KIỂM KÊ, CHUYỂN MÃ THANH LÝ & THẺ KHO ====================

    private void NapDanhSachKiemKeVaThanhLy()
    {
        List<MatHangChonItem> dsDangBan = _dsMatHang
            .Where(m => m.DangKinhDoanh)
            .Select(m => new MatHangChonItem(m.MaMH, $"{m.MaSKU} — {m.TenMH} (Tồn: {m.SoLuongTon:0.##} kg)"))
            .ToList();

        cbo_MatHangDieuChinh.ItemsSource = dsDangBan;
        if (cbo_MatHangDieuChinh.SelectedIndex < 0 && dsDangBan.Count > 0)
            cbo_MatHangDieuChinh.SelectedIndex = 0;

        cbo_MatHangGocTL.ItemsSource = dsDangBan;
        if (cbo_MatHangGocTL.SelectedIndex < 0 && dsDangBan.Count > 0)
            cbo_MatHangGocTL.SelectedIndex = 0;

        cbo_MatHangDichTL.ItemsSource = dsDangBan;
        if (cbo_MatHangDichTL.SelectedIndex < 0 && dsDangBan.Count > 0)
        {
            int idxTL = dsDangBan.FindIndex(x => x.TenHienThiDayDu.Contains("Thanh lý", StringComparison.OrdinalIgnoreCase) || x.TenHienThiDayDu.Contains("ngộp", StringComparison.OrdinalIgnoreCase));
            cbo_MatHangDichTL.SelectedIndex = idxTL >= 0 ? idxTL : Math.Min(1, dsDangBan.Count - 1);
        }

        List<MatHangChonItem> dsLoc = new() { new MatHangChonItem(null, "— Tất cả mặt hàng —") };
        dsLoc.AddRange(dsDangBan);
        int? curLoc = (cbo_LocTheKhoMH.SelectedItem as MatHangChonItem)?.MaMH;
        cbo_LocTheKhoMH.ItemsSource = dsLoc;
        cbo_LocTheKhoMH.SelectedItem = dsLoc.FirstOrDefault(x => x.MaMH == curLoc) ?? dsLoc[0];

        if (SessionContext.IsOwner && IsLoaded)
        {
            _ = TaiTheKhoAsync();
        }
    }

    private async Task TaiTheKhoAsync()
    {
        if (!SessionContext.IsAuthenticated || !SessionContext.IsOwner) return;
        try
        {
            int? maMH = (cbo_LocTheKhoMH.SelectedItem as MatHangChonItem)?.MaMH;
            List<TheKhoDto> rows = await ApiClient.Instance.GetStockLedgerAsync(maMH, 150);
            dg_TheKho.ItemsSource = rows;
        }
        catch
        {
            // Bỏ qua lỗi tạm thời nếu chưa kết nối
        }
    }

    private async void btn_TaiTheKho_Click(object sender, RoutedEventArgs e) => await TaiTheKhoAsync();

    private async void cbo_LocTheKhoMH_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded && SessionContext.IsOwner)
        {
            await TaiTheKhoAsync();
        }
    }

    private async void btn_LuuDieuChinhTon_Click(object sender, RoutedEventArgs e)
    {
        if (!SessionContext.IsOwner)
        {
            MessageBox.Show("Chỉ Chủ sở hữu mới có quyền điều chỉnh tồn kho.", "Phân quyền", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (cbo_MatHangDieuChinh.SelectedItem is not MatHangChonItem { MaMH: int maMH })
        {
            MessageBox.Show("Vui lòng chọn mặt hàng cần điều chỉnh tồn.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string cleanKg = (txt_SoKgBienDong.Text ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(cleanKg, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal bienDong) || bienDong == 0m)
        {
            MessageBox.Show("Số lượng biến động (kg) phải khác 0 (nhập số âm nếu hao hụt, số dương nếu tăng tồn).", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_SoKgBienDong.Focus();
            return;
        }

        decimal? donGiaVon = null;
        string cleanGv = (txt_GiaVonDieuChinh.Text ?? string.Empty).Replace(",", "").Replace(".", "").Trim();
        if (!string.IsNullOrEmpty(cleanGv))
        {
            if (!decimal.TryParse(cleanGv, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal gv) || gv <= 0m)
            {
                MessageBox.Show("Đơn giá vốn phải là số dương.", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            donGiaVon = gv;
        }

        string lyDo = (txt_LyDoDieuChinh.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(lyDo))
        {
            MessageBox.Show("Vui lòng nhập lý do điều chỉnh tồn kho.", "Thiếu lý do", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_LyDoDieuChinh.Focus();
            return;
        }

        string loai = (cbo_LoaiDieuChinh.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "KiemKe";

        btn_LuuDieuChinhTon.IsEnabled = false;
        try
        {
            VoucherNumberResponse res = await ApiClient.Instance.AdjustStockAsync(new DieuChinhTonRequest(
                loai,
                lyDo,
                [new DieuChinhTonItemRequest(maMH, bienDong, donGiaVon)]));

            txt_SoKgBienDong.Clear();
            txt_GiaVonDieuChinh.Clear();
            txt_LyDoDieuChinh.Clear();

            await DongBoLaiTuApiAsync();
            await TaiTheKhoAsync();

            MessageBox.Show($"Đã lập phiếu điều chỉnh tồn kho {res.SoPhieu} thành công!\nTồn bể và Sổ cái Thẻ kho đã được đồng bộ.", "Điều chỉnh tồn thành công", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể điều chỉnh tồn kho", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_LuuDieuChinhTon.IsEnabled = true;
        }
    }

    private async void btn_ChuyenMaThanhLy_Click(object sender, RoutedEventArgs e)
    {
        if (!SessionContext.IsOwner)
        {
            MessageBox.Show("Chỉ Chủ sở hữu mới có quyền chuyển mã thanh lý.", "Phân quyền", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (cbo_MatHangGocTL.SelectedItem is not MatHangChonItem { MaMH: int maGoc }
            || cbo_MatHangDichTL.SelectedItem is not MatHangChonItem { MaMH: int maDich })
        {
            MessageBox.Show("Vui lòng chọn đầy đủ Mặt hàng gốc và Mã đích Thanh lý.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (maGoc == maDich)
        {
            MessageBox.Show("Mã hàng gốc và mã đích thanh lý phải khác nhau.", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string cleanKg = (txt_SoKgThanhLy.Text ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(cleanKg, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal soKg) || soKg <= 0m)
        {
            MessageBox.Show("Số lượng chuyển mã thanh lý (kg) phải lớn hơn 0.", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_SoKgThanhLy.Focus();
            return;
        }

        string lyDo = (txt_LyDoThanhLy.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(lyDo))
        {
            MessageBox.Show("Vui lòng nhập lý do chuyển mã thanh lý.", "Thiếu lý do", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_LyDoThanhLy.Focus();
            return;
        }

        btn_ChuyenMaThanhLy.IsEnabled = false;
        try
        {
            VoucherNumberResponse res = await ApiClient.Instance.TransferLiquidationAsync(
                new ChuyenMaThanhLyRequest(maGoc, maDich, soKg, lyDo));

            txt_SoKgThanhLy.Clear();
            await DongBoLaiTuApiAsync();
            await TaiTheKhoAsync();

            MessageBox.Show($"Đã lập phiếu chuyển mã thanh lý {res.SoPhieu} thành công!\nTồn kho 2 mã, Giá vốn bình quân & Thiệt hại P&L đã được cập nhật.", "Chuyển mã thanh lý thành công", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể chuyển mã thanh lý", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_ChuyenMaThanhLy.IsEnabled = true;
        }
    }

    private sealed record MatHangChonItem(int? MaMH, string TenHienThiDayDu);
}
