using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using GUI.Services;

namespace GUI.Views;

/// <summary>
/// Điều hướng bàn phím 4 chiều và DatePicker gõ nhanh 8 số tách riêng cho ucCongNoThuChi.
/// </summary>
public partial class ucCongNoThuChi
{
    // --- DATEPICKER GÕ NHANH 8 SỐ (GIỮ CON TRỎ CUỐI) ---

    private static void DatConTroCuoiDatePicker(DatePicker dp)
    {
        if (dp.Template?.FindName("PART_TextBox", dp) is TextBox dpTbNow)
        {
            dpTbNow.CaretIndex = dpTbNow.Text.Length;
            dpTbNow.SelectionLength = 0;
        }

        _ = dp.Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (dp.IsKeyboardFocusWithin && dp.Template?.FindName("PART_TextBox", dp) is TextBox dpTb)
            {
                dpTb.CaretIndex = dpTb.Text.Length;
                dpTb.SelectionLength = 0;
            }
        });
    }

    private static bool TryParseNgayNhanh(string? input, out DateTime result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(input)) return false;
        string[] formats = ["ddMMyyyy", "dMyyyy", "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy", "dd.MM.yyyy", "d.M.yyyy"];
        return DateTime.TryParseExact(input.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
    }

    private static void ChuanHoaNgayDatePicker(DatePicker dp, bool datConTroCuoi = true)
    {
        TextBox? dpTb = dp.Template?.FindName("PART_TextBox", dp) as TextBox;
        string? raw = dpTb is not null ? dpTb.Text : dp.Text;

        if (TryParseNgayNhanh(raw, out DateTime parsed))
        {
            if (dp.SelectedDate != parsed)
            {
                dp.SelectedDate = parsed;
                dp.DisplayDate = parsed;
            }
            else if (dpTb is not null)
            {
                string formatted = parsed.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                if (!string.Equals(dpTb.Text, formatted, StringComparison.Ordinal))
                    dpTb.Text = formatted;
            }
        }

        if (datConTroCuoi)
            DatConTroCuoiDatePicker(dp);
    }

    private void DatePicker_DateValidationError(object sender, DatePickerDateValidationErrorEventArgs e)
    {
        if (sender is DatePicker dp && TryParseNgayNhanh(e.Text, out DateTime ngay))
        {
            dp.SelectedDate = ngay;
            dp.DisplayDate = ngay;
            e.ThrowException = false;
            DatConTroCuoiDatePicker(dp);
        }
    }

    private static Key GiaiMaPhim(KeyEventArgs e) => e.Key switch
    {
        Key.System => e.SystemKey,
        Key.ImeProcessed => e.ImeProcessedKey,
        Key.DeadCharProcessed => e.DeadCharProcessedKey,
        _ => e.Key
    };

    private void DatePicker_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is DatePicker dp && GiaiMaPhim(e) == Key.Enter)
        {
            ChuanHoaNgayDatePicker(dp, datConTroCuoi: true);
            e.Handled = true;
        }
    }

    // --- ĐIỀU HƯỚNG BÀN PHÍM 4 CHIỀU TOÀN MÀN HÌNH ---

    private static void FocusControl(Control ctrl)
    {
        ctrl.Focus();
        if (ctrl is TextBox tb)
        {
            tb.CaretIndex = tb.Text.Length;
        }
        else if (ctrl is DatePicker dp && dp.Template?.FindName("PART_TextBox", dp) is TextBox dpTb)
        {
            dpTb.Focus();
            dpTb.CaretIndex = dpTb.Text.Length;
            dpTb.SelectionLength = 0;
            DatConTroCuoiDatePicker(dp);
        }
    }

    private static Control? TimControlHopLe(Control[] list, int curIdx, int step)
    {
        for (int i = curIdx + step; i >= 0 && i < list.Length; i += step)
        {
            if (list[i].IsEnabled && list[i].IsVisible)
                return list[i];
        }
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

    private static bool FocusControlNgang(Control[] row, int curIdx, Key key)
    {
        if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
        {
            if (key == Key.Left && tb.CaretIndex > 0) return false;
            if (key == Key.Right && tb.CaretIndex < tb.Text.Length) return false;
        }

        Control? ke = TimControlHopLe(row, curIdx, key == Key.Left ? -1 : 1);
        if (ke is not null)
            FocusControl(ke);
        return true;
    }

    private void UcCongNoThuChi_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        Key phim = GiaiMaPhim(e);

        // 1. ComboBox đang mở dropdown
        ComboBox? openCombo = cbo_ChonDoiTuongSoNo.IsDropDownOpen ? cbo_ChonDoiTuongSoNo
                            : cbo_TopSoNo.IsDropDownOpen ? cbo_TopSoNo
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
            return;
        }

        if (dp_SoQuyTu.IsDropDownOpen || dp_SoQuyDen.IsDropDownOpen || dp_SoNoTu.IsDropDownOpen || dp_SoNoDen.IsDropDownOpen)
            return;

        if (phim is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter or Key.Delete or Key.Space))
            return;

        // 2. Thanh TabHeader (lọc theo quyền nhìn thấy)
        TabItem[] visibleTabs = new[] { tab_GachNo, tab_SoQuy, tab_VietQR, tab_SoCaiCongNo }
            .Where(t => t.Visibility == Visibility.Visible)
            .ToArray();
        int tabIdx = Array.FindIndex(visibleTabs, t => t.IsFocused);
        if (tabIdx >= 0)
        {
            if (phim == Key.Left && tabIdx > 0)
            {
                tab_CongNo.SelectedItem = visibleTabs[tabIdx - 1];
                visibleTabs[tabIdx - 1].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Right && tabIdx < visibleTabs.Length - 1)
            {
                tab_CongNo.SelectedItem = visibleTabs[tabIdx + 1];
                visibleTabs[tabIdx + 1].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Down)
            {
                if (tab_CongNo.SelectedItem == tab_GachNo) FocusControl(btn_ModeThuKH);
                else if (tab_CongNo.SelectedItem == tab_SoQuy) FocusControl(btn_KyHomNay);
                else if (tab_CongNo.SelectedItem == tab_VietQR) FocusControl(btn_QrChoDoiSoat);
                else if (tab_CongNo.SelectedItem == tab_SoCaiCongNo) FocusControl(btn_SoNoTatCa);
                e.Handled = true;
            }
            return;
        }

        // 3. Điều hướng từng Tab
        if (tab_CongNo.SelectedItem == tab_GachNo)
        {
            XuLyPhimTabGachNo(e, phim);
            if (e.Handled) return;
        }
        else if (tab_CongNo.SelectedItem == tab_SoQuy)
        {
            XuLyPhimTabSoQuy(e, phim);
            if (e.Handled) return;
        }
        else if (tab_CongNo.SelectedItem == tab_VietQR)
        {
            XuLyPhimTabVietQr(e, phim);
            if (e.Handled) return;
        }
        else if (tab_CongNo.SelectedItem == tab_SoCaiCongNo)
        {
            XuLyPhimTabSoCai(e, phim);
            if (e.Handled) return;
        }

        // 4. Fallback nếu mất focus trong phạm vi Tab
        if (phim is Key.Left or Key.Right or Key.Up or Key.Down && Keyboard.FocusedElement is not TextBox)
        {
            if (tab_CongNo.SelectedItem == tab_GachNo) FocusControl(txt_TimDoiTacNo);
            else if (tab_CongNo.SelectedItem == tab_SoQuy) FocusControl(dp_SoQuyTu);
            else if (tab_CongNo.SelectedItem == tab_VietQR) FocusControl(txt_TimVietQR);
            else if (tab_CongNo.SelectedItem == tab_SoCaiCongNo) FocusControl(btn_SoNoTatCa);
            e.Handled = true;
        }
    }

    private void XuLyPhimTabGachNo(KeyEventArgs e, Key phim)
    {
        if (phim == Key.Space) return;

        DataGrid activeGrid = _cheDoThuKhach ? dg_KhachNo : dg_NccNo;
        bool coDuLieu = grd_GachNoContent.Visibility == Visibility.Visible;

        // Thanh công cụ chung toàn chiều ngang: [Thu KH] [Trả NCC] [Tìm kiếm] [Làm mới]
        Control[] topBar = [btn_ModeThuKH, btn_ModeChiNCC, txt_TimDoiTacNo, btn_LamMoiGachNo];
        int tIdx = Array.FindIndex(topBar, c => c.IsKeyboardFocusWithin);
        if (tIdx >= 0)
        {
            if (phim == Key.Up) { tab_GachNo.Focus(); e.Handled = true; }
            else if (phim == Key.Down)
            {
                if (coDuLieu && activeGrid.Items.Count > 0) FocusDataGridRow(activeGrid, Math.Max(0, activeGrid.SelectedIndex));
                else if (bd_GachNoEmpty.Visibility == Visibility.Visible) FocusControl(btn_EmptyActionGachNo);
                e.Handled = true;
            }
            else if (phim is Key.Left or Key.Right)
            {
                if (FocusControlNgang(topBar, tIdx, phim)) e.Handled = true;
            }
            return;
        }

        if (btn_EmptyActionGachNo.IsKeyboardFocusWithin)
        {
            if (phim == Key.Up) { FocusControl(btn_ModeThuKH); e.Handled = true; }
            return;
        }

        // Danh sách đối tác nợ
        if (activeGrid.IsKeyboardFocusWithin)
        {
            int cur = activeGrid.SelectedIndex;
            if (phim == Key.Up)
            {
                if (cur > 0) FocusDataGridRow(activeGrid, cur - 1);
                else FocusControl(txt_TimDoiTacNo);
                e.Handled = true;
            }
            else if (phim == Key.Down && cur < activeGrid.Items.Count - 1)
            {
                FocusDataGridRow(activeGrid, cur + 1);
                e.Handled = true;
            }
            else if (phim is Key.Right or Key.Enter && coDuLieu)
            {
                FocusControl(txt_SoTienGachNo);
                e.Handled = true;
            }
            return;
        }

        // Khung lập phiếu bên phải
        if (pnl_FormGachNo.IsKeyboardFocusWithin)
        {
            Control[] nccTools = [btn_CopyStkNcc, btn_QrTraNcc];
            int nIdx = Array.FindIndex(nccTools, c => c.IsKeyboardFocusWithin);
            if (nIdx >= 0)
            {
                if (phim == Key.Up) { tab_GachNo.Focus(); e.Handled = true; }
                else if (phim == Key.Down) { FocusControl(txt_SoTienGachNo); e.Handled = true; }
                else if (phim is Key.Left or Key.Right)
                {
                    Control? ke = TimControlHopLe(nccTools, nIdx, phim == Key.Left ? -1 : 1);
                    if (ke is not null) { FocusControl(ke); e.Handled = true; }
                    else if (phim == Key.Left && activeGrid.Items.Count > 0) { FocusDataGridRow(activeGrid, Math.Max(0, activeGrid.SelectedIndex)); e.Handled = true; }
                }
                return;
            }

            if (txt_SoTienGachNo.IsKeyboardFocusWithin)
            {
                if (phim == Key.Up) { tab_GachNo.Focus(); e.Handled = true; }
                else if (phim == Key.Down) { FocusControl(btn_Chon25); e.Handled = true; }
                else if (phim == Key.Enter) { FocusControl(txt_GhiChuGachNo); e.Handled = true; }
                else if (phim == Key.Left && txt_SoTienGachNo.CaretIndex == 0 && activeGrid.Items.Count > 0)
                {
                    FocusDataGridRow(activeGrid, Math.Max(0, activeGrid.SelectedIndex));
                    e.Handled = true;
                }
                return;
            }

            Control[] pctRow = [btn_Chon25, btn_Chon50, btn_ChonHet];
            int pIdx = Array.FindIndex(pctRow, c => c.IsKeyboardFocusWithin);
            if (pIdx >= 0)
            {
                if (phim == Key.Up) { FocusControl(txt_SoTienGachNo); e.Handled = true; }
                else if (phim == Key.Down) { FocusControl(btn_HtttTienMat); e.Handled = true; }
                else if (phim is Key.Left or Key.Right)
                {
                    Control? ke = TimControlHopLe(pctRow, pIdx, phim == Key.Left ? -1 : 1);
                    if (ke is not null) { FocusControl(ke); e.Handled = true; }
                    else if (phim == Key.Left && activeGrid.Items.Count > 0) { FocusDataGridRow(activeGrid, Math.Max(0, activeGrid.SelectedIndex)); e.Handled = true; }
                }
                return;
            }

            Control[] htttRow = [btn_HtttTienMat, btn_HtttChuyenKhoan];
            int hIdx = Array.FindIndex(htttRow, c => c.IsKeyboardFocusWithin);
            if (hIdx >= 0)
            {
                if (phim == Key.Up) { FocusControl(btn_Chon25); e.Handled = true; }
                else if (phim == Key.Down) { FocusControl(txt_GhiChuGachNo); e.Handled = true; }
                else if (phim is Key.Left or Key.Right)
                {
                    Control? ke = TimControlHopLe(htttRow, hIdx, phim == Key.Left ? -1 : 1);
                    if (ke is not null) { FocusControl(ke); e.Handled = true; }
                    else if (phim == Key.Left && activeGrid.Items.Count > 0) { FocusDataGridRow(activeGrid, Math.Max(0, activeGrid.SelectedIndex)); e.Handled = true; }
                }
                return;
            }

            if (txt_GhiChuGachNo.IsKeyboardFocusWithin)
            {
                if (phim == Key.Up) { FocusControl(btn_HtttTienMat); e.Handled = true; }
                else if (phim == Key.Down) { FocusControl(chk_InNgaySauLuu); e.Handled = true; }
                else if (phim == Key.Enter) { FocusControl(btn_LapPhieuGachNo); e.Handled = true; }
                else if (phim == Key.Left && txt_GhiChuGachNo.CaretIndex == 0 && activeGrid.Items.Count > 0)
                {
                    FocusDataGridRow(activeGrid, Math.Max(0, activeGrid.SelectedIndex));
                    e.Handled = true;
                }
                return;
            }

            if (chk_InNgaySauLuu.IsKeyboardFocusWithin)
            {
                if (phim == Key.Up) { FocusControl(txt_GhiChuGachNo); e.Handled = true; }
                else if (phim == Key.Down) { FocusControl(btn_LapPhieuGachNo); e.Handled = true; }
                else if (phim == Key.Left && activeGrid.Items.Count > 0) { FocusDataGridRow(activeGrid, Math.Max(0, activeGrid.SelectedIndex)); e.Handled = true; }
                return;
            }

            Control[] actRow = [btn_XemQrThuNo, btn_LapPhieuGachNo];
            int aIdx = Array.FindIndex(actRow, c => c.IsKeyboardFocusWithin);
            if (aIdx >= 0)
            {
                if (phim == Key.Up) { FocusControl(chk_InNgaySauLuu); e.Handled = true; }
                else if (phim is Key.Left or Key.Right)
                {
                    Control? ke = TimControlHopLe(actRow, aIdx, phim == Key.Left ? -1 : 1);
                    if (ke is not null) { FocusControl(ke); e.Handled = true; }
                    else if (phim == Key.Left && activeGrid.Items.Count > 0) { FocusDataGridRow(activeGrid, Math.Max(0, activeGrid.SelectedIndex)); e.Handled = true; }
                }
            }
        }
    }

    private void XuLyPhimTabSoQuy(KeyEventArgs e, Key phim)
    {
        if (phim == Key.Space) return;

        Control[] filterRow = [btn_KyHomNay, btn_Ky7Ngay, btn_KyThangNay, btn_KyTatCa, dp_SoQuyTu, dp_SoQuyDen, btn_LamMoiSoQuy];
        int fIdx = Array.FindIndex(filterRow, c => c.IsKeyboardFocusWithin);
        if (fIdx >= 0)
        {
            if (phim == Key.Up)
            {
                if (filterRow[fIdx] is DatePicker activeDp) ChuanHoaNgayDatePicker(activeDp, datConTroCuoi: false);
                tab_SoQuy.Focus();
                e.Handled = true;
            }
            else if (phim == Key.Down)
            {
                if (filterRow[fIdx] is DatePicker activeDp) ChuanHoaNgayDatePicker(activeDp, datConTroCuoi: false);
                FocusControl(btn_LocTatCaPhieu);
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
                if (filterRow[fIdx] is DatePicker activeDp) ChuanHoaNgayDatePicker(activeDp, datConTroCuoi: ke is null);
                if (ke is not null) { FocusControl(ke); e.Handled = true; }
            }
            else if (phim == Key.Enter && filterRow[fIdx] is DatePicker dp)
            {
                ChuanHoaNgayDatePicker(dp, datConTroCuoi: true);
                e.Handled = true;
            }
            return;
        }

        // Cột Trái (68%): Thanh lọc chứng từ + Bảng Chứng từ
        Control[] voucherBar = [btn_LocTatCaPhieu, btn_LocPhieuThu, btn_LocPhieuChi, txt_TimChungTuQuy];
        int vIdx = Array.FindIndex(voucherBar, c => c.IsKeyboardFocusWithin);
        if (vIdx >= 0)
        {
            if (phim == Key.Up) { FocusControl(btn_KyHomNay); e.Handled = true; }
            else if (phim == Key.Down && dg_ChungTuQuy.Items.Count > 0)
            {
                FocusDataGridRow(dg_ChungTuQuy, Math.Max(0, dg_ChungTuQuy.SelectedIndex));
                e.Handled = true;
            }
            else if (phim is Key.Left or Key.Right)
            {
                if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                {
                    if (phim == Key.Left && tb.CaretIndex > 0) return;
                    if (phim == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                }
                Control? ke = TimControlHopLe(voucherBar, vIdx, phim == Key.Left ? -1 : 1);
                if (ke is not null) { FocusControl(ke); e.Handled = true; }
                else if (phim == Key.Right && dg_SoQuyNgay.IsVisible && dg_SoQuyNgay.Items.Count > 0) { FocusDataGridRow(dg_SoQuyNgay, Math.Max(0, dg_SoQuyNgay.SelectedIndex)); e.Handled = true; }
            }
            return;
        }

        if (dg_ChungTuQuy.IsKeyboardFocusWithin)
        {
            int cur = dg_ChungTuQuy.SelectedIndex;
            if (phim == Key.Up)
            {
                if (cur > 0) FocusDataGridRow(dg_ChungTuQuy, cur - 1);
                else FocusControl(btn_LocTatCaPhieu);
                e.Handled = true;
            }
            else if (phim == Key.Down && cur < dg_ChungTuQuy.Items.Count - 1)
            {
                FocusDataGridRow(dg_ChungTuQuy, cur + 1);
                e.Handled = true;
            }
            else if (phim == Key.Right && dg_SoQuyNgay.IsVisible && dg_SoQuyNgay.Items.Count > 0)
            {
                FocusDataGridRow(dg_SoQuyNgay, Math.Max(0, dg_SoQuyNgay.SelectedIndex));
                e.Handled = true;
            }
            else if (phim == Key.Enter && dg_ChungTuQuy.SelectedItem is ChungTuQuyRowVM row)
            {
                XemChiTietChungTuQuy(row);
                e.Handled = true;
            }
            else if (phim == Key.Delete && SessionContext.IsOwner && dg_ChungTuQuy.SelectedItem is ChungTuQuyRowVM delRow)
            {
                _ = HuyChungTuQuyAsync(delRow);
                e.Handled = true;
            }
            return;
        }

        // Cột Phải (32%): Bảng Sổ quỹ theo ngày
        if (dg_SoQuyNgay.IsKeyboardFocusWithin)
        {
            int cur = dg_SoQuyNgay.SelectedIndex;
            if (phim == Key.Up)
            {
                if (cur > 0) FocusDataGridRow(dg_SoQuyNgay, cur - 1);
                else FocusControl(btn_LamMoiSoQuy);
                e.Handled = true;
            }
            else if (phim == Key.Down && cur < dg_SoQuyNgay.Items.Count - 1)
            {
                FocusDataGridRow(dg_SoQuyNgay, cur + 1);
                e.Handled = true;
            }
            else if (phim is Key.Left or Key.Enter)
            {
                if (dg_ChungTuQuy.Items.Count > 0) FocusDataGridRow(dg_ChungTuQuy, Math.Max(0, dg_ChungTuQuy.SelectedIndex));
                else FocusControl(btn_LocTatCaPhieu);
                e.Handled = true;
            }
        }
    }

    private void XuLyPhimTabVietQr(KeyEventArgs e, Key phim)
    {
        Control[] bar = [btn_QrChoDoiSoat, btn_QrDaXacNhan, txt_TimVietQR, btn_TaiVietQR, btn_XacNhanHangLoat];
        int idx = Array.FindIndex(bar, c => c.IsKeyboardFocusWithin);
        if (idx >= 0)
        {
            if (phim == Key.Space) return;
            if (phim == Key.Up) { tab_VietQR.Focus(); e.Handled = true; }
            else if (phim == Key.Down && dg_VietQR.Items.Count > 0)
            {
                FocusDataGridRow(dg_VietQR, Math.Max(0, dg_VietQR.SelectedIndex));
                e.Handled = true;
            }
            else if (phim is Key.Left or Key.Right)
            {
                if (FocusControlNgang(bar, idx, phim)) e.Handled = true;
            }
            return;
        }

        if (dg_VietQR.IsKeyboardFocusWithin)
        {
            int cur = dg_VietQR.SelectedIndex;
            if (phim == Key.Up)
            {
                if (cur > 0) FocusDataGridRow(dg_VietQR, cur - 1);
                else FocusControl(btn_QrChoDoiSoat);
                e.Handled = true;
            }
            else if (phim == Key.Down && cur < dg_VietQR.Items.Count - 1)
            {
                FocusDataGridRow(dg_VietQR, cur + 1);
                e.Handled = true;
            }
            else if (phim == Key.Space && !_vietQrXemDaXacNhan && dg_VietQR.SelectedItem is VietQrRowVM toggleRow)
            {
                toggleRow.IsSelected = !toggleRow.IsSelected;
                CapNhatNutXacNhanHangLoat();
                e.Handled = true;
            }
            else if (phim == Key.Enter && !_vietQrXemDaXacNhan && dg_VietQR.SelectedItem is VietQrRowVM row)
            {
                _ = XacNhanSaoKeAsync([row.MaPT]);
                e.Handled = true;
            }
        }
    }

    private void XuLyPhimTabSoCai(KeyEventArgs e, Key phim)
    {
        if (phim == Key.Space) return;

        Control[] bar = [btn_SoNoTatCa, btn_SoNoKH, btn_SoNoNCC, cbo_ChonDoiTuongSoNo, dp_SoNoTu, dp_SoNoDen, btn_XoaNgaySoNo, txt_TimSoCongNo, btn_XuatCsvSoCongNo];
        int idx = Array.FindIndex(bar, c => c.IsKeyboardFocusWithin);
        if (idx >= 0)
        {
            if (phim == Key.Up)
            {
                if (bar[idx] is DatePicker activeDp) ChuanHoaNgayDatePicker(activeDp, datConTroCuoi: false);
                tab_SoCaiCongNo.Focus();
                e.Handled = true;
            }
            else if (phim == Key.Down)
            {
                if (bar[idx] is DatePicker activeDp) ChuanHoaNgayDatePicker(activeDp, datConTroCuoi: false);
                if (dg_SoCongNo.Items.Count > 0) FocusDataGridRow(dg_SoCongNo, Math.Max(0, dg_SoCongNo.SelectedIndex));
                else if (cbo_TopSoNo.IsVisible) FocusControl(cbo_TopSoNo);
                e.Handled = true;
            }
            else if (phim is Key.Left or Key.Right)
            {
                if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                {
                    if (phim == Key.Left && tb.CaretIndex > 0) return;
                    if (phim == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                }
                Control? ke = TimControlHopLe(bar, idx, phim == Key.Left ? -1 : 1);
                if (bar[idx] is DatePicker activeDp) ChuanHoaNgayDatePicker(activeDp, datConTroCuoi: ke is null);
                if (ke is not null) { FocusControl(ke); e.Handled = true; }
            }
            else if (phim == Key.Enter)
            {
                if (bar[idx] is ComboBox combo)
                {
                    combo.IsDropDownOpen = true;
                    e.Handled = true;
                }
                else if (bar[idx] is DatePicker dp)
                {
                    ChuanHoaNgayDatePicker(dp, datConTroCuoi: true);
                    e.Handled = true;
                }
            }
            return;
        }

        if (cbo_TopSoNo.IsKeyboardFocusWithin)
        {
            if (phim == Key.Up) { FocusControl(btn_XuatCsvSoCongNo); e.Handled = true; }
            else if (phim == Key.Down && dg_SoCongNo.Items.Count > 0) { FocusDataGridRow(dg_SoCongNo, Math.Max(0, dg_SoCongNo.SelectedIndex)); e.Handled = true; }
            else if (phim == Key.Enter) { cbo_TopSoNo.IsDropDownOpen = true; e.Handled = true; }
            return;
        }

        if (dg_SoCongNo.IsKeyboardFocusWithin)
        {
            int cur = dg_SoCongNo.SelectedIndex;
            if (phim == Key.Up)
            {
                if (cur > 0) FocusDataGridRow(dg_SoCongNo, cur - 1);
                else FocusControl(btn_SoNoTatCa);
                e.Handled = true;
            }
            else if (phim == Key.Down && cur < dg_SoCongNo.Items.Count - 1)
            {
                FocusDataGridRow(dg_SoCongNo, cur + 1);
                e.Handled = true;
            }
        }
    }
}
