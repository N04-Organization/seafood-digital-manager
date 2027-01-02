using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GUI.BLL;
using GUI.DTO;
using GUI.Services;
using GUI.Views.Popups;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class ucDonHang : UserControl
{
    private List<HoaDonRowView> _dsHoaDon = new();
    private List<HoaDonPendingRowView> _dsChoXuLyGoc = new();
    private byte _locTrangThaiChoXuLy = 1;
    private bool _daChonChipChoXuLy;
    private bool _chiLocDonConNo;
    private readonly ObservableCollection<NghiemThuLineItem> _dsChiTietNghiemThu = new();
    private bool _daKhoiTao;
    private bool _dangNapBoLoc;
    private bool _dangTaiDuLieu;
    private bool _dangHuyDon;
    private bool _dangNghiemThu;
    private bool _dangDuyetHoan;
    private int _phienBanDaNap = -1;
    private long? _maHDCanChonSauKhiTai;

    public ucDonHang()
    {
        InitializeComponent();
        dg_ChiTietNghiemThu.ItemsSource = _dsChiTietNghiemThu;
        PreviewKeyDown += UcDonHang_PreviewKeyDown;
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        ApDungPhanQuyenUi();

        if (!_daKhoiTao)
        {
            _daKhoiTao = true;
            _dangNapBoLoc = true;

            dtp_TuNgay.SelectedDate = null;
            dtp_DenNgay.SelectedDate = null;

            cbo_LoaiDon.ItemsSource = new List<KeyValuePair<string, string>>
            {
                new("ALL", "Tất cả loại đơn"),
                new("BanLe", "Bán lẻ (POS)"),
                new("BanSi", "Bán sỉ (Giao)")
            };
            cbo_LoaiDon.DisplayMemberPath = "Value";
            cbo_LoaiDon.SelectedValuePath = "Key";
            cbo_LoaiDon.SelectedIndex = 0;

            cbo_TrangThai.ItemsSource = new List<KeyValuePair<string, string>>
            {
                new("ALL", "Tất cả trạng thái"),
                new("1", "Đang giao / Chờ nghiệm thu"),
                new("2", "Chờ duyệt hoàn"),
                new("3", "Hoàn tất"),
                new("4", "Đã hủy")
            };
            cbo_TrangThai.DisplayMemberPath = "Value";
            cbo_TrangThai.SelectedValuePath = "Key";
            cbo_TrangThai.SelectedIndex = 0;

            cbo_HinhThucTTNghiemThu.ItemsSource = new List<KeyValuePair<string, string>>
            {
                new(PaymentMethods.TienMat, "Tiền mặt"),
                new(PaymentMethods.VietQR, "Chuyển khoản"),
                new(PaymentMethods.GhiNo, "Ghi nợ khách sỉ")
            };
            cbo_HinhThucTTNghiemThu.DisplayMemberPath = "Value";
            cbo_HinhThucTTNghiemThu.SelectedValuePath = "Key";
            cbo_HinhThucTTNghiemThu.SelectedIndex = 0;

            _dangNapBoLoc = false;
        }

        if (_phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
            await TaiToanBoDuLieuAsync();
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (tab_DonHang.SelectedItem is TabItem active) active.Focus();
        });
    }

    private void ApDungPhanQuyenUi()
    {
        bool laChu = SessionContext.IsOwner;

        // RBAC lớp UI: Chỉ Chủ sở hữu mới thấy Giá vốn, Lãi gộp, nút Hủy đơn & mục Chờ duyệt hoàn
        Visibility quyenChu = laChu ? Visibility.Visible : Visibility.Collapsed;
        col_GiaVon.Visibility = quyenChu;
        col_LaiGop.Visibility = quyenChu;
        lbl_TomTatLaiGop.Visibility = quyenChu;
        btn_HuyHoaDon.Visibility = quyenChu;

        // Nhân viên chỉ xử lý đơn Đang giao (Nghiệm thu), ẩn hẳn chip & thao tác Duyệt hoàn
        btn_LocChoDuyetHoan.Visibility = quyenChu;
        btn_LocChoNghiemThu.Visibility = quyenChu;
        if (!laChu)
        {
            _locTrangThaiChoXuLy = 1;
            tab_ChoXuLy.Header = "Nghiệm thu đơn sỉ";
        }
    }

    private async Task TaiToanBoDuLieuAsync()
    {
        if (!SessionContext.IsAuthenticated || _dangTaiDuLieu) return;

        _dangTaiDuLieu = true;
        try
        {
            DateTime? tu = dtp_TuNgay.SelectedDate;
            DateTime? den = dtp_DenNgay.SelectedDate;

            Task<List<HoaDonSummaryDto>> taskOrders = ApiClient.Instance.GetOrdersAsync(tu, den);
            Task<List<HoaDonChoXuLyDto>> taskPending = ApiClient.Instance.GetPendingOrdersAsync();
            await Task.WhenAll(taskOrders, taskPending);

            _dsHoaDon = taskOrders.Result.Select(x => new HoaDonRowView(x)).ToList();
            int soDonConNo = _dsHoaDon.Count(x => x.ConNo > 0m);
            btn_LocConNo.Content = $"Còn nợ ({soDonConNo})";
            List<HoaDonPendingRowView> allPending = taskPending.Result.Select(x => new HoaDonPendingRowView(x)).ToList();

            // Nhân viên chỉ thấy đơn Đang giao (TrangThai = 1), không thấy đơn Chờ duyệt hoàn (TrangThai = 2)
            _dsChoXuLyGoc = SessionContext.IsOwner
                ? allPending
                : allPending.Where(x => x.TrangThai == 1).ToList();

            int soNghiemThu = _dsChoXuLyGoc.Count(x => x.TrangThai == 1);
            int soDuyetHoan = _dsChoXuLyGoc.Count(x => x.TrangThai == 2);
            btn_LocChoNghiemThu.Content = $"Chờ nghiệm thu ({soNghiemThu})";
            btn_LocChoDuyetHoan.Content = $"Chờ duyệt hoàn ({soDuyetHoan})";
            if (SessionContext.IsOwner && !_daChonChipChoXuLy)
                _locTrangThaiChoXuLy = soDuyetHoan > 0 ? (byte)2 : (byte)1;
            CapNhatTrangThaiChipChoXuLy();
            tab_ChoXuLy.Header = SessionContext.IsOwner
                ? (_dsChoXuLyGoc.Count > 0 ? $"Đơn sỉ chờ xử lý ({_dsChoXuLyGoc.Count})" : "Đơn sỉ chờ xử lý")
                : (soNghiemThu > 0 ? $"Nghiệm thu đơn sỉ ({soNghiemThu})" : "Nghiệm thu đơn sỉ");

            ApDungLocHoaDon();
            ApDungLocChoXuLy();
            _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
        }
        catch (Exception ex)
        {
            lbl_TieuDeChiTietHD.Text = $"Không tải được dữ liệu đơn hàng: {ex.Message}";
        }
        finally
        {
            _dangTaiDuLieu = false;
        }
    }

    private void CapNhatTrangThaiChipChoXuLy()
    {
        btn_LocChoNghiemThu.Tag = _locTrangThaiChoXuLy == 1 ? "Active" : null;
        btn_LocChoDuyetHoan.Tag = _locTrangThaiChoXuLy == 2 ? "Active" : null;
    }

    private void btn_LocChoXuLy_Click(object sender, RoutedEventArgs e)
    {
        _daChonChipChoXuLy = true;
        if (sender == btn_LocChoNghiemThu) _locTrangThaiChoXuLy = 1;
        else if (sender == btn_LocChoDuyetHoan) _locTrangThaiChoXuLy = 2;

        CapNhatTrangThaiChipChoXuLy();
        ApDungLocChoXuLy();
    }

    private void ApDungLocChoXuLy()
    {
        IEnumerable<HoaDonPendingRowView> q = _dsChoXuLyGoc.Where(x => x.TrangThai == _locTrangThaiChoXuLy);

        bool laCheDoDuyetHoan = SessionContext.IsOwner && _locTrangThaiChoXuLy == 2;

        List<HoaDonPendingRowView> ds = q.OrderByDescending(x => x.TrangThai).ThenByDescending(x => x.NgayLap).ToList();
        dg_ChoXuLy.ItemsSource = ds;
        bd_TrongChoXuLy.Visibility = ds.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (ds.Count > 0)
        {
            if (_maHDCanChonSauKhiTai.HasValue)
            {
                long maCanChon = _maHDCanChonSauKhiTai.Value;
                _maHDCanChonSauKhiTai = null;
                HoaDonPendingRowView? target = ds.FirstOrDefault(x => x.MaHD == maCanChon);
                if (target is not null)
                {
                    dg_ChoXuLy.SelectedItem = target;
                    dg_ChoXuLy.ScrollIntoView(target);
                }
                else
                {
                    dg_ChoXuLy.SelectedIndex = 0;
                }
            }
            else
            {
                dg_ChoXuLy.SelectedIndex = 0;
            }
        }
        else
        {
            _dsChiTietNghiemThu.Clear();
            dg_ChiTietHoan.ItemsSource = null;
            dg_ChiTietNghiemThu.Visibility = Visibility.Visible;
            dg_ChiTietHoan.Visibility = Visibility.Collapsed;
            pnl_ThanhNghiemThu.Visibility = Visibility.Visible;
            pnl_ThanhNghiemThu.IsEnabled = false;
            pnl_ThanhDuyetHoan.Visibility = Visibility.Collapsed;
            lbl_TieuDeChiTietCho.Text = laCheDoDuyetHoan ? "Hiện không có đơn nào chờ duyệt hoàn." : "Hiện không có đơn nào chờ nghiệm thu.";
            lbl_TomTatNghiemThu.Text = string.Empty;
            btn_XacNhanNghiemThu.IsEnabled = false;
        }
    }

    // --- HEADER KPI CLICK ---
    public void MoTab(int tabIndex, long? chonMaHD = null)
    {
        int clamped = Math.Clamp(tabIndex, 0, tab_DonHang.Items.Count - 1);
        tab_DonHang.SelectedIndex = clamped;

        if (chonMaHD.HasValue)
        {
            _maHDCanChonSauKhiTai = chonMaHD;
            _locTrangThaiChoXuLy = 1;
            if (IsLoaded)
            {
                _ = TaiToanBoDuLieuAsync();
            }
        }
    }

    private async void tab_DonHang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source == tab_DonHang && _daKhoiTao && _phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
            await TaiToanBoDuLieuAsync();
    }

    // --- TAB 1: TRA CỨU HÓA ĐƠN ---
    private void ApDungLocHoaDon()
    {
        string loai = cbo_LoaiDon.SelectedValue as string ?? "ALL";
        string tt = cbo_TrangThai.SelectedValue as string ?? "ALL";
        string tuKhoa = txt_TimHoaDon.Text.Trim();

        IEnumerable<HoaDonRowView> query = _dsHoaDon;
        if (loai != "ALL") query = query.Where(x => string.Equals(x.LoaiDon, loai, StringComparison.OrdinalIgnoreCase));
        if (tt != "ALL" && byte.TryParse(tt, out byte maTt)) query = query.Where(x => x.TrangThai == maTt);
        if (_chiLocDonConNo) query = query.Where(x => x.ConNo > 0m);
        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            Dictionary<int, string> sdtTheoKh = KhoDuLieuChung.DsKhachHang
                .Where(k => !string.IsNullOrWhiteSpace(k.SoDienThoai))
                .ToDictionary(k => k.MaKH, k => k.SoDienThoai!);

            query = query.Where(x =>
                x.SoHoaDon.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                x.TenKH.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                (sdtTheoKh.TryGetValue(x.MaKH, out string? sdt) && sdt.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)));
        }

        List<HoaDonRowView> ketQua = query.OrderByDescending(x => x.NgayLap).ToList();
        dg_HoaDon.ItemsSource = ketQua;
        bd_TrongHoaDon.Visibility = ketQua.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (ketQua.Count > 0) dg_HoaDon.SelectedIndex = 0;
        else
        {
            dg_ChiTietHoaDon.ItemsSource = null;
            lbl_TieuDeChiTietHD.Text = "Không tìm thấy hóa đơn phù hợp.";
            lbl_ThongTinPhuHD.Text = string.Empty;
            lbl_ThongTinPhuHD.Visibility = Visibility.Collapsed;
            lbl_TomTatLaiGop.Text = string.Empty;
            btn_InLaiHoaDon.IsEnabled = false;
            btn_HuyHoaDon.IsEnabled = false;
        }
    }

    private async void BoLocNgay_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (sender is DatePicker dp && dp.IsKeyboardFocusWithin)
            DatConTroCuoiDatePicker(dp);

        if (_dangNapBoLoc || !_daKhoiTao) return;

        if (dtp_TuNgay.SelectedDate.HasValue && dtp_DenNgay.SelectedDate.HasValue
            && dtp_TuNgay.SelectedDate.Value.Date > dtp_DenNgay.SelectedDate.Value.Date)
        {
            _dangNapBoLoc = true;
            if (ReferenceEquals(sender, dtp_TuNgay))
                dtp_DenNgay.SelectedDate = dtp_TuNgay.SelectedDate.Value.Date;
            else
                dtp_TuNgay.SelectedDate = dtp_DenNgay.SelectedDate.Value.Date;
            _dangNapBoLoc = false;
        }

        await TaiToanBoDuLieuAsync();
    }

    private async void btn_LocConNo_Click(object sender, RoutedEventArgs e)
    {
        _chiLocDonConNo = !_chiLocDonConNo;
        btn_LocConNo.Tag = _chiLocDonConNo ? "Active" : null;

        if (_chiLocDonConNo && (dtp_TuNgay.SelectedDate.HasValue || dtp_DenNgay.SelectedDate.HasValue))
        {
            _dangNapBoLoc = true;
            dtp_TuNgay.SelectedDate = null;
            dtp_DenNgay.SelectedDate = null;
            _dangNapBoLoc = false;
            await TaiToanBoDuLieuAsync();
            return;
        }

        ApDungLocHoaDon();
    }

    private void BoLocHoaDon_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_dangNapBoLoc) ApDungLocHoaDon();
    }

    private void txt_TimHoaDon_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimHD.Visibility = string.IsNullOrEmpty(txt_TimHoaDon.Text) ? Visibility.Visible : Visibility.Collapsed;
        if (!_dangNapBoLoc) ApDungLocHoaDon();
    }

    private async void btn_DatLaiLocHD_Click(object sender, RoutedEventArgs e)
    {
        _dangNapBoLoc = true;
        dtp_TuNgay.SelectedDate = null;
        dtp_DenNgay.SelectedDate = null;
        cbo_LoaiDon.SelectedIndex = 0;
        cbo_TrangThai.SelectedIndex = 0;
        _chiLocDonConNo = false;
        btn_LocConNo.Tag = null;
        txt_TimHoaDon.Text = string.Empty;
        _dangNapBoLoc = false;
        await TaiToanBoDuLieuAsync();
    }

    private async void btn_TaiLaiDon_Click(object sender, RoutedEventArgs e) => await TaiToanBoDuLieuAsync();

    private async void dg_HoaDon_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_HoaDon.SelectedItem is not HoaDonRowView hd)
        {
            dg_ChiTietHoaDon.ItemsSource = null;
            lbl_TomTatLaiGop.Text = string.Empty;
            lbl_ThongTinPhuHD.Text = string.Empty;
            lbl_ThongTinPhuHD.Visibility = Visibility.Collapsed;
            btn_InLaiHoaDon.IsEnabled = false;
            btn_HuyHoaDon.IsEnabled = false;
            return;
        }

        btn_InLaiHoaDon.IsEnabled = true;
        btn_HuyHoaDon.IsEnabled = hd.TrangThai != 4;

        // Tự động ẩn cột Thực nhận & SL hoàn khi xem đơn bán lẻ
        bool laBanSi = string.Equals(hd.LoaiDon, "BanSi", StringComparison.OrdinalIgnoreCase);
        col_SlXuat.Header = laBanSi ? "SL xuất" : "Số lượng";
        col_ThucNhan.Visibility = laBanSi ? Visibility.Visible : Visibility.Collapsed;
        col_SlHoan.Visibility = laBanSi ? Visibility.Visible : Visibility.Collapsed;

        lbl_TieuDeChiTietHD.Text = $"Chi tiết hóa đơn {hd.SoHoaDon} — {hd.TenKH} ({hd.TrangThaiHienThi})";
        CapNhatThongTinPhuHoaDon(hd.TenNV, hd.NguoiGiaoHang, hd.LyDoHuy, hd.LyDoTuChoi, hd.GhiChu);
        try
        {
            HoaDonDetailDto detail = await ApiClient.Instance.GetOrderDetailAsync(hd.MaHD);
            if (!ReferenceEquals(dg_HoaDon.SelectedItem, hd)) return;

            CapNhatThongTinPhuHoaDon(
                detail.Header.TenNV,
                detail.Header.NguoiGiaoHang,
                detail.Header.LyDoHuy,
                detail.Header.LyDoTuChoi,
                detail.Header.GhiChu);

            List<ChiTietHoaDonRowView> rows = detail.ChiTiet.Select(c => new ChiTietHoaDonRowView(c)).ToList();
            dg_ChiTietHoaDon.ItemsSource = rows;

            if (SessionContext.IsOwner)
            {
                decimal tongLai = rows.Sum(r => r.LaiGop ?? 0m);
                lbl_TomTatLaiGop.Text = $"Lãi gộp ước tính: {tongLai:N0} VNĐ";
            }
        }
        catch (Exception ex)
        {
            dg_ChiTietHoaDon.ItemsSource = null;
            lbl_TieuDeChiTietHD.Text = $"Lỗi tải chi tiết {hd.SoHoaDon}: {ex.Message}";
        }
    }

    private void CapNhatThongTinPhuHoaDon(string? tenNv, string? nguoiGiao, string? lyDoHuy, string? lyDoTuChoi, string? ghiChu)
    {
        List<string> thongTin = [];
        if (!string.IsNullOrWhiteSpace(tenNv)) thongTin.Add($"Người lập: {tenNv}");
        if (!string.IsNullOrWhiteSpace(nguoiGiao)) thongTin.Add($"Người giao: {nguoiGiao}");
        if (!string.IsNullOrWhiteSpace(lyDoHuy)) thongTin.Add($"Lý do hủy: {lyDoHuy}");
        if (!string.IsNullOrWhiteSpace(lyDoTuChoi)) thongTin.Add($"Lý do trả lại: {lyDoTuChoi}");
        if (!string.IsNullOrWhiteSpace(ghiChu)) thongTin.Add($"Ghi chú: {ghiChu}");

        if (thongTin.Count > 0)
        {
            lbl_ThongTinPhuHD.Text = string.Join("  •  ", thongTin);
            lbl_ThongTinPhuHD.Visibility = Visibility.Visible;
        }
        else
        {
            lbl_ThongTinPhuHD.Text = string.Empty;
            lbl_ThongTinPhuHD.Visibility = Visibility.Collapsed;
        }
    }

    private async void dg_HoaDon_MouseDoubleClick(object sender, MouseButtonEventArgs e) => await MoInHoaDonDangChonAsync();
    private async void btn_InLaiHoaDon_Click(object sender, RoutedEventArgs e) => await MoInHoaDonDangChonAsync();

    private async Task MoInHoaDonDangChonAsync()
    {
        if (dg_HoaDon.SelectedItem is not HoaDonRowView hd)
        {
            MessageBox.Show("Vui lòng chọn một hóa đơn để xem và in.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            HoaDonDetailDto detail = await ApiClient.Instance.GetOrderDetailAsync(hd.MaHD);
            frmXemTruocHoaDon popup = new(detail) { Owner = Window.GetWindow(this) };
            popup.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể mở bản in", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void btn_HuyHoaDon_Click(object sender, RoutedEventArgs e)
    {
        if (!SessionContext.IsOwner || _dangHuyDon) return;
        if (dg_HoaDon.SelectedItem is not HoaDonRowView hd)
        {
            MessageBox.Show("Vui lòng chọn hóa đơn cần hủy.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (hd.TrangThai == 4)
        {
            MessageBox.Show($"Hóa đơn {hd.SoHoaDon} đã bị hủy trước đó.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string? lyDo = HoiLyDoBatBuoc($"Hủy hóa đơn {hd.SoHoaDon}", "Nhập lý do hủy hóa đơn (bắt buộc):");
        if (string.IsNullOrWhiteSpace(lyDo)) return;

        _dangHuyDon = true;
        btn_HuyHoaDon.IsEnabled = false;
        try
        {
            await ApiClient.Instance.CancelOrderAsync(hd.MaHD, lyDo);
            await KhoDuLieuChung.NapTuApiAsync();
            await TaiToanBoDuLieuAsync();
            MessageBox.Show($"Đã hủy hóa đơn {hd.SoHoaDon} và hoàn lại tồn kho / công nợ.", "Hoàn tất", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể hủy đơn", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangHuyDon = false;
            btn_HuyHoaDon.IsEnabled = dg_HoaDon.SelectedItem is HoaDonRowView cur && cur.TrangThai != 4;
        }
    }

    private void CapNhatLichSuHoan(IReadOnlyList<LichSuNghiemThuDto>? lichSu)
    {
        List<LichSuNghiemThuRowView> rows = (lichSu ?? Array.Empty<LichSuNghiemThuDto>())
            .Select(x => new LichSuNghiemThuRowView(x))
            .ToList();
        ic_LichSuHoan.ItemsSource = rows;
        lbl_SoLanLichSu.Text = $"{rows.Count} lần";
        lbl_TrongLichSuHoan.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    // --- TAB 2: ĐƠN SỈ CHỜ XỬ LÝ (Gộp Nghiệm thu & Duyệt hoàn theo trạng thái) ---
    private async void dg_ChoXuLy_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _dsChiTietNghiemThu.Clear();
        dg_ChiTietHoan.ItemsSource = null;
        CapNhatLichSuHoan(null);

        if (dg_ChoXuLy.SelectedItem is not HoaDonPendingRowView don)
        {
            btn_XacNhanNghiemThu.IsEnabled = false;
            pnl_ThanhNghiemThu.IsEnabled = false;
            pnl_ThanhDuyetHoan.Visibility = Visibility.Collapsed;
            lbl_TomTatNghiemThu.Text = string.Empty;
            return;
        }

        bool laChoDuyetHoan = don.TrangThai == 2 && SessionContext.IsOwner;
        dg_ChiTietNghiemThu.Visibility = laChoDuyetHoan ? Visibility.Collapsed : Visibility.Visible;
        dg_ChiTietHoan.Visibility = laChoDuyetHoan ? Visibility.Visible : Visibility.Collapsed;
        pnl_ThanhNghiemThu.Visibility = laChoDuyetHoan ? Visibility.Collapsed : Visibility.Visible;
        pnl_ThanhDuyetHoan.Visibility = laChoDuyetHoan ? Visibility.Visible : Visibility.Collapsed;

        if (laChoDuyetHoan)
        {
            lbl_TieuDeChiTietCho.Text = "Hàng hoàn chờ thẩm định";
            lbl_TomTatNghiemThu.Text = string.Empty;
            lbl_LyDoHoanNhanVien.Text = "Đang tải lý do hao hụt từ nhân viên...";
            btn_DuyetHoanHang.IsEnabled = true;
            btn_TuChoiNghiemThu.IsEnabled = true;
            try
            {
                HoaDonDetailDto detail = await ApiClient.Instance.GetOrderDetailAsync(don.MaHD);
                if (!ReferenceEquals(dg_ChoXuLy.SelectedItem, don)) return;
                dg_ChiTietHoan.ItemsSource = detail.ChiTiet.Select(c => new ChiTietHoaDonRowView(c)).ToList();
                CapNhatLichSuHoan(detail.LichSuNghiemThu);

                LichSuNghiemThuDto? lanMoiNhat = detail.LichSuNghiemThu
                    .FirstOrDefault(x => x.HanhDong == "NGHIEM_THU");
                string nguoiBao = !string.IsNullOrWhiteSpace(lanMoiNhat?.TenNguoiThucHien)
                    ? lanMoiNhat.TenNguoiThucHien
                    : (!string.IsNullOrWhiteSpace(don.NguoiNghiemThu) && don.NguoiNghiemThu != "—" ? don.NguoiNghiemThu : "Nhân viên");
                string lyDoNv = !string.IsNullOrWhiteSpace(lanMoiNhat?.GhiChu)
                    ? lanMoiNhat.GhiChu.Trim()
                    : "Chưa có ghi chú lý do hao hụt.";
                lbl_LyDoHoanNhanVien.Text = $"Lý do hoàn ({nguoiBao}): {lyDoNv}";
            }
            catch (Exception ex)
            {
                dg_ChiTietHoan.ItemsSource = null;
                lbl_TieuDeChiTietCho.Text = $"Lỗi tải chi tiết hàng hoàn: {ex.Message}";
                lbl_LyDoHoanNhanVien.Text = "Không tải được lý do hao hụt từ nhân viên.";
            }
            return;
        }

        lbl_TieuDeChiTietCho.Text = "Nghiệm thu";
        pnl_ThanhNghiemThu.IsEnabled = true;
        try
        {
            HoaDonDetailDto detail = await ApiClient.Instance.GetOrderDetailAsync(don.MaHD);
            if (!ReferenceEquals(dg_ChoXuLy.SelectedItem, don)) return;

            _dsChiTietNghiemThu.Clear();
            foreach (ChiTietHoaDonDto ct in detail.ChiTiet)
            {
                _dsChiTietNghiemThu.Add(new NghiemThuLineItem(ct));
            }
            CapNhatLichSuHoan(detail.LichSuNghiemThu);
            btn_XacNhanNghiemThu.IsEnabled = _dsChiTietNghiemThu.Count > 0;
            CapNhatTongNghiemThu();
        }
        catch (Exception ex)
        {
            lbl_TieuDeChiTietCho.Text = $"Không tải được chi tiết nghiệm thu: {ex.Message}";
            btn_XacNhanNghiemThu.IsEnabled = false;
        }
    }

    private async void dg_ChoXuLy_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (SessionContext.IsOwner && dg_ChoXuLy.SelectedItem is HoaDonPendingRowView { TrangThai: 2 })
        {
            await MoPopupDuyetHoanAsync();
        }
    }

    private void txt_SlThucNhan_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox tb)
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () => tb.CaretIndex = tb.Text.Length);
    }

    private void txt_SlThucNhan_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is TextBox tb && !tb.IsKeyboardFocusWithin)
        {
            tb.Focus();
            tb.CaretIndex = tb.Text.Length;
            e.Handled = true;
        }
    }

    private void txt_SlThucNhan_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox { Tag: NghiemThuLineItem item } tb) return;

        string raw = tb.Text.Trim().Replace(',', '.');
        if (string.IsNullOrEmpty(raw))
        {
            item.SoLuongThucNhan = 0m;
        }
        else if (decimal.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal sl))
        {
            if (sl > item.SoLuongXuat)
            {
                sl = item.SoLuongXuat;
                tb.Text = sl.ToString("0.###", CultureInfo.InvariantCulture);
                tb.CaretIndex = tb.Text.Length;
            }
            item.SoLuongThucNhan = Math.Max(0m, Math.Round(sl, 3));
        }

        // Cập nhật mượt qua INotifyPropertyChanged — KHÔNG gọi Items.Refresh() để tránh mất focus TextBox khi đang gõ
        CapNhatTongNghiemThu();
    }

    private void cbo_HinhThucTTNghiemThu_SelectionChanged(object sender, SelectionChangedEventArgs e) => CapNhatTongNghiemThu();

    private void CapNhatTongNghiemThu()
    {
        decimal tongTien = _dsChiTietNghiemThu.Sum(x => x.ThanhTienThucTe);
        decimal tongHoan = _dsChiTietNghiemThu.Sum(x => x.SoLuongHoan);
        lbl_TomTatNghiemThu.Text = tongHoan > 0m
            ? $"Tổng thực nhận: {tongTien:N0} VNĐ  •  Hàng hoàn: {tongHoan:0.###} kg"
            : $"Tổng thực nhận: {tongTien:N0} VNĐ  •  Giao đủ";
        lbl_BatBuocGhiChu.Visibility = tongHoan > 0m ? Visibility.Visible : Visibility.Collapsed;

        string? httt = cbo_HinhThucTTNghiemThu.SelectedValue as string;
        if (httt == PaymentMethods.GhiNo)
        {
            txt_TienKhachGui.Text = "0";
            txt_TienKhachGui.IsReadOnly = true;
        }
        else
        {
            txt_TienKhachGui.IsReadOnly = false;
            txt_TienKhachGui.Text = tongTien.ToString("0", CultureInfo.InvariantCulture);
        }
    }

    private static string TenHinhThucTTNghiemThu(string httt) => httt switch
    {
        PaymentMethods.TienMat => "Tiền mặt",
        PaymentMethods.VietQR => "Chuyển khoản",
        PaymentMethods.ChuyenKhoan => "Chuyển khoản",
        PaymentMethods.GhiNo => "Ghi nợ khách sỉ",
        _ => httt
    };

    private async void btn_XacNhanNghiemThu_Click(object sender, RoutedEventArgs e)
    {
        if (_dangNghiemThu) return;
        if (dg_ChoXuLy.SelectedItem is not HoaDonPendingRowView don || don.TrangThai != 1 || _dsChiTietNghiemThu.Count == 0) return;

        foreach (NghiemThuLineItem item in _dsChiTietNghiemThu)
        {
            if (item.SoLuongThucNhan < 0m || item.SoLuongThucNhan > item.SoLuongXuat)
            {
                MessageBox.Show($"SL thực nhận của {item.TenMH} không được nhỏ hơn 0 hoặc lớn hơn SL xuất ({item.SoLuongXuat:0.###} kg)!",
                    "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        decimal tongTienThucNhan = _dsChiTietNghiemThu.Sum(x => x.ThanhTienThucTe);
        string httt = cbo_HinhThucTTNghiemThu.SelectedValue as string ?? PaymentMethods.TienMat;
        string cleanTien = new(txt_TienKhachGui.Text.Where(char.IsDigit).ToArray());
        decimal tienKhachGui = 0m;
        if (httt == PaymentMethods.GhiNo || tongTienThucNhan == 0m)
        {
            tienKhachGui = 0m;
        }
        else
        {
            if (!string.IsNullOrEmpty(cleanTien) && !decimal.TryParse(cleanTien, NumberStyles.Integer, CultureInfo.InvariantCulture, out tienKhachGui))
            {
                MessageBox.Show("Số tiền khách gửi quá lớn hoặc không hợp lệ!", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
                txt_TienKhachGui.Focus();
                return;
            }

            if (tienKhachGui <= 0m)
            {
                MessageBox.Show(
                    "Hình thức \"Tiền mặt\" hoặc \"Chuyển khoản\" yêu cầu Số tiền khách gửi lớn hơn 0 VNĐ.\nNếu khách chưa trả tiền ngay (0 VNĐ), vui lòng chọn hình thức \"Ghi nợ khách sỉ\".",
                    "Hình thức thanh toán chưa khớp",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                cbo_HinhThucTTNghiemThu.Focus();
                return;
            }
        }

        if (tienKhachGui > tongTienThucNhan)
        {
            MessageBox.Show($"Số tiền khách gửi ({tienKhachGui:N0} VNĐ) không được vượt quá tổng tiền thực nhận ({tongTienThucNhan:N0} VNĐ)!",
                "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_TienKhachGui.Focus();
            return;
        }

        decimal tongHoan = _dsChiTietNghiemThu.Sum(x => x.SoLuongHoan);
        if (tongHoan > 0m && string.IsNullOrWhiteSpace(txt_GhiChuNghiemThu.Text))
        {
            MessageBox.Show(
                "Đơn có hàng hoàn / hao hụt — vui lòng nhập lý do vào ô Ghi chú nghiệm thu để Chủ sở hữu thẩm định.",
                "Thiếu lý do hao hụt",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            txt_GhiChuNghiemThu.Focus();
            return;
        }

        decimal conNo = tongTienThucNhan - tienKhachGui;
        string tenHttt = TenHinhThucTTNghiemThu(httt);

        string canhBao = tongHoan > 0m
            ? $"Có {tongHoan:0.###} kg hàng hoàn → đơn sẽ chuyển sang trạng thái Chờ Chủ sở hữu thẩm định (Maker–Checker)."
            : "Khách nhận đủ 100% → đơn sẽ Hoàn tất ngay và ghi nhận công nợ / sổ quỹ.";

        string xacNhanMsg = $"Xác nhận nghiệm thu đơn {don.SoHoaDon} — {don.TenKH}?\n"
                          + $"• Tổng tiền thực nhận: {tongTienThucNhan:N0} VNĐ\n"
                          + $"• Khách trả ngay: {tienKhachGui:N0} VNĐ ({tenHttt})\n"
                          + $"• Ghi công nợ khách sỉ: {conNo:N0} VNĐ\n\n{canhBao}";

        if (MessageBox.Show(xacNhanMsg, "Xác nhận nghiệm thu",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        _dangNghiemThu = true;
        btn_XacNhanNghiemThu.IsEnabled = false;
        try
        {
            NghiemThuRequest req = new(
                SoTienKhachGui: tienKhachGui,
                HinhThucTT: httt,
                GhiChu: string.IsNullOrWhiteSpace(txt_GhiChuNghiemThu.Text) ? null : txt_GhiChuNghiemThu.Text.Trim(),
                KetQuaGiao: _dsChiTietNghiemThu.Select(x => new NghiemThuItemRequest(x.MaCTHD, x.SoLuongThucNhan)).ToList());

            await ApiClient.Instance.InspectOrderAsync(don.MaHD, req);
            await KhoDuLieuChung.NapTuApiAsync();
            txt_GhiChuNghiemThu.Clear();
            await TaiToanBoDuLieuAsync();

            MessageBox.Show(tongHoan > 0m
                ? $"Đã gửi nghiệm thu đơn {don.SoHoaDon} sang trạng thái Chờ duyệt hoàn để Chủ sở hữu thẩm định!"
                : $"Đã hoàn tất nghiệm thu đơn {don.SoHoaDon}!",
                "Thành công", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể nghiệm thu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangNghiemThu = false;
            pnl_ThanhNghiemThu.IsEnabled = dg_ChoXuLy.SelectedItem is HoaDonPendingRowView { TrangThai: 1 };
            btn_XacNhanNghiemThu.IsEnabled = _dsChiTietNghiemThu.Count > 0;
        }
    }

    private async void btn_DuyetHoanHang_Click(object sender, RoutedEventArgs e) => await MoPopupDuyetHoanAsync();

    private async Task MoPopupDuyetHoanAsync()
    {
        if (_dangDuyetHoan) return;
        if (!SessionContext.IsOwner)
        {
            MessageBox.Show("Chỉ Chủ sở hữu mới có quyền thẩm định và duyệt hoàn hàng.", "Phân quyền", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (dg_ChoXuLy.SelectedItem is not HoaDonPendingRowView don || don.TrangThai != 2)
        {
            MessageBox.Show("Vui lòng chọn một đơn đang ở trạng thái Chờ duyệt hoàn.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        _dangDuyetHoan = true;
        btn_DuyetHoanHang.IsEnabled = false;
        btn_TuChoiNghiemThu.IsEnabled = false;
        try
        {
            HoaDonDetailDto detail = await ApiClient.Instance.GetOrderDetailAsync(don.MaHD);
            List<ChiTietHoaDonDto> dongHoan = detail.ChiTiet.Where(x => x.SoLuongHoan > 0m).ToList();
            if (dongHoan.Count == 0)
            {
                MessageBox.Show("Đơn này không còn dòng hàng hoàn nào chờ duyệt.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                await TaiToanBoDuLieuAsync();
                return;
            }

            ChoDuyetHoanHangDTO dtoPopup = new()
            {
                MaHD = don.MaHD,
                MaHoaDon = don.SoHoaDon,
                TenKhachHang = don.TenKH,
                SoLuongHoanKg = don.TongKgHoan,
                GiaTriDuKien = don.TongTien,
                ChiTietSanPham = string.Join(", ", dongHoan.Select(x => $"{x.TenMH} ({x.SoLuongHoan:0.###} kg)")),
                LyDoHoan = detail.LichSuNghiemThu.FirstOrDefault(x => x.HanhDong == "NGHIEM_THU" && !string.IsNullOrWhiteSpace(x.GhiChu))?.GhiChu ?? "Hàng hoàn phát sinh khi nghiệm thu đơn sỉ",
                TrangThai = 2
            };

            List<MatHangDTO> dsMaThanhLy = KhoDuLieuChung.DsMatHang
                .Where(m => m.DangKinhDoanh && m.GiaNhapGanNhat > 0m)
                .ToList();

            winThamDinhHoanHang popup = new(dtoPopup, dongHoan, dsMaThanhLy, choPhepTuChoiTrongPopup: false) { Owner = Window.GetWindow(this) };
            if (popup.ShowDialog() != true) return;

            if (popup.LaTuChoiNghiemThu)
            {
                await ApiClient.Instance.RejectInspectionAsync(don.MaHD, popup.GhiChuThamDinh);
                await KhoDuLieuChung.NapTuApiAsync();
                await TaiToanBoDuLieuAsync();
                MessageBox.Show($"Đã từ chối nghiệm thu đơn {don.SoHoaDon} và trả về trạng thái Đang giao.", "Đã từ chối", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            await ApiClient.Instance.ApproveReturnAsync(don.MaHD, new DuyetHoanHangRequest(
                DaThanhToanChot: null,
                HinhThucTTChot: null,
                GhiChuDuyet: string.IsNullOrWhiteSpace(popup.GhiChuThamDinh) ? null : popup.GhiChuThamDinh,
                DanhSachXuLy: popup.KetQuaXuLy));

            await KhoDuLieuChung.NapTuApiAsync();
            await TaiToanBoDuLieuAsync();
            MessageBox.Show($"Đã duyệt hoàn hàng cho đơn {don.SoHoaDon}!\n{popup.HuongXuLyDaChon}", "Hoàn tất thẩm định", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể duyệt hoàn hàng", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangDuyetHoan = false;
            bool dangChonHoan = dg_ChoXuLy.SelectedItem is HoaDonPendingRowView { TrangThai: 2 };
            btn_DuyetHoanHang.IsEnabled = dangChonHoan;
            btn_TuChoiNghiemThu.IsEnabled = dangChonHoan;
        }
    }

    private async void btn_TuChoiNghiemThu_Click(object sender, RoutedEventArgs e)
    {
        if (!SessionContext.IsOwner || _dangDuyetHoan) return;
        if (dg_ChoXuLy.SelectedItem is not HoaDonPendingRowView don || don.TrangThai != 2)
        {
            MessageBox.Show("Vui lòng chọn đơn Chờ duyệt hoàn cần từ chối nghiệm thu.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string? lyDo = HoiLyDoBatBuoc($"Từ chối nghiệm thu {don.SoHoaDon}", "Nhập lý do từ chối (bắt buộc để nhân viên kiểm lại):");
        if (string.IsNullOrWhiteSpace(lyDo)) return;

        _dangDuyetHoan = true;
        btn_DuyetHoanHang.IsEnabled = false;
        btn_TuChoiNghiemThu.IsEnabled = false;
        try
        {
            await ApiClient.Instance.RejectInspectionAsync(don.MaHD, lyDo);
            await KhoDuLieuChung.NapTuApiAsync();
            await TaiToanBoDuLieuAsync();
            MessageBox.Show($"Đã từ chối nghiệm thu đơn {don.SoHoaDon} và trả về trạng thái Chờ nghiệm thu.", "Đã từ chối", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể từ chối", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangDuyetHoan = false;
            bool dangChonHoan = dg_ChoXuLy.SelectedItem is HoaDonPendingRowView { TrangThai: 2 };
            btn_DuyetHoanHang.IsEnabled = dangChonHoan;
            btn_TuChoiNghiemThu.IsEnabled = dangChonHoan;
        }
    }

    // --- TIỆN ÍCH NHẬP LIỆU & LÝ DO ---
    private string? HoiLyDoBatBuoc(string tieuDe, string nhan)
    {
        Window dlg = new()
        {
            Title = tieuDe,
            Width = 420,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Owner = Window.GetWindow(this),
            Background = Brushes.White
        };

        StackPanel sp = new() { Margin = new Thickness(18) };
        sp.Children.Add(new TextBlock { Text = nhan, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
        TextBox txt = new() { Height = 72, Padding = new Thickness(8), TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, Margin = new Thickness(0, 0, 0, 14) };
        sp.Children.Add(txt);

        StackPanel bar = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        Button btnHuy = new() { Content = "Hủy", Width = 80, Height = 32, Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
        Button btnOk = new() { Content = "Xác nhận", Width = 96, Height = 32, IsDefault = true };
        btnOk.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txt.Text))
            {
                MessageBox.Show("Bắt buộc phải nhập lý do!", "Thiếu lý do", MessageBoxButton.OK, MessageBoxImage.Warning);
                txt.Focus();
                return;
            }
            dlg.DialogResult = true;
        };
        bar.Children.Add(btnHuy);
        bar.Children.Add(btnOk);
        sp.Children.Add(bar);
        dlg.Content = sp;
        dlg.Loaded += (_, _) => txt.Focus();

        return dlg.ShowDialog() == true ? txt.Text.Trim() : null;
    }

    private void SoThapPhan_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (sender is not TextBox tb) return;
        string next = tb.Text.Insert(tb.CaretIndex, e.Text);
        bool hopLe = e.Text.All(ch => char.IsDigit(ch) || ch == '.' || ch == ',');
        if (!hopLe || next.Count(ch => ch == '.' || ch == ',') > 1) e.Handled = true;
    }

    private void SoNguyen_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!e.Text.All(char.IsDigit)) e.Handled = true;
    }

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

    private static void ChuanHoaNgayDatePicker(DatePicker dp, bool datConTroCuoi = true)
    {
        TextBox? dpTb = dp.Template?.FindName("PART_TextBox", dp) as TextBox;
        string? raw = dpTb is not null ? dpTb.Text : dp.Text;

        if (TryParseNgayNhanh(raw, out DateTime parsed))
        {
            bool trongGioiHan = (!dp.DisplayDateStart.HasValue || parsed >= dp.DisplayDateStart.Value.Date)
                             && (!dp.DisplayDateEnd.HasValue || parsed <= dp.DisplayDateEnd.Value.Date);
            if (trongGioiHan)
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
        }

        if (datConTroCuoi)
            DatConTroCuoiDatePicker(dp);
    }

    private void DatePicker_DateValidationError(object sender, DatePickerDateValidationErrorEventArgs e)
    {
        if (sender is DatePicker dp && TryParseNgayNhanh(e.Text, out DateTime ngay))
        {
            bool trongGioiHan = (!dp.DisplayDateStart.HasValue || ngay >= dp.DisplayDateStart.Value.Date)
                             && (!dp.DisplayDateEnd.HasValue || ngay <= dp.DisplayDateEnd.Value.Date);
            if (trongGioiHan)
            {
                dp.SelectedDate = ngay;
                dp.DisplayDate = ngay;
                e.ThrowException = false;
                DatConTroCuoiDatePicker(dp);
            }
        }
    }

    private static bool TryParseNgayNhanh(string? input, out DateTime result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(input)) return false;
        string[] formats = ["ddMMyyyy", "dMyyyy", "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy", "dd.MM.yyyy", "d.M.yyyy"];
        return DateTime.TryParseExact(input.Trim(), formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
    }

    // --- ĐIỀU HƯỚNG BÀN PHÍM 4 CHIỀU ---
    private static void FocusControl(Control ctrl)
    {
        ctrl.Focus();
        if (ctrl is TextBox tb) tb.CaretIndex = tb.Text.Length;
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

    private static T? TimVisualChild<T>(DependencyObject root) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            if (child is T typed) return typed;
            T? nested = TimVisualChild<T>(child);
            if (nested is not null) return nested;
        }
        return null;
    }

    private void FocusInlineSlThucNhan(int rowIndex)
    {
        if (dg_ChiTietNghiemThu.Items.Count == 0) return;
        rowIndex = Math.Clamp(rowIndex, 0, dg_ChiTietNghiemThu.Items.Count - 1);
        dg_ChiTietNghiemThu.SelectedIndex = rowIndex;
        dg_ChiTietNghiemThu.ScrollIntoView(dg_ChiTietNghiemThu.Items[rowIndex]);

        DataGridRow? row = dg_ChiTietNghiemThu.ItemContainerGenerator.ContainerFromIndex(rowIndex) as DataGridRow;
        if (row is null)
        {
            dg_ChiTietNghiemThu.UpdateLayout();
            row = dg_ChiTietNghiemThu.ItemContainerGenerator.ContainerFromIndex(rowIndex) as DataGridRow;
        }

        if (row is not null && TimVisualChild<TextBox>(row) is TextBox tb)
        {
            tb.Focus();
            tb.CaretIndex = tb.Text.Length;
            return;
        }

        FocusDataGridRow(dg_ChiTietNghiemThu, rowIndex);
    }

    private void UcDonHang_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        Key phim = e.Key == Key.System
            ? e.SystemKey
            : e.Key == Key.ImeProcessed
                ? e.ImeProcessedKey
                : e.Key == Key.DeadCharProcessed
                    ? e.DeadCharProcessedKey
                    : e.Key;

        ComboBox? openCombo = cbo_LoaiDon.IsDropDownOpen ? cbo_LoaiDon
                            : cbo_TrangThai.IsDropDownOpen ? cbo_TrangThai
                            : cbo_HinhThucTTNghiemThu.IsDropDownOpen ? cbo_HinhThucTTNghiemThu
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
                Control[] row = openCombo == cbo_HinhThucTTNghiemThu
                    ? [cbo_HinhThucTTNghiemThu, txt_TienKhachGui, txt_GhiChuNghiemThu, btn_XacNhanNghiemThu]
                    : [dtp_TuNgay, dtp_DenNgay, cbo_LoaiDon, cbo_TrangThai, btn_LocConNo, txt_TimHoaDon, btn_DatLaiLocHD, btn_TaiLaiDon, btn_InLaiHoaDon, btn_HuyHoaDon];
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

        if (dtp_TuNgay.IsDropDownOpen || dtp_DenNgay.IsDropDownOpen) return;

        // Xử lý phím mũi tên mượt trong ô nhập SL thực nhận inline
        if (Keyboard.FocusedElement is TextBox inlineTb && inlineTb.Tag is NghiemThuLineItem lineItem)
        {
            if (phim is Key.Left or Key.Right) return;

            int idx = _dsChiTietNghiemThu.IndexOf(lineItem);
            if (phim == Key.Up)
            {
                if (idx > 0) FocusInlineSlThucNhan(idx - 1);
                else if (dg_ChoXuLy.Items.Count > 0) FocusDataGridRow(dg_ChoXuLy, Math.Max(0, dg_ChoXuLy.SelectedIndex));
                else btn_TaiLaiChoXuLy.Focus();
                e.Handled = true;
                return;
            }
            if (phim is Key.Down or Key.Enter)
            {
                if (idx >= 0 && idx < _dsChiTietNghiemThu.Count - 1)
                    FocusInlineSlThucNhan(idx + 1);
                else if (pnl_ThanhNghiemThu.IsEnabled && pnl_ThanhNghiemThu.IsVisible)
                    FocusControl(cbo_HinhThucTTNghiemThu);
                e.Handled = true;
                return;
            }
            return;
        }

        if (phim is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter)) return;

        TabItem[] tabs = [tab_TraCuu, tab_ChoXuLy];
        int tabIdx = Array.FindIndex(tabs, t => t.IsFocused);
        if (tabIdx >= 0)
        {
            if (phim == Key.Left && tabIdx > 0)
            {
                tab_DonHang.SelectedIndex = tabIdx - 1;
                tabs[tabIdx - 1].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Right && tabIdx < tabs.Length - 1)
            {
                tab_DonHang.SelectedIndex = tabIdx + 1;
                tabs[tabIdx + 1].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Down)
            {
                if (tab_DonHang.SelectedItem == tab_TraCuu) FocusControl(txt_TimHoaDon);
                else if (dg_ChoXuLy.Items.Count > 0) FocusDataGridRow(dg_ChoXuLy, Math.Max(0, dg_ChoXuLy.SelectedIndex));
                else btn_TaiLaiChoXuLy.Focus();
                e.Handled = true;
            }
            return;
        }

        if (tab_DonHang.SelectedItem == tab_TraCuu)
        {
            Control[] filterRow = [dtp_TuNgay, dtp_DenNgay, cbo_LoaiDon, cbo_TrangThai, btn_LocConNo, txt_TimHoaDon, btn_DatLaiLocHD, btn_TaiLaiDon, btn_InLaiHoaDon, btn_HuyHoaDon];
            int fIdx = Array.FindIndex(filterRow, c => c.IsKeyboardFocusWithin);
            if (fIdx >= 0)
            {
                if (phim == Key.Up)
                {
                    if (filterRow[fIdx] is DatePicker activeDp) ChuanHoaNgayDatePicker(activeDp, datConTroCuoi: false);
                    tab_TraCuu.Focus();
                    e.Handled = true;
                }
                else if (phim == Key.Down && dg_HoaDon.Items.Count > 0)
                {
                    if (filterRow[fIdx] is DatePicker activeDp) ChuanHoaNgayDatePicker(activeDp, datConTroCuoi: false);
                    FocusDataGridRow(dg_HoaDon, Math.Max(0, dg_HoaDon.SelectedIndex));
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
                else if (phim == Key.Enter)
                {
                    if (filterRow[fIdx] is DatePicker activeDp)
                    {
                        ChuanHoaNgayDatePicker(activeDp, datConTroCuoi: true);
                        e.Handled = true;
                    }
                    else if (filterRow[fIdx] is ComboBox combo)
                    {
                        combo.IsDropDownOpen = true;
                        e.Handled = true;
                    }
                }
                return;
            }

            if (dg_HoaDon.IsKeyboardFocusWithin)
            {
                int cur = dg_HoaDon.SelectedIndex;
                if (phim == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_HoaDon, cur - 1);
                    else FocusControl(txt_TimHoaDon);
                    e.Handled = true;
                }
                else if (phim == Key.Down)
                {
                    if (cur < dg_HoaDon.Items.Count - 1) FocusDataGridRow(dg_HoaDon, cur + 1);
                    else if (dg_ChiTietHoaDon.Items.Count > 0) FocusDataGridRow(dg_ChiTietHoaDon, 0);
                    e.Handled = true;
                }
                else if (phim == Key.Enter)
                {
                    _ = MoInHoaDonDangChonAsync();
                    e.Handled = true;
                }
                return;
            }

            if (dg_ChiTietHoaDon.IsKeyboardFocusWithin)
            {
                int cur = dg_ChiTietHoaDon.SelectedIndex;
                if (phim == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_ChiTietHoaDon, cur - 1);
                    else FocusDataGridRow(dg_HoaDon, Math.Max(0, dg_HoaDon.SelectedIndex));
                    e.Handled = true;
                }
                else if (phim == Key.Down && cur < dg_ChiTietHoaDon.Items.Count - 1)
                {
                    FocusDataGridRow(dg_ChiTietHoaDon, cur + 1);
                    e.Handled = true;
                }
                return;
            }
        }
        else if (tab_DonHang.SelectedItem == tab_ChoXuLy)
        {
            if (btn_TaiLaiChoXuLy.IsFocused)
            {
                if (phim is Key.Up or Key.Left)
                {
                    tab_ChoXuLy.Focus();
                    e.Handled = true;
                }
                else if (phim == Key.Down && dg_ChoXuLy.Items.Count > 0)
                {
                    FocusDataGridRow(dg_ChoXuLy, Math.Max(0, dg_ChoXuLy.SelectedIndex));
                    e.Handled = true;
                }
                return;
            }

            if (dg_ChoXuLy.IsKeyboardFocusWithin)
            {
                int cur = dg_ChoXuLy.SelectedIndex;
                if (phim == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_ChoXuLy, cur - 1);
                    else tab_ChoXuLy.Focus();
                    e.Handled = true;
                }
                else if (phim == Key.Down)
                {
                    if (cur < dg_ChoXuLy.Items.Count - 1) FocusDataGridRow(dg_ChoXuLy, cur + 1);
                    else if (dg_ChiTietNghiemThu.IsVisible && _dsChiTietNghiemThu.Count > 0) FocusInlineSlThucNhan(0);
                    else if (dg_ChiTietHoan.IsVisible && dg_ChiTietHoan.Items.Count > 0) FocusDataGridRow(dg_ChiTietHoan, 0);
                    e.Handled = true;
                }
                else if (phim == Key.Enter && SessionContext.IsOwner && dg_ChoXuLy.SelectedItem is HoaDonPendingRowView { TrangThai: 2 })
                {
                    _ = MoPopupDuyetHoanAsync();
                    e.Handled = true;
                }
                return;
            }

            if (dg_ChiTietNghiemThu.IsKeyboardFocusWithin)
            {
                int cur = Math.Max(0, dg_ChiTietNghiemThu.SelectedIndex);
                if (phim == Key.Up)
                {
                    if (cur > 0) FocusInlineSlThucNhan(cur - 1);
                    else FocusDataGridRow(dg_ChoXuLy, Math.Max(0, dg_ChoXuLy.SelectedIndex));
                    e.Handled = true;
                }
                else if (phim == Key.Down)
                {
                    if (cur < dg_ChiTietNghiemThu.Items.Count - 1) FocusInlineSlThucNhan(cur + 1);
                    else if (pnl_ThanhNghiemThu.IsEnabled && pnl_ThanhNghiemThu.IsVisible) FocusControl(cbo_HinhThucTTNghiemThu);
                    e.Handled = true;
                }
                return;
            }

            if (dg_ChiTietHoan.IsKeyboardFocusWithin)
            {
                int cur = dg_ChiTietHoan.SelectedIndex;
                if (phim == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_ChiTietHoan, cur - 1);
                    else FocusDataGridRow(dg_ChoXuLy, Math.Max(0, dg_ChoXuLy.SelectedIndex));
                    e.Handled = true;
                }
                else if (phim == Key.Down && cur < dg_ChiTietHoan.Items.Count - 1)
                {
                    FocusDataGridRow(dg_ChiTietHoan, cur + 1);
                    e.Handled = true;
                }
                return;
            }

            if (pnl_ThanhNghiemThu.IsEnabled && pnl_ThanhNghiemThu.IsVisible)
            {
                Control[] ntBar = [cbo_HinhThucTTNghiemThu, txt_TienKhachGui, txt_GhiChuNghiemThu, btn_XacNhanNghiemThu];
                int ntIdx = Array.FindIndex(ntBar, c => c.IsKeyboardFocusWithin);
                if (ntIdx >= 0)
                {
                    if (phim == Key.Up)
                    {
                        if (_dsChiTietNghiemThu.Count > 0)
                            FocusInlineSlThucNhan(_dsChiTietNghiemThu.Count - 1);
                        else if (dg_ChoXuLy.Items.Count > 0)
                            FocusDataGridRow(dg_ChoXuLy, dg_ChoXuLy.Items.Count - 1);
                        else
                            tab_ChoXuLy.Focus();
                        e.Handled = true;
                    }
                    else if (phim is Key.Left or Key.Right)
                    {
                        if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                        {
                            if (phim == Key.Left && tb.CaretIndex > 0) return;
                            if (phim == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                        }
                        Control? ke = TimControlHopLe(ntBar, ntIdx, phim == Key.Left ? -1 : 1);
                        if (ke is not null) { FocusControl(ke); e.Handled = true; }
                    }
                    else if (phim == Key.Enter && ntBar[ntIdx] is ComboBox combo)
                    {
                        combo.IsDropDownOpen = true;
                        e.Handled = true;
                    }
                    return;
                }
            }
        }

        // Dự phòng: nếu focus chưa nằm ở đâu mà bấm phím mũi tên -> quay về Tab đang chọn
        if (phim is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            if (tab_DonHang.SelectedItem is TabItem activeTab) activeTab.Focus();
            e.Handled = true;
        }
    }
}

public sealed class HoaDonRowView
{
    private static SolidColorBrush FreezeBrush(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static readonly Brush SiBg = FreezeBrush(224, 242, 254);
    private static readonly Brush LeBg = FreezeBrush(241, 245, 249);
    private static readonly Brush SiFg = FreezeBrush(3, 105, 161);
    private static readonly Brush LeFg = FreezeBrush(71, 85, 105);

    private static readonly Brush Tt1Bg = FreezeBrush(255, 247, 237);
    private static readonly Brush Tt2Bg = FreezeBrush(254, 243, 199);
    private static readonly Brush Tt3Bg = FreezeBrush(220, 252, 231);
    private static readonly Brush Tt4Bg = FreezeBrush(254, 226, 226);

    private static readonly Brush Tt1Fg = FreezeBrush(194, 65, 12);
    private static readonly Brush Tt2Fg = FreezeBrush(180, 83, 9);
    private static readonly Brush Tt3Fg = FreezeBrush(21, 128, 61);
    private static readonly Brush Tt4Fg = FreezeBrush(185, 28, 28);

    public long MaHD { get; }
    public int MaKH { get; }
    public string SoHoaDon { get; }
    public string TenKH { get; }
    public string LoaiDon { get; }
    public DateTime NgayLap { get; }
    public decimal TongTien { get; }
    public decimal DaThanhToan { get; }
    public decimal ConNo { get; }
    public string? HinhThucTT { get; }
    public byte TrangThai { get; }
    public string TenNV { get; }
    public string? NguoiGiaoHang { get; }
    public string? GhiChu { get; }
    public string? LyDoTuChoi { get; }
    public string? LyDoHuy { get; }

    public string NgayLapHienThi => NgayLap.ToString("dd/MM/yyyy HH:mm");
    public string LoaiDonHienThi => LoaiDon == "BanSi" ? "Bán sỉ" : "Bán lẻ";
    public Brush LoaiDonBg => LoaiDon == "BanSi" ? SiBg : LeBg;
    public Brush LoaiDonFg => LoaiDon == "BanSi" ? SiFg : LeFg;
    public string TongTienHienThi => $"{TongTien:N0} VNĐ";
    public string DaTraHienThi => $"{DaThanhToan:N0} VNĐ";
    public string ConNoHienThi => $"{ConNo:N0} VNĐ";
    public string HinhThucTTHienThi => HinhThucTT switch
    {
        "TienMat" => "Tiền mặt",
        "VietQR" => "Chuyển khoản",
        "ChuyenKhoan" => "Chuyển khoản",
        "GhiNo" => "Ghi nợ",
        _ => string.IsNullOrWhiteSpace(HinhThucTT) ? "Chưa chốt" : HinhThucTT
    };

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

    public HoaDonRowView(HoaDonSummaryDto dto)
    {
        MaHD = dto.MaHD;
        MaKH = dto.MaKH;
        SoHoaDon = dto.SoHoaDon;
        TenKH = dto.TenKH;
        LoaiDon = dto.LoaiDon;
        NgayLap = dto.NgayLap;
        TongTien = dto.TongTien;
        DaThanhToan = dto.DaThanhToan;
        ConNo = dto.ConNo;
        HinhThucTT = dto.HinhThucTT;
        TrangThai = dto.TrangThai;
        TenNV = dto.TenNV;
        NguoiGiaoHang = dto.NguoiGiaoHang;
        GhiChu = dto.GhiChu;
        LyDoTuChoi = dto.LyDoTuChoi;
        LyDoHuy = dto.LyDoHuy;
    }
}

public sealed class HoaDonPendingRowView
{
    private static SolidColorBrush FreezeBrush(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static readonly Brush Tt1Bg = FreezeBrush(255, 247, 237);
    private static readonly Brush Tt1Fg = FreezeBrush(194, 65, 12);
    private static readonly Brush Tt2Bg = FreezeBrush(254, 243, 199);
    private static readonly Brush Tt2Fg = FreezeBrush(180, 83, 9);
    private static readonly Brush DangerFg = FreezeBrush(185, 28, 28);
    private static readonly Brush MutedFg = FreezeBrush(100, 116, 139);

    public long MaHD { get; }
    public string SoHoaDon { get; }
    public DateTime NgayLap { get; }
    public byte TrangThai { get; }
    public string TenKH { get; }
    public string NguoiGiaoHang { get; }
    public string NguoiLap { get; }
    public string NguoiNghiemThu { get; }
    public decimal TongKgXuat { get; }
    public decimal TongKgThucNhan { get; }
    public decimal TongKgHoan { get; }
    public decimal TongTien { get; }
    public string LyDoTuChoi { get; }

    public string NgayLapHienThi => NgayLap.ToString("dd/MM/yyyy HH:mm");
    public string TrangThaiHienThi => TrangThai == 2 ? "Chờ duyệt hoàn" : "Đang giao";
    public Brush TrangThaiBg => TrangThai == 2 ? Tt2Bg : Tt1Bg;
    public Brush TrangThaiFg => TrangThai == 2 ? Tt2Fg : Tt1Fg;
    public Brush MauHoan => TongKgHoan > 0m ? DangerFg : MutedFg;
    public string TongKgXuatHienThi => $"{TongKgXuat:0.###} kg";
    public string TongKgThucNhanHienThi => $"{TongKgThucNhan:0.###} kg";
    public string TongKgHoanHienThi => TongKgHoan > 0m ? $"{TongKgHoan:0.###} kg" : "—";
    public string TongTienHienThi => $"{TongTien:N0} VNĐ";

    public HoaDonPendingRowView(HoaDonChoXuLyDto dto)
    {
        MaHD = dto.MaHD;
        SoHoaDon = dto.SoHoaDon;
        NgayLap = dto.NgayLap;
        TrangThai = dto.TrangThai;
        TenKH = dto.TenKH;
        NguoiGiaoHang = string.IsNullOrWhiteSpace(dto.NguoiGiaoHang) ? "—" : dto.NguoiGiaoHang;
        NguoiLap = dto.NguoiLap;
        NguoiNghiemThu = string.IsNullOrWhiteSpace(dto.NguoiNghiemThu) ? "—" : dto.NguoiNghiemThu;
        TongKgXuat = dto.TongKgXuat;
        TongKgThucNhan = dto.TongKgThucNhan;
        TongKgHoan = dto.TongKgHoan;
        TongTien = dto.TongTien;
        LyDoTuChoi = dto.LyDoTuChoi ?? string.Empty;
    }
}

public sealed class ChiTietHoaDonRowView
{
    public string MaSKU { get; }
    public string TenMH { get; }
    public decimal SoLuongXuat { get; }
    public decimal SoLuongThucNhan { get; }
    public decimal SoLuongHoan { get; }
    public decimal DonGiaBan { get; }
    public decimal? GiaVonLucBan { get; }
    public decimal ThanhTienThucTe { get; }
    public decimal? LaiGop => GiaVonLucBan.HasValue
        ? ThanhTienThucTe - Math.Round(GiaVonLucBan.Value * SoLuongThucNhan, 0, MidpointRounding.AwayFromZero)
        : null;

    public bool CoHangHoan => SoLuongHoan > 0m;
    public string SlXuatHienThi => $"{SoLuongXuat:0.###} kg";
    public string SlThucNhanHienThi => $"{SoLuongThucNhan:0.###} kg";
    public string SlHoanHienThi => SoLuongHoan > 0m ? $"{SoLuongHoan:0.###} kg" : "—";
    public string DonGiaHienThi => $"{DonGiaBan:N0} VNĐ";
    public string GiaVonHienThi => GiaVonLucBan.HasValue ? $"{GiaVonLucBan.Value:N0} VNĐ" : "—";
    public string LaiGopHienThi => LaiGop.HasValue ? $"{LaiGop.Value:N0} VNĐ" : "—";
    public string ThanhTienHienThi => $"{ThanhTienThucTe:N0} VNĐ";

    public ChiTietHoaDonRowView(ChiTietHoaDonDto dto)
    {
        MaSKU = dto.MaSKU;
        TenMH = dto.TenMH;
        SoLuongXuat = dto.SoLuongXuat;
        SoLuongThucNhan = dto.SoLuongThucNhan;
        SoLuongHoan = dto.SoLuongHoan;
        DonGiaBan = dto.DonGiaBan;
        GiaVonLucBan = dto.GiaVonLucBan;
        ThanhTienThucTe = dto.ThanhTienThucTe;
    }
}

public sealed class NghiemThuLineItem : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private decimal _soLuongThucNhan;

    public long MaCTHD { get; }
    public string MaSKU { get; }
    public string TenMH { get; }
    public decimal SoLuongXuat { get; }
    public decimal DonGiaBan { get; }

    public decimal SoLuongThucNhan
    {
        get => _soLuongThucNhan;
        set
        {
            if (_soLuongThucNhan == value) return;
            _soLuongThucNhan = value;
            OnPropertyChanged(nameof(SoLuongThucNhan));
            OnPropertyChanged(nameof(SoLuongHoan));
            OnPropertyChanged(nameof(ThanhTienThucTe));
            OnPropertyChanged(nameof(CoHoan));
            OnPropertyChanged(nameof(SlHoanHienThi));
            OnPropertyChanged(nameof(ThanhTienHienThi));
        }
    }

    public decimal SoLuongHoan => Math.Max(0m, Math.Round(SoLuongXuat - _soLuongThucNhan, 3));
    public decimal ThanhTienThucTe => TinhGiaPOSBLL.TinhTienDong(_soLuongThucNhan, DonGiaBan);
    public bool CoHoan => SoLuongHoan > 0m;

    public string SlXuatHienThi => $"{SoLuongXuat:0.###} kg";
    public string SlThucNhanText => _soLuongThucNhan.ToString("0.###", CultureInfo.InvariantCulture);
    public string SlHoanHienThi => SoLuongHoan > 0m ? $"{SoLuongHoan:0.###} kg" : "0 kg";
    public string DonGiaHienThi => $"{DonGiaBan:N0} VNĐ";
    public string ThanhTienHienThi => $"{ThanhTienThucTe:N0} VNĐ";

    public NghiemThuLineItem(ChiTietHoaDonDto dto)
    {
        MaCTHD = dto.MaCTHD;
        MaSKU = dto.MaSKU;
        TenMH = dto.TenMH;
        SoLuongXuat = dto.SoLuongXuat;
        _soLuongThucNhan = dto.SoLuongXuat;
        DonGiaBan = dto.DonGiaBan;
    }

    private void OnPropertyChanged(string propName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
}

public sealed class LichSuNghiemThuRowView
{
    private static readonly Brush NtBg = new SolidColorBrush(Color.FromRgb(219, 234, 254));
    private static readonly Brush NtFg = new SolidColorBrush(Color.FromRgb(29, 78, 216));
    private static readonly Brush TcBg = new SolidColorBrush(Color.FromRgb(254, 226, 226));
    private static readonly Brush TcFg = new SolidColorBrush(Color.FromRgb(185, 28, 28));
    private static readonly Brush DhBg = new SolidColorBrush(Color.FromRgb(220, 252, 231));
    private static readonly Brush DhFg = new SolidColorBrush(Color.FromRgb(21, 128, 61));

    public string HanhDongHienThi { get; }
    public Brush HanhDongBg { get; }
    public Brush HanhDongFg { get; }
    public string ThoiGianHienThi { get; }
    public string NguoiVaSoLuongHienThi { get; }
    public string GhiChuHienThi { get; }
    public Visibility CoGhiChu { get; }

    public LichSuNghiemThuRowView(LichSuNghiemThuDto dto)
    {
        (string ten, Brush bg, Brush fg) = dto.HanhDong switch
        {
            "TU_CHOI" => ($"Lần #{dto.LanThu} • Từ chối", TcBg, TcFg),
            "DUYET_HOAN" => ($"Lần #{dto.LanThu} • Đã duyệt hoàn", DhBg, DhFg),
            _ => ($"Lần #{dto.LanThu} • Nghiệm thu", NtBg, NtFg)
        };
        HanhDongHienThi = ten;
        HanhDongBg = bg;
        HanhDongFg = fg;
        ThoiGianHienThi = dto.ThoiGian.ToString("dd/MM HH:mm");
        string nguoi = string.IsNullOrWhiteSpace(dto.TenNguoiThucHien) ? "Nhân viên" : dto.TenNguoiThucHien;
        NguoiVaSoLuongHienThi = $"{nguoi} • Nhận {dto.TongKgThucNhan:0.###} kg / Hoàn {dto.TongKgHoan:0.###} kg";
        GhiChuHienThi = string.IsNullOrWhiteSpace(dto.GhiChu) ? string.Empty : $"Lý do: {dto.GhiChu.Trim()}";
        CoGhiChu = string.IsNullOrWhiteSpace(dto.GhiChu) ? Visibility.Collapsed : Visibility.Visible;
    }
}
