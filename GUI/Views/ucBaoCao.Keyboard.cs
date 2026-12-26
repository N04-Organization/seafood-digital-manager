using System.Windows.Controls;
using System.Windows.Input;

namespace GUI.Views;

/// <summary>
/// Điều hướng bàn phím 4 chiều tách riêng cho ucBaoCao.
/// </summary>
public partial class ucBaoCao
{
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

    private void UcBaoCao_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (dp_TuNgay.IsDropDownOpen || dp_DenNgay.IsDropDownOpen) return;
        if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter)) return;

        Control[] headerBar = [btn_KyHomNay, btn_Ky7Ngay, btn_KyThangNay, btn_KyTatCa, dp_TuNgay, dp_DenNgay, btn_InBaoCao, btn_XuatCsv];
        int hIdx = Array.FindIndex(headerBar, c => c.IsKeyboardFocusWithin);
        if (hIdx >= 0)
        {
            if (e.Key == Key.Down)
            {
                if (headerBar[hIdx] is DatePicker dp) ChuanHoaNgayDatePicker(dp, false);
                if (tab_BaoCao.SelectedItem is TabItem active) active.Focus();
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                {
                    if (e.Key == Key.Left && tb.CaretIndex > 0) return;
                    if (e.Key == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                }
                Control? ke = TimControlHopLe(headerBar, hIdx, e.Key == Key.Left ? -1 : 1);
                if (headerBar[hIdx] is DatePicker dp) ChuanHoaNgayDatePicker(dp, ke is null);
                if (ke is not null) { FocusControl(ke); e.Handled = true; }
            }
            return;
        }

        TabItem[] tabs = [tab_PnL, tab_TopVaTonKho];
        int tabIdx = Array.FindIndex(tabs, t => t.IsFocused);
        if (tabIdx >= 0)
        {
            if (e.Key == Key.Up) { btn_KyHomNay.Focus(); e.Handled = true; }
            else if (e.Key == Key.Left && tabIdx > 0) { tab_BaoCao.SelectedIndex = tabIdx - 1; tabs[tabIdx - 1].Focus(); e.Handled = true; }
            else if (e.Key == Key.Right && tabIdx < tabs.Length - 1) { tab_BaoCao.SelectedIndex = tabIdx + 1; tabs[tabIdx + 1].Focus(); e.Handled = true; }
            else if (e.Key == Key.Down)
            {
                if (tab_BaoCao.SelectedItem == tab_PnL && dg_PnLNgay.Items.Count > 0)
                    FocusDataGridRow(dg_PnLNgay, Math.Max(0, dg_PnLNgay.SelectedIndex));
                else if (tab_BaoCao.SelectedItem == tab_TopVaTonKho)
                    FocusControl(txt_TimTopSP);
                e.Handled = true;
            }
        }
    }
}
