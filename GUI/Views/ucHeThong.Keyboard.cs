using System.Windows.Controls;
using System.Windows.Input;

namespace GUI.Views;

/// <summary>
/// Tách riêng điều hướng bàn phím 4 chiều của ucHeThong theo nguyên tắc Single Responsibility.
/// </summary>
public partial class ucHeThong
{
    private static void FocusControl(Control ctrl)
    {
        ctrl.Focus();
        if (ctrl is TextBox tb)
            tb.CaretIndex = tb.Text.Length;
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

    private void FocusNoiDungDauTabHienTai()
    {
        if (tab_HeThong.SelectedItem == tab_TaiKhoan) FocusControl(txt_TimUser);
        else if (tab_HeThong.SelectedItem == tab_BackupRestore) FocusControl(txt_GhiChuBackup);
        else if (tab_HeThong.SelectedItem == tab_CauHinh) FocusControl(txt_CfgTenCuaHang);
        else if (tab_HeThong.SelectedItem == tab_NhatKy) FocusControl(txt_TimAudit);
    }

    private void UcHeThong_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (cbo_LocVaiTroUser.IsDropDownOpen || cbo_NganHang.IsDropDownOpen || cbo_KhoGiayIn.IsDropDownOpen
            || cbo_AuditPhanHe.IsDropDownOpen || cbo_AuditMucDo.IsDropDownOpen)
        {
            return;
        }

        if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter))
            return;

        TabItem[] tabs = [tab_TaiKhoan, tab_BackupRestore, tab_CauHinh, tab_NhatKy];
        int tabIdx = Array.FindIndex(tabs, t => t.IsFocused);
        if (tabIdx >= 0)
        {
            if (e.Key == Key.Left && tabIdx > 0)
            {
                tab_HeThong.SelectedIndex = tabIdx - 1;
                tabs[tabIdx - 1].Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Right && tabIdx < tabs.Length - 1)
            {
                tab_HeThong.SelectedIndex = tabIdx + 1;
                tabs[tabIdx + 1].Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Down)
            {
                FocusNoiDungDauTabHienTai();
                e.Handled = true;
            }
            return;
        }

        if (tab_HeThong.SelectedItem == tab_TaiKhoan)
            XuLyPhimTabTaiKhoan(e);
        else if (tab_HeThong.SelectedItem == tab_BackupRestore)
            XuLyPhimTabBackup(e);
        else if (tab_HeThong.SelectedItem == tab_CauHinh)
            XuLyPhimTabCauHinh(e);
    }

    private void XuLyPhimTabTaiKhoan(KeyEventArgs e)
    {
        Control[] toolbar = [txt_TimUser, btn_LocTatCa, btn_LocHoatDong, btn_LocDaKhoa, cbo_LocVaiTroUser, btn_XemQuyenVaiTro, btn_TaiUser, btn_TaoMoiUser];
        int idx = Array.FindIndex(toolbar, c => c.IsKeyboardFocusWithin);
        if (idx >= 0)
        {
            if (e.Key == Key.Up) { tab_TaiKhoan.Focus(); e.Handled = true; }
            else if (e.Key == Key.Down && dg_NguoiDung.Items.Count > 0)
            {
                FocusDataGridRow(dg_NguoiDung, Math.Max(0, dg_NguoiDung.SelectedIndex));
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                if (FocusControlNgang(toolbar, idx, e.Key)) e.Handled = true;
            }
            return;
        }

        if (dg_NguoiDung.IsKeyboardFocusWithin && Keyboard.FocusedElement is not Button)
        {
            int cur = dg_NguoiDung.SelectedIndex;
            if (e.Key == Key.Up)
            {
                if (cur > 0) FocusDataGridRow(dg_NguoiDung, cur - 1);
                else FocusControl(txt_TimUser);
                e.Handled = true;
            }
            else if (e.Key == Key.Down && cur < dg_NguoiDung.Items.Count - 1)
            {
                FocusDataGridRow(dg_NguoiDung, cur + 1);
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && dg_NguoiDung.SelectedItem is NguoiDungRowVM row)
            {
                _ = MoPopupTaiKhoanAsync(row.Goc, false);
                e.Handled = true;
            }
        }
    }

    private void XuLyPhimTabBackup(KeyEventArgs e)
    {
        Control[] topRow = [btn_CauHinhLanTab2, btn_KiemTraKetNoi, btn_TaiThongTinSql];
        int tIdx = Array.FindIndex(topRow, c => c.IsKeyboardFocusWithin);
        if (tIdx >= 0)
        {
            if (e.Key == Key.Up) { tab_BackupRestore.Focus(); e.Handled = true; }
            else if (e.Key == Key.Down) { FocusControl(txt_GhiChuBackup); e.Handled = true; }
            else if (e.Key is Key.Left or Key.Right && FocusControlNgang(topRow, tIdx, e.Key)) e.Handled = true;
            return;
        }

        Control[] midInputs = [txt_GhiChuBackup, txt_DuongDanRestore, btn_ChonTepRestore];
        int mIdx = Array.FindIndex(midInputs, c => c.IsKeyboardFocusWithin);
        if (mIdx >= 0)
        {
            if (e.Key == Key.Up) { btn_TaiThongTinSql.Focus(); e.Handled = true; }
            else if (e.Key == Key.Down)
            {
                FocusControl(mIdx == 0 ? btn_ThucHienBackup : (btn_ThucHienRestore.IsEnabled ? btn_ThucHienRestore : btn_ThucHienBackup));
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right && FocusControlNgang(midInputs, mIdx, e.Key)) e.Handled = true;
            return;
        }

        Control[] actionRow = [btn_ThucHienBackup, btn_ThucHienRestore];
        int aIdx = Array.FindIndex(actionRow, c => c.IsKeyboardFocusWithin);
        if (aIdx >= 0)
        {
            if (e.Key == Key.Up) { FocusControl(aIdx == 0 ? txt_GhiChuBackup : txt_DuongDanRestore); e.Handled = true; }
            else if (e.Key == Key.Down && dg_DanhSachBackup.Items.Count > 0)
            {
                FocusDataGridRow(dg_DanhSachBackup, Math.Max(0, dg_DanhSachBackup.SelectedIndex));
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right && FocusControlNgang(actionRow, aIdx, e.Key)) e.Handled = true;
        }
    }

    private void XuLyPhimTabCauHinh(KeyEventArgs e)
    {
        Control[][] rows =
        [
            [txt_CfgTenCuaHang, txt_CfgMaSoThue],
            [txt_CfgSdt, txt_CfgDiaChi],
            [cbo_NganHang],
            [txt_CfgSoTaiKhoan, txt_CfgChuTaiKhoan],
            [cbo_KhoGiayIn, chk_InKemVietQR],
            [txt_CfgMauNoiDungCK, txt_CfgCauChao],
            [btn_HuyThayDoiCauHinh, btn_LuuCauHinh]
        ];

        for (int r = 0; r < rows.Length; r++)
        {
            int c = Array.FindIndex(rows[r], ctrl => ctrl.IsKeyboardFocusWithin);
            if (c < 0) continue;

            if (e.Key == Key.Up)
            {
                if (r == 0) tab_CauHinh.Focus();
                else FocusControl(rows[r - 1][Math.Min(c, rows[r - 1].Length - 1)]);
                e.Handled = true;
            }
            else if (e.Key == Key.Down && r < rows.Length - 1)
            {
                Control target = rows[r + 1][Math.Min(c, rows[r + 1].Length - 1)];
                if (target.IsEnabled) FocusControl(target);
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right && FocusControlNgang(rows[r], c, e.Key))
            {
                e.Handled = true;
            }
            return;
        }
    }
}
