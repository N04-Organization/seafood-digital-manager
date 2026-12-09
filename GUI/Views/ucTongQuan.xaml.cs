using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GUI.BLL;
using GUI.DTO;

namespace GUI.Views;

public partial class ucTongQuan : UserControl
{
    private int _phienBanDaNap = -1;
    private readonly Border[] _kpiCards;

    public ucTongQuan()
    {
        InitializeComponent();

        _kpiCards = [bd_Kpi1, bd_Kpi2, bd_Kpi3, bd_Kpi4];
        Loaded += ucTongQuan_Loaded;
        Unloaded += ucTongQuan_Unloaded;
        PreviewKeyDown += UcTongQuan_PreviewKeyDown;

        NapDuLieuDieuHanh();
    }

    private void ucTongQuan_Loaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
        KhoDuLieuChung.DuLieuThayDoi += KhoDuLieuChung_DuLieuThayDoi;

        if (_phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
        {
            NapDuLieuDieuHanh();
        }

        Dispatcher.BeginInvoke(() => bd_Kpi1.Focus());
    }

    private void ucTongQuan_Unloaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
    }

    private void KhoDuLieuChung_DuLieuThayDoi()
    {
        NapDuLieuDieuHanh();
    }

    private void NapDuLieuDieuHanh()
    {
        List<CanhBaoTonKhoDTO> canhBaoTon = KhoDuLieuChung.LayDanhSachCanhBaoTonKho();
        List<ChoDuyetHoanHangDTO> choDuyetHoan = KhoDuLieuChung.LayDanhSachChoDuyetHoanHang();

        dg_CanhBaoTonKho.ItemsSource = canhBaoTon;
        dg_ChoDuyetHoanHang.ItemsSource = choDuyetHoan;
        ic_DoanhThuNhom.ItemsSource = KhoDuLieuChung.LayThongKeDoanhThuTheoNhom();

        lbl_DoanhThuHomNay.Text = $"{KhoDuLieuChung.DoanhThuHomNay:N0} đ";
        lbl_ChiTietDonHomNay.Text = $"{KhoDuLieuChung.SoDonBanLeHomNay} đơn bán lẻ • {KhoDuLieuChung.SoDonBanSiHomNay} đơn sỉ";
        lbl_DonSiDangGiao.Text = $"{KhoDuLieuChung.SoDonSiDangGiao} phiếu";

        lbl_BadgeTonKho.Text = canhBaoTon.Count.ToString();
        lbl_BadgeHoanHang.Text = choDuyetHoan.Count.ToString();
        lbl_SoCanhBaoTon.Text = $"{canhBaoTon.Count} mặt hàng";
        lbl_SoChoDuyetHoan.Text = $"{choDuyetHoan.Count} hóa đơn";

        _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
    }

    private List<Border> LayDanhSachThanhDoanhThu()
    {
        List<Border> rows = new();
        for (int i = 0; i < ic_DoanhThuNhom.Items.Count; i++)
        {
            if (ic_DoanhThuNhom.ItemContainerGenerator.ContainerFromIndex(i) is ContentPresenter cp &&
                VisualTreeHelper.GetChildrenCount(cp) > 0 &&
                VisualTreeHelper.GetChild(cp, 0) is Border bd)
            {
                rows.Add(bd);
            }
        }

        return rows;
    }

    private void UcTongQuan_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter))
        {
            return;
        }

        List<Border> revRows = LayDanhSachThanhDoanhThu();

        // 1. Đang focus trên 4 thẻ KPI
        int kpiIdx = Array.FindIndex(_kpiCards, c => c.IsFocused);
        if (kpiIdx >= 0)
        {
            if (e.Key == Key.Left && kpiIdx > 0)
            {
                _kpiCards[kpiIdx - 1].Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Right)
            {
                if (kpiIdx < _kpiCards.Length - 1)
                    _kpiCards[kpiIdx + 1].Focus();
                else
                    FocusDataGridRow(dg_CanhBaoTonKho, 0);
                e.Handled = true;
            }
            else if (e.Key == Key.Down && revRows.Count > 0)
            {
                revRows[0].Focus();
                e.Handled = true;
            }
            return;
        }

        // 2. Đang focus trên các thanh doanh thu nhóm
        int revIdx = revRows.FindIndex(r => r.IsFocused);
        if (revIdx >= 0)
        {
            if (e.Key == Key.Up)
            {
                if (revIdx > 0)
                    revRows[revIdx - 1].Focus();
                else
                    _kpiCards[0].Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Down && revIdx < revRows.Count - 1)
            {
                revRows[revIdx + 1].Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Right)
            {
                if (dg_ChoDuyetHoanHang.Items.Count > 0)
                    FocusDataGridRow(dg_ChoDuyetHoanHang, 0);
                else
                    FocusDataGridRow(dg_CanhBaoTonKho, 0);
                e.Handled = true;
            }
            return;
        }

        // 3. Đang focus trong bảng Cảnh báo tồn kho bể
        if (dg_CanhBaoTonKho.IsKeyboardFocusWithin)
        {
            int cur = dg_CanhBaoTonKho.SelectedIndex;
            int total = dg_CanhBaoTonKho.Items.Count;
            if (e.Key == Key.Left)
            {
                dg_CanhBaoTonKho.SelectedIndex = -1;
                _kpiCards[^1].Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Down && total > 0)
            {
                if (cur < total - 1)
                    FocusDataGridRow(dg_CanhBaoTonKho, cur + 1);
                else if (dg_ChoDuyetHoanHang.Items.Count > 0)
                {
                    dg_CanhBaoTonKho.SelectedIndex = -1;
                    FocusDataGridRow(dg_ChoDuyetHoanHang, 0);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.Up && cur > 0)
            {
                FocusDataGridRow(dg_CanhBaoTonKho, cur - 1);
                e.Handled = true;
            }
            return;
        }

        // 4. Đang focus trong bảng Chờ duyệt hoàn hàng
        if (dg_ChoDuyetHoanHang.IsKeyboardFocusWithin)
        {
            int cur = dg_ChoDuyetHoanHang.SelectedIndex;
            int total = dg_ChoDuyetHoanHang.Items.Count;
            if (e.Key == Key.Left && revRows.Count > 0)
            {
                dg_ChoDuyetHoanHang.SelectedIndex = -1;
                revRows[0].Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Up)
            {
                if (cur > 0)
                    FocusDataGridRow(dg_ChoDuyetHoanHang, cur - 1);
                else if (dg_CanhBaoTonKho.Items.Count > 0)
                {
                    dg_ChoDuyetHoanHang.SelectedIndex = -1;
                    FocusDataGridRow(dg_CanhBaoTonKho, dg_CanhBaoTonKho.Items.Count - 1);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.Down && cur < total - 1)
            {
                FocusDataGridRow(dg_ChoDuyetHoanHang, cur + 1);
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && dg_ChoDuyetHoanHang.SelectedItem is ChoDuyetHoanHangDTO don)
            {
                MoPopupThamDinh(don);
                e.Handled = true;
            }
            return;
        }

        // Nếu chưa focus vào đâu mà bấm phím mũi tên -> nhảy ngay vào thẻ KPI 1
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            bd_Kpi1.Focus();
            e.Handled = true;
        }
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

    private void dg_ChoDuyetHoanHang_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (dg_ChoDuyetHoanHang.SelectedItem is ChoDuyetHoanHangDTO don)
        {
            MoPopupThamDinh(don);
        }
    }

    private void btn_MoThamDinh_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ChoDuyetHoanHangDTO don })
        {
            MoPopupThamDinh(don);
        }
    }

    private void MoPopupThamDinh(ChoDuyetHoanHangDTO don)
    {
        winThamDinhHoanHang popup = new(don)
        {
            Owner = Window.GetWindow(this)
        };

        if (popup.ShowDialog() == true)
        {
            KhoDuLieuChung.DuyetHoanHang(don, popup.MaHuongXuLy);

            string ghiChuTon = popup.MaHuongXuLy == 1
                ? $"\nĐã cộng lại +{don.SoLuongHoanHienThi} vào tồn kho bể."
                : string.Empty;

            MessageBox.Show(
                $"Đã duyệt hoàn hàng cho {don.MaHoaDon}.\nHướng xử lý: {popup.HuongXuLyDaChon}{ghiChuTon}",
                "Hoàn tất thẩm định",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }
}
