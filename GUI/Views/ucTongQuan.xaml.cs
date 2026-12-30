using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GUI.BLL;
using GUI.DTO;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class ucTongQuan : UserControl
{
    private static readonly SolidColorBrush QuyenChuBgBrush = FreezeBrush(239, 246, 255);
    private static readonly SolidColorBrush QuyenNvBgBrush = FreezeBrush(254, 243, 199);

    private static SolidColorBrush FreezeBrush(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private int _phienBanDaNap = -1;
    private bool _dangLamMoi;
    private readonly Border[] _kpiCards;
    private readonly Button[] _quickActionButtons;

    public event Action<string>? YeuCauChuyenManHinh;

    public ucTongQuan()
    {
        InitializeComponent();

        _kpiCards = [bd_Kpi1, bd_Kpi2, bd_Kpi3, bd_Kpi4];
        _quickActionButtons = [btn_NhanhPOS, btn_NhanhThuMua, btn_NhanhNghiemThu, btn_NhanhCongNo];

        bd_Kpi1.MouseLeftButtonUp += (_, _) => YeuCauChuyenManHinh?.Invoke("DonHang_TraCuu");
        bd_Kpi2.MouseLeftButtonUp += (_, _) => YeuCauChuyenManHinh?.Invoke("DonHang_NghiemThu");
        bd_Kpi3.MouseLeftButtonUp += (_, _) => YeuCauChuyenManHinh?.Invoke("HangHoa");
        bd_Kpi4.MouseLeftButtonUp += (_, _) => YeuCauChuyenManHinh?.Invoke("DonHang_DuyetHoan");

        Loaded += ucTongQuan_Loaded;
        Unloaded += ucTongQuan_Unloaded;
        PreviewKeyDown += UcTongQuan_PreviewKeyDown;

        NapDuLieuDieuHanh();
    }

    private void ucTongQuan_Loaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
        KhoDuLieuChung.DuLieuThayDoi += KhoDuLieuChung_DuLieuThayDoi;

        ApDungPhanQuyenHienThi();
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
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(NapDuLieuDieuHanh);
            return;
        }
        NapDuLieuDieuHanh();
    }

    private void ApDungPhanQuyenHienThi()
    {
        bool isOwner = SessionContext.IsOwner;

        lbl_TieuDeKpi1.Text = isOwner ? "Doanh thu hôm nay" : "Đơn hàng hôm nay";
        bd_Kpi4.Visibility = isOwner ? Visibility.Visible : Visibility.Collapsed;
        col_Kpi4Spacer.Width = isOwner ? new GridLength(10) : new GridLength(0);
        col_Kpi4.Width = isOwner ? new GridLength(1, GridUnitType.Star) : new GridLength(0);

        lbl_TieuDeBieuDoTon.Text = isOwner
            ? "Cơ cấu tồn kho & giá trị vốn theo nhóm hàng"
            : "Cơ cấu tồn kho (kg) theo nhóm hàng";

        bd_CardHoanHang.Visibility = isOwner ? Visibility.Visible : Visibility.Collapsed;
        row_HoanHangSpacer.Height = isOwner ? new GridLength(12) : new GridLength(0);
        row_HoanHang.Height = isOwner ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        col_ThaoTacThamDinh.Visibility = isOwner ? Visibility.Visible : Visibility.Collapsed;
        lbl_PhuDeHoanHang.Text = "Bấm đúp hoặc chọn Thẩm định để duyệt hoàn theo từng mặt hàng";
    }

    private void NapDuLieuDieuHanh()
    {
        ApDungPhanQuyenHienThi();

        List<CanhBaoTonKhoDTO> canhBaoTon = KhoDuLieuChung.LayDanhSachCanhBaoTonKho();
        List<ChoDuyetHoanHangDTO> choDuyetHoan = KhoDuLieuChung.LayDanhSachChoDuyetHoanHang();
        List<DoanhThuNhomDTO> coCauNhom = KhoDuLieuChung.LayThongKeDoanhThuTheoNhom();
        List<HoaDonHomNayRowVM> donHomNay = KhoDuLieuChung.DsHoaDonHomNay
            .Select(x => new HoaDonHomNayRowVM(x))
            .ToList();

        dg_CanhBaoTonKho.ItemsSource = canhBaoTon;
        dg_ChoDuyetHoanHang.ItemsSource = choDuyetHoan;
        ic_DoanhThuNhom.ItemsSource = coCauNhom;
        dg_HoaDonHomNay.ItemsSource = donHomNay;

        bd_TrongTonKho.Visibility = canhBaoTon.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        bd_TrongHoanHang.Visibility = choDuyetHoan.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        bd_TrongDonHomNay.Visibility = donHomNay.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (SessionContext.IsOwner)
        {
            lbl_DoanhThuHomNay.Text = $"{KhoDuLieuChung.DoanhThuHomNay:N0} VNĐ";
        }
        else
        {
            int tongDon = KhoDuLieuChung.SoDonBanLeHomNay + KhoDuLieuChung.SoDonBanSiHomNay;
            lbl_DoanhThuHomNay.Text = $"{tongDon} hóa đơn";
        }
        lbl_ChiTietDonHomNay.Text = $"{KhoDuLieuChung.SoDonBanLeHomNay} đơn bán lẻ • {KhoDuLieuChung.SoDonBanSiHomNay} đơn sỉ";
        lbl_DonSiDangGiao.Text = $"{KhoDuLieuChung.SoDonSiDangGiao} phiếu";

        decimal tongKgTon = coCauNhom.Sum(x => x.TongKgDaBan);
        decimal tongVonTon = coCauNhom.Sum(x => x.DoanhThu);
        lbl_TongTonKhoBe.Text = SessionContext.IsOwner
            ? $"Tổng tồn: {tongKgTon:0.#} kg • Vốn: {tongVonTon:N0} VNĐ"
            : $"Tổng tồn: {tongKgTon:0.#} kg";

        lbl_BadgeTonKho.Text = canhBaoTon.Count.ToString();
        lbl_BadgeHoanHang.Text = choDuyetHoan.Count.ToString();
        lbl_BadgeDonHomNay.Text = $"{donHomNay.Count} đơn";
        lbl_SoCanhBaoTon.Text = $"{canhBaoTon.Count} mặt hàng";
        lbl_SoChoDuyetHoan.Text = $"{choDuyetHoan.Count} hóa đơn";

        _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
    }

    private async void btn_LamMoiTongQuan_Click(object sender, RoutedEventArgs e)
    {
        if (_dangLamMoi) return;
        _dangLamMoi = true;
        btn_LamMoiTongQuan.IsEnabled = false;
        try
        {
            await KhoDuLieuChung.NapTuApiAsync();
            NapDuLieuDieuHanh();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể làm mới số liệu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangLamMoi = false;
            btn_LamMoiTongQuan.IsEnabled = true;
        }
    }

    private void btn_NhanhPOS_Click(object sender, RoutedEventArgs e) => YeuCauChuyenManHinh?.Invoke("POS");
    private void btn_NhanhThuMua_Click(object sender, RoutedEventArgs e) => YeuCauChuyenManHinh?.Invoke("ThuMua");
    private void btn_NhanhNghiemThu_Click(object sender, RoutedEventArgs e) => YeuCauChuyenManHinh?.Invoke("DonHang_NghiemThu");
    private void btn_NhanhCongNo_Click(object sender, RoutedEventArgs e) => YeuCauChuyenManHinh?.Invoke("CongNo");
    private void btn_XemTatCaDon_Click(object sender, RoutedEventArgs e) => YeuCauChuyenManHinh?.Invoke("DonHang_TraCuu");

    private void dg_HoaDonHomNay_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (dg_HoaDonHomNay.SelectedItem is HoaDonHomNayRowVM)
        {
            YeuCauChuyenManHinh?.Invoke("DonHang_TraCuu");
        }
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

    private void FocusBangCotPhai()
    {
        if (dg_CanhBaoTonKho.Items.Count > 0)
            FocusDataGridRow(dg_CanhBaoTonKho, Math.Max(0, dg_CanhBaoTonKho.SelectedIndex));
        else if (dg_ChoDuyetHoanHang.Items.Count > 0)
            FocusDataGridRow(dg_ChoDuyetHoanHang, Math.Max(0, dg_ChoDuyetHoanHang.SelectedIndex));
    }

    private void UcTongQuan_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        Key phim = e.Key switch
        {
            Key.System => e.SystemKey,
            Key.ImeProcessed => e.ImeProcessedKey,
            Key.DeadCharProcessed => e.DeadCharProcessedKey,
            _ => e.Key
        };

        if (phim is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter))
        {
            return;
        }

        List<Border> revRows = LayDanhSachThanhDoanhThu();

        // 1. Đang focus trên 4 thẻ KPI
        int kpiIdx = Array.FindIndex(_kpiCards, c => c.IsFocused);
        if (kpiIdx >= 0)
        {
            if (phim == Key.Left && kpiIdx > 0)
            {
                _kpiCards[kpiIdx - 1].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Right)
            {
                if (kpiIdx < _kpiCards.Length - 1)
                    _kpiCards[kpiIdx + 1].Focus();
                else
                    FocusBangCotPhai();
                e.Handled = true;
            }
            else if (phim == Key.Down)
            {
                _quickActionButtons[kpiIdx].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Enter)
            {
                string target = kpiIdx switch
                {
                    0 => "DonHang_TraCuu",
                    1 => "DonHang_NghiemThu",
                    2 => "HangHoa",
                    _ => "DonHang_DuyetHoan"
                };
                YeuCauChuyenManHinh?.Invoke(target);
                e.Handled = true;
            }
            return;
        }

        // 2. Đang focus trên 4 nút Thao tác nhanh
        int qaIdx = Array.FindIndex(_quickActionButtons, b => b.IsFocused);
        if (qaIdx >= 0)
        {
            if (phim == Key.Left && qaIdx > 0)
            {
                _quickActionButtons[qaIdx - 1].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Right)
            {
                if (qaIdx < _quickActionButtons.Length - 1)
                    _quickActionButtons[qaIdx + 1].Focus();
                else
                    FocusBangCotPhai();
                e.Handled = true;
            }
            else if (phim == Key.Up)
            {
                _kpiCards[qaIdx].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Down)
            {
                if (revRows.Count > 0)
                    revRows[0].Focus();
                else if (dg_HoaDonHomNay.Items.Count > 0)
                    FocusDataGridRow(dg_HoaDonHomNay, Math.Max(0, dg_HoaDonHomNay.SelectedIndex));
                e.Handled = true;
            }
            return;
        }

        // 3. Đang focus trên các thanh cơ cấu tồn bể
        int revIdx = revRows.FindIndex(r => r.IsFocused);
        if (revIdx >= 0)
        {
            if (phim == Key.Up)
            {
                if (revIdx > 0)
                    revRows[revIdx - 1].Focus();
                else
                    _quickActionButtons[0].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Down)
            {
                if (revIdx < revRows.Count - 1)
                    revRows[revIdx + 1].Focus();
                else if (dg_HoaDonHomNay.Items.Count > 0)
                    FocusDataGridRow(dg_HoaDonHomNay, Math.Max(0, dg_HoaDonHomNay.SelectedIndex));
                e.Handled = true;
            }
            else if (phim == Key.Right)
            {
                FocusBangCotPhai();
                e.Handled = true;
            }
            else if (phim == Key.Enter)
            {
                YeuCauChuyenManHinh?.Invoke("HangHoa");
                e.Handled = true;
            }
            return;
        }

        // 4. Đang focus trong bảng Hóa đơn phát sinh hôm nay
        if (dg_HoaDonHomNay.IsKeyboardFocusWithin)
        {
            int cur = dg_HoaDonHomNay.SelectedIndex;
            int total = dg_HoaDonHomNay.Items.Count;
            if (phim == Key.Up)
            {
                if (cur > 0)
                    FocusDataGridRow(dg_HoaDonHomNay, cur - 1);
                else if (revRows.Count > 0)
                    revRows[^1].Focus();
                else
                    _quickActionButtons[0].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Down && cur < total - 1)
            {
                FocusDataGridRow(dg_HoaDonHomNay, cur + 1);
                e.Handled = true;
            }
            else if (phim == Key.Right)
            {
                FocusBangCotPhai();
                e.Handled = true;
            }
            else if (phim == Key.Enter && dg_HoaDonHomNay.SelectedItem is HoaDonHomNayRowVM)
            {
                YeuCauChuyenManHinh?.Invoke("DonHang_TraCuu");
                e.Handled = true;
            }
            return;
        }

        // 5. Đang focus trong bảng Cảnh báo tồn kho bể
        if (dg_CanhBaoTonKho.IsKeyboardFocusWithin)
        {
            int cur = dg_CanhBaoTonKho.SelectedIndex;
            int total = dg_CanhBaoTonKho.Items.Count;
            if (phim == Key.Left)
            {
                dg_CanhBaoTonKho.SelectedIndex = -1;
                _kpiCards[^1].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Down && total > 0)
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
            else if (phim == Key.Up && cur > 0)
            {
                FocusDataGridRow(dg_CanhBaoTonKho, cur - 1);
                e.Handled = true;
            }
            else if (phim == Key.Enter && dg_CanhBaoTonKho.SelectedItem is CanhBaoTonKhoDTO)
            {
                YeuCauChuyenManHinh?.Invoke("HangHoa");
                e.Handled = true;
            }
            return;
        }

        // 6. Đang focus trong bảng Chờ duyệt hoàn hàng
        if (dg_ChoDuyetHoanHang.IsKeyboardFocusWithin)
        {
            int cur = dg_ChoDuyetHoanHang.SelectedIndex;
            int total = dg_ChoDuyetHoanHang.Items.Count;
            if (phim == Key.Left)
            {
                dg_ChoDuyetHoanHang.SelectedIndex = -1;
                if (revRows.Count > 0) revRows[0].Focus();
                else _kpiCards[^1].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Up)
            {
                if (cur > 0)
                    FocusDataGridRow(dg_ChoDuyetHoanHang, cur - 1);
                else if (dg_CanhBaoTonKho.Items.Count > 0)
                {
                    dg_ChoDuyetHoanHang.SelectedIndex = -1;
                    FocusDataGridRow(dg_CanhBaoTonKho, dg_CanhBaoTonKho.Items.Count - 1);
                }
                else
                {
                    dg_ChoDuyetHoanHang.SelectedIndex = -1;
                    _kpiCards[^1].Focus();
                }
                e.Handled = true;
            }
            else if (phim == Key.Down && cur < total - 1)
            {
                FocusDataGridRow(dg_ChoDuyetHoanHang, cur + 1);
                e.Handled = true;
            }
            else if (phim == Key.Enter && dg_ChoDuyetHoanHang.SelectedItem is ChoDuyetHoanHangDTO don)
            {
                if (SessionContext.IsOwner)
                    _ = MoPopupThamDinhAsync(don);
                e.Handled = true;
            }
            return;
        }

        // Nếu chưa focus vào đâu mà bấm phím mũi tên -> nhảy ngay vào thẻ KPI 1
        if (phim is Key.Left or Key.Right or Key.Up or Key.Down)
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

    private async void dg_ChoDuyetHoanHang_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (dg_ChoDuyetHoanHang.SelectedItem is ChoDuyetHoanHangDTO don && SessionContext.IsOwner)
        {
            await MoPopupThamDinhAsync(don);
        }
    }

    private async void btn_MoThamDinh_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ChoDuyetHoanHangDTO don })
        {
            await MoPopupThamDinhAsync(don);
        }
    }

    private async Task MoPopupThamDinhAsync(ChoDuyetHoanHangDTO don)
    {
        if (!SessionContext.IsOwner)
        {
            MessageBox.Show("Chỉ Chủ sở hữu mới có quyền phê duyệt hoặc từ chối hàng hoàn.", "Phân quyền", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            HoaDonDetailDto detail = await ApiClient.Instance.GetOrderDetailAsync(don.MaHD);
            List<ChiTietHoaDonDto> dongHoan = detail.ChiTiet.Where(x => x.SoLuongHoan > 0m).ToList();
            if (dongHoan.Count == 0)
            {
                MessageBox.Show("Hóa đơn này không còn dòng hàng hoàn nào chờ duyệt.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                await KhoDuLieuChung.NapTuApiAsync();
                return;
            }

            List<MatHangDTO> dsMaThanhLy = KhoDuLieuChung.DsMatHang
                .Where(m => m.DangKinhDoanh && m.GiaNhapGanNhat > 0m)
                .ToList();

            winThamDinhHoanHang popup = new(don, dongHoan, dsMaThanhLy)
            {
                Owner = Window.GetWindow(this)
            };

            if (popup.ShowDialog() != true) return;

            if (popup.LaTuChoiNghiemThu)
            {
                await ApiClient.Instance.RejectInspectionAsync(don.MaHD, popup.GhiChuThamDinh);
                await KhoDuLieuChung.NapTuApiAsync();
                MessageBox.Show($"Đã từ chối nghiệm thu đơn {don.MaHoaDon} và trả về trạng thái Đang giao.", "Đã từ chối", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            await ApiClient.Instance.ApproveReturnAsync(don.MaHD, new DuyetHoanHangRequest(
                DaThanhToanChot: null,
                HinhThucTTChot: null,
                GhiChuDuyet: string.IsNullOrWhiteSpace(popup.GhiChuThamDinh) ? null : popup.GhiChuThamDinh,
                DanhSachXuLy: popup.KetQuaXuLy));

            await KhoDuLieuChung.NapTuApiAsync();
            MessageBox.Show(
                $"Đã duyệt hoàn hàng cho {don.MaHoaDon}!\n{popup.HuongXuLyDaChon}\nTồn kho, Sổ cái Thẻ kho & Công nợ đã được chốt đồng bộ.",
                "Hoàn tất thẩm định",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể duyệt hoàn hàng", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}

public sealed class HoaDonHomNayRowVM
{
    private static readonly Brush SiBg = Freeze(237, 233, 254);
    private static readonly Brush SiFg = Freeze(109, 40, 217);
    private static readonly Brush LeBg = Freeze(224, 242, 254);
    private static readonly Brush LeFg = Freeze(3, 105, 161);

    private static readonly Brush Tt1Bg = Freeze(255, 247, 237);
    private static readonly Brush Tt1Fg = Freeze(194, 65, 12);
    private static readonly Brush Tt2Bg = Freeze(254, 243, 199);
    private static readonly Brush Tt2Fg = Freeze(180, 83, 9);
    private static readonly Brush Tt3Bg = Freeze(220, 252, 231);
    private static readonly Brush Tt3Fg = Freeze(21, 128, 61);
    private static readonly Brush Tt4Bg = Freeze(254, 226, 226);
    private static readonly Brush Tt4Fg = Freeze(185, 28, 28);

    private static Brush Freeze(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public string SoHoaDon { get; }
    public string TenKH { get; }
    public string LoaiDon { get; }
    public DateTime NgayLap { get; }
    public decimal TongTien { get; }
    public byte TrangThai { get; }

    public string GioLapHienThi => NgayLap.ToString("HH:mm");
    public string LoaiDonHienThi => LoaiDon == "BanSi" ? "Bán sỉ" : "Bán lẻ";
    public Brush LoaiDonBg => LoaiDon == "BanSi" ? SiBg : LeBg;
    public Brush LoaiDonFg => LoaiDon == "BanSi" ? SiFg : LeFg;
    public string TongTienHienThi => $"{TongTien:N0} VNĐ";

    public string TrangThaiHienThi => TrangThai switch
    {
        1 => "Đang giao",
        2 => "Chờ duyệt hoàn",
        3 => "Hoàn tất",
        4 => "Đã hủy",
        _ => "Khác"
    };

    public Brush TrangThaiBg => TrangThai switch
    {
        1 => Tt1Bg,
        2 => Tt2Bg,
        3 => Tt3Bg,
        _ => Tt4Bg
    };

    public Brush TrangThaiFg => TrangThai switch
    {
        1 => Tt1Fg,
        2 => Tt2Fg,
        3 => Tt3Fg,
        _ => Tt4Fg
    };

    public HoaDonHomNayRowVM(HoaDonSummaryDto dto)
    {
        SoHoaDon = dto.SoHoaDon;
        TenKH = dto.TenKH;
        LoaiDon = dto.LoaiDon;
        NgayLap = dto.NgayLap;
        TongTien = dto.TongTien;
        TrangThai = dto.TrangThai;
    }
}
