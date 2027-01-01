using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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
            FocusControl(txt_TimMatHang);
            e.Handled = true;
            return;
        }

        ComboBox? openCombo = cbo_LocNhomHang.IsDropDownOpen ? cbo_LocNhomHang
                            : cbo_LocTrangThai.IsDropDownOpen ? cbo_LocTrangThai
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
                Control[] row = [txt_TimMatHang, cbo_LocNhomHang, cbo_LocTrangThai, btn_LamMoiLoc];
                int idx = Array.IndexOf(row, openCombo);
                Control? target = TimControlHopLe(row, idx, phim == Key.Left ? -1 : 1);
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

        // Cho phép gõ mũi tên/phím bình thường bên trong ô sửa giá trực tiếp
        if (Keyboard.FocusedElement is TextBox activeInlineTb && activeInlineTb != txt_TimMatHang)
            return;

        if (phim is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter or Key.Delete))
            return;

        Control[] actionBtns = [btn_ThemMatHang, btn_SuaMatHang, btn_KiemKeThanhLy, btn_QuanLyNhomHang, btn_TaiLaiMatHang, btn_DatLaiBangGia, btn_LuuBangGiaNgay];
        Control[] filterControls = [txt_TimMatHang, cbo_LocNhomHang, cbo_LocTrangThai, btn_LamMoiLoc];

        int filterIdx = Array.FindIndex(filterControls, c => c.IsKeyboardFocusWithin);
        if (filterIdx >= 0)
        {
            if (phim == Key.Down)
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
            LamMoiTatCaDuLieu();

        Dispatcher.BeginInvoke(() => FocusControl(txt_TimMatHang));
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
            Dispatcher.Invoke(() => LamMoiTatCaDuLieu(giuGiaTamChuaLuu: true));
            return;
        }
        LamMoiTatCaDuLieu(giuGiaTamChuaLuu: true);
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

        List<NhomHangDTO> dsNhomLoc = new() { new NhomHangDTO { MaNhom = "ALL", TenNhom = "Tất cả nhóm hàng" } };
        dsNhomLoc.AddRange(_dsNhomHang);

        cbo_LocNhomHang.ItemsSource = dsNhomLoc;
        cbo_LocNhomHang.SelectedValue = dsNhomLoc.Any(x => x.MaNhom == nhomDangChon) ? nhomDangChon! : "ALL";
    }

    private void LamMoiTatCaDuLieu(bool giuGiaTamChuaLuu = false)
    {
        Dictionary<int, (decimal Le, decimal Si)>? giaTamChuaLuu = giuGiaTamChuaLuu
            ? _dsMatHang.Where(x => x.DaThayDoiGia).ToDictionary(x => x.MaMH, x => (x.GiaBanLeMoi, x.GiaBanSiMoi))
            : null;

        TaiDuLieuTuKhoChung();
        HangHoaGiaBLL.DongBoThongKeNhomVaKhoBe(_dsNhomHang, _dsKhoBe, _dsMatHang);
        KhoiTaoGiaNhapTam();

        if (giaTamChuaLuu is { Count: > 0 })
        {
            foreach (MatHangDTO m in _dsMatHang)
            {
                if (m.DangKinhDoanh && giaTamChuaLuu.TryGetValue(m.MaMH, out var tam))
                {
                    m.GiaBanLeMoi = tam.Le;
                    m.GiaBanSiMoi = tam.Si;
                }
            }
        }

        NapLaiBoLocNhom();

        ApDungLocMatHang();
        _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
    }

    private void KhoiTaoGiaNhapTam()
    {
        bool chiXem = _vaiTroHienTai != UserRoles.ChuSoHuu;
        foreach (MatHangDTO m in _dsMatHang)
        {
            m.ChiXem = chiXem;
            m.DatLaiGiaTam();
        }
        CapNhatTrangThaiBangGia();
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

        dg_MatHang.ItemsSource = null;
        dg_MatHang.ItemsSource = ketQua;
        int soDangBan = ketQua.Count(x => x.DangKinhDoanh);
        lbl_DemKetQuaLoc.Text = $"Đang bán {soDangBan} / {ketQua.Count} mặt hàng";
        bd_TrongMatHang.Visibility = ketQua.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CapNhatTrangThaiBangGia();
    }

    private void CapNhatTrangThaiBangGia()
    {
        int soThayDoi = _dsMatHang.Count(x => x.DaThayDoiGia);
        int soBanLo = _dsMatHang.Count(x => x.DangKinhDoanh && (x.BienLaiLePhanTram <= 0m || x.BienLaiSiPhanTram <= 0m));
        int soSiLonHonLe = _dsMatHang.Count(x => x.DangKinhDoanh && x.GiaBanSiMoi > x.GiaBanLeMoi);

        List<string> canhBao = new();
        if (soBanLo > 0) canhBao.Add($"{soBanLo} mặt hàng bán lỗ (≤ giá thu mua)");
        if (soSiLonHonLe > 0) canhBao.Add($"{soSiLonHonLe} mặt hàng giá sỉ > giá lẻ");
        string chuoiCanhBao = canhBao.Count > 0 ? $" Cảnh báo: {string.Join(" • ", canhBao)}!" : string.Empty;

        lbl_TrangThaiBangGia.Text = soThayDoi == 0
            ? $"Chưa có dòng giá nào thay đổi.{(canhBao.Count > 0 ? $" ({string.Join(" • ", canhBao)})" : string.Empty)}"
            : $"Có {soThayDoi} mặt hàng đã điều chỉnh giá chờ lưu.{chuoiCanhBao}";

        lbl_TrangThaiBangGia.Foreground = canhBao.Count > 0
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
        btn_KiemKeThanhLy.Visibility = quyenSua;
        btn_QuanLyNhomHang.Visibility = quyenSua;
        btn_DatLaiBangGia.Visibility = quyenSua;
        btn_LuuBangGiaNgay.Visibility = quyenSua;

        col_GiaNhap.Visibility = quyenSua;
        col_XoaMatHang.Visibility = quyenSua;
        lbl_TrangThaiBangGia.Visibility = quyenSua;

        foreach (MatHangDTO item in _dsMatHang)
            item.ChiXem = !laChuSoHuu;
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
        if (e.OriginalSource is DependencyObject dep)
        {
            DependencyObject? cur = dep;
            while (cur is not null)
            {
                if (cur is TextBox or Button) return;
                cur = VisualTreeHelper.GetParent(cur);
            }
        }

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

        if (popup.ShowDialog() != true) return;

        if (popup.DaYeuCauXoa)
        {
            try
            {
                DeleteMatHangResponse res = await ApiClient.Instance.DeleteProductAsync(dangChon.MaMH);
                await DongBoLaiTuApiAsync();
                MessageBox.Show(
                    res.Message,
                    res.DeletedPermanently ? "Đã xóa mặt hàng" : "Đã chuyển sang Ngừng kinh doanh",
                    MessageBoxButton.OK,
                    res.DeletedPermanently ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Không thể xóa mặt hàng", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            return;
        }

        if (popup.MatHangKetQua is null) return;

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
            LamMoiTatCaDuLieu();
    }

    private void btn_KiemKeThanhLy_Click(object sender, RoutedEventArgs e)
    {
        if (_vaiTroHienTai != UserRoles.ChuSoHuu) return;
        int? maMH = (dg_MatHang.SelectedItem as MatHangDTO)?.MaMH;
        winKiemKeThanhLy popup = new(maMH) { Owner = Window.GetWindow(this) };
        popup.ShowDialog();
        if (popup.DaThayDoi)
            LamMoiTatCaDuLieu();
    }

    private async void btn_XoaMatHang_Click(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleButton { DataContext: MatHangDTO mh } tb)
        {
            // Keep visual state synced with DTO until API confirms the change
            tb.IsChecked = mh.DangKinhDoanh;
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
            string canhBaoTon = dangChon.SoLuongTon > 0m
                ? $"\n\n⚠️ Cảnh báo: Mặt hàng này vẫn còn tồn kho {dangChon.SoLuongTon:0.###} kg. Nên kiểm kê hao hụt hoặc chuyển mã thanh lý về 0 kg trước để tránh tồn kho treo."
                : string.Empty;

            MessageBoxResult xacNhan = MessageBox.Show(
                $"Bạn muốn ngừng kinh doanh mặt hàng \"{dangChon.TenMH}\" ({dangChon.MaSKU})?{canhBaoTon}\n\nLưu ý: Hệ thống bảo toàn lịch sử sổ cái nên sẽ chuyển sang trạng thái Đã khóa và ẩn khỏi màn Bán hàng & Thu mua. Bạn có thể mở bán lại bất kỳ lúc nào.",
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
                await DoiTrangThaiMatHangAsync(dangChon, true);
        }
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

    private void txt_GiaInline_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space) e.Handled = true;
    }

    private void txt_GiaInline_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!e.Text.All(char.IsAsciiDigit)) e.Handled = true;
    }

    private void FormatGiaInline(TextBox tb, out decimal? giaMoi)
    {
        giaMoi = null;
        string raw = tb.Text;
        int caret = tb.CaretIndex;
        int digitsBeforeCaret = 0;
        for (int i = 0; i < Math.Min(caret, raw.Length); i++)
            if (char.IsAsciiDigit(raw[i])) digitsBeforeCaret++;

        string digits = new(raw.Where(char.IsAsciiDigit).ToArray());
        string formatted = string.Empty;
        if (digits.Length > 0 && decimal.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out decimal parsed))
        {
            giaMoi = parsed;
            formatted = parsed.ToString("N0", CultureInfo.InvariantCulture);
        }

        if (formatted == raw) return;

        _dangDongBoGiaInline = true;
        tb.Text = formatted;
        int newCaret = 0, seen = 0;
        while (newCaret < formatted.Length && seen < digitsBeforeCaret)
        {
            if (char.IsAsciiDigit(formatted[newCaret])) seen++;
            newCaret++;
        }
        tb.CaretIndex = newCaret;
        _dangDongBoGiaInline = false;
    }

    private void txt_GiaLeInline_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_dangDongBoGiaInline || sender is not TextBox { Tag: MatHangDTO item } tb || item.KhoaSuaGia) return;
        FormatGiaInline(tb, out decimal? giaMoi);
        if (giaMoi.HasValue)
        {
            item.GiaBanLeMoi = giaMoi.Value;
            CapNhatTrangThaiBangGia();
        }
    }

    private void txt_GiaLeInline_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox { Tag: MatHangDTO item } tb || item.KhoaSuaGia) return;
        if (TryParseTienSoNguyen(tb.Text, out decimal giaMoi) && giaMoi > 0m)
            item.GiaBanLeMoi = giaMoi;

        _dangDongBoGiaInline = true;
        tb.Text = item.GiaBanLeMoi.ToString("N0", CultureInfo.InvariantCulture);
        _dangDongBoGiaInline = false;
        CapNhatTrangThaiBangGia();
    }

    private void txt_GiaSiInline_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_dangDongBoGiaInline || sender is not TextBox { Tag: MatHangDTO item } tb || item.KhoaSuaGia) return;
        FormatGiaInline(tb, out decimal? giaMoi);
        if (giaMoi.HasValue)
        {
            item.GiaBanSiMoi = giaMoi.Value;
            CapNhatTrangThaiBangGia();
        }
    }

    private void txt_GiaSiInline_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox { Tag: MatHangDTO item } tb || item.KhoaSuaGia) return;
        if (TryParseTienSoNguyen(tb.Text, out decimal giaMoi) && giaMoi > 0m)
            item.GiaBanSiMoi = giaMoi;

        _dangDongBoGiaInline = true;
        tb.Text = item.GiaBanSiMoi.ToString("N0", CultureInfo.InvariantCulture);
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

    private void btn_DatLaiBangGia_Click(object sender, RoutedEventArgs e)
    {
        KhoiTaoGiaNhapTam();
        ApDungLocMatHang();
    }

    private async void btn_LuuBangGiaNgay_Click(object sender, RoutedEventArgs e)
    {
        List<MatHangDTO> dongThayDoi = _dsMatHang.Where(x => x.DaThayDoiGia).ToList();
        if (dongThayDoi.Count == 0)
        {
            MessageBox.Show("Chưa có mặt hàng nào được thay đổi giá.", "Bảng giá", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (dongThayDoi.Any(x => x.GiaBanLeMoi <= 0m || x.GiaBanSiMoi <= 0m))
        {
            MessageBox.Show("Giá bán lẻ và giá bán sỉ phải lớn hơn 0 VNĐ.", "Kiểm tra bảng giá", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        List<MatHangDTO> dongSiLonHonLe = dongThayDoi.Where(x => x.GiaBanSiMoi > x.GiaBanLeMoi).ToList();
        if (dongSiLonHonLe.Count > 0)
        {
            string dsTen = string.Join(", ", dongSiLonHonLe.Select(x => x.MaSKU));
            if (MessageBox.Show($"Các mặt hàng sau có Giá bán sỉ cao hơn Giá bán lẻ ({dsTen}). Bạn có chắc muốn áp dụng bảng giá?", "Cảnh báo giá sỉ > giá lẻ", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
        }

        List<MatHangDTO> dongBanLo = dongThayDoi.Where(x => x.BienLaiLePhanTram <= 0m || x.BienLaiSiPhanTram <= 0m).ToList();
        if (dongBanLo.Count > 0)
        {
            string dsTen = string.Join(", ", dongBanLo.Select(x => x.MaSKU));
            if (MessageBox.Show($"Các mặt hàng sau có giá bán lẻ hoặc giá bán sỉ ≤ giá thu mua ({dsTen}). Bạn có chắc muốn áp dụng bảng giá?", "Cảnh báo bán lỗ", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
        }

        btn_LuuBangGiaNgay.IsEnabled = false;
        try
        {
            foreach (MatHangDTO item in dongThayDoi)
            {
                await ApiClient.Instance.UpdatePriceAsync(item.MaMH, new UpdatePriceRequest(
                    item.GiaNhapGanNhat, item.GiaBanSiMoi, item.GiaBanLeMoi));
            }

            await DongBoLaiTuApiAsync();
            MessageBox.Show($"Đã lưu bảng giá cho {dongThayDoi.Count} mặt hàng và ghi nhận vào Lịch sử giá.", "Thành công", MessageBoxButton.OK, MessageBoxImage.Information);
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
