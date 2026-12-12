using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GUI.BLL;
using GUI.Services;
using Microsoft.Win32;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class ucCongNoThuChi : UserControl
{
    private List<KhachHangDto> _dsKhachHang = new();
    private List<NhaCungCapDto> _dsNhaCungCap = new();
    private List<PhieuThuDto> _dsPhieuThu = new();
    private List<PhieuChiDto> _dsPhieuChi = new();
    private List<SoCongNoDto> _dsSoCongNo = new();

    private KhachHangDto? _khDangChon;
    private NhaCungCapDto? _nccDangChon;
    private bool _daNapLanDau;

    public ucCongNoThuChi()
    {
        InitializeComponent();
        dp_SoQuyTu.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        dp_SoQuyDen.SelectedDate = DateTime.Today;
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        ApDungPhanQuyen();
        if (!_daNapLanDau)
        {
            _daNapLanDau = true;
            await TaiToanBoDuLieuAsync();
        }
    }

    private void ApDungPhanQuyen()
    {
        bool isOwner = SessionContext.IsOwner;
        lbl_QuyenCongNo.Text = isOwner ? "Quyền: Chủ sở hữu" : "Quyền: Nhân viên";

        btn_HuyChungTuQuy.Visibility = isOwner ? Visibility.Visible : Visibility.Collapsed;
        tab_VietQR.Visibility = isOwner ? Visibility.Visible : Visibility.Collapsed;
        tab_SoCaiCongNo.Visibility = isOwner ? Visibility.Visible : Visibility.Collapsed;
        btn_KpiVietQr.Visibility = isOwner ? Visibility.Visible : Visibility.Collapsed;
    }

    public async void MoTabVaChonDoiTuong(int tabIndex, int? maKH, int? maNCC)
    {
        if (!SessionContext.IsOwner && tabIndex >= 2)
        {
            tabIndex = 0;
        }

        tab_CongNo.SelectedIndex = Math.Clamp(tabIndex, 0, tab_CongNo.Items.Count - 1);
        await TaiToanBoDuLieuAsync();

        if (tabIndex == 0)
        {
            if (maKH.HasValue && dg_KhachNo.ItemsSource is List<KhachNoRowVM> dsKh)
            {
                KhachNoRowVM? target = dsKh.FirstOrDefault(x => x.Goc.MaKH == maKH.Value);
                if (target is not null) dg_KhachNo.SelectedItem = target;
            }
            if (maNCC.HasValue && dg_NccNo.ItemsSource is List<NccNoRowVM> dsNcc)
            {
                NccNoRowVM? target = dsNcc.FirstOrDefault(x => x.Goc.MaNCC == maNCC.Value);
                if (target is not null) dg_NccNo.SelectedItem = target;
            }
        }
        else if (tabIndex == 3 && SessionContext.IsOwner)
        {
            if (maKH.HasValue)
            {
                ChonComboBoxTag(cbo_LocLoaiSoNo, "KH");
                NapDanhSachChonDoiTuongSoNo();
                ChonDoiTuongTrongCombo(maKH.Value, null);
                await TaiSoCongNoAsync();
            }
            else if (maNCC.HasValue)
            {
                ChonComboBoxTag(cbo_LocLoaiSoNo, "NCC");
                NapDanhSachChonDoiTuongSoNo();
                ChonDoiTuongTrongCombo(null, maNCC.Value);
                await TaiSoCongNoAsync();
            }
        }
    }

    private async Task TaiToanBoDuLieuAsync()
    {
        if (!SessionContext.IsAuthenticated) return;

        try
        {
            await TaiDanhSachCongNoAsync();
            await TaiSoQuyAsync();
            if (SessionContext.IsOwner)
            {
                await TaiVietQRAsync();
                NapDanhSachChonDoiTuongSoNo();
                await TaiSoCongNoAsync();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể tải dữ liệu Công nợ & Sổ quỹ", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task TaiDanhSachCongNoAsync()
    {
        Task<List<KhachHangDto>> tKh = ApiClient.Instance.GetCustomersAsync(loai: null, onlyActive: false);
        Task<List<NhaCungCapDto>> tNcc = ApiClient.Instance.GetSuppliersAsync(onlyActive: false);
        await Task.WhenAll(tKh, tNcc);

        _dsKhachHang = tKh.Result;
        _dsNhaCungCap = tNcc.Result;

        List<KhachNoRowVM> dsKhNo = _dsKhachHang
            .Where(x => x.DuNoPhaiThu > 0m)
            .OrderByDescending(x => x.DuNoPhaiThu)
            .Select(x => new KhachNoRowVM(x))
            .ToList();

        List<NccNoRowVM> dsNccNo = _dsNhaCungCap
            .Where(x => x.DuNoPhaiTra > 0m)
            .OrderByDescending(x => x.DuNoPhaiTra)
            .Select(x => new NccNoRowVM(x))
            .ToList();

        dg_KhachNo.ItemsSource = dsKhNo;
        dg_NccNo.ItemsSource = dsNccNo;

        if (_khDangChon is not null)
        {
            dg_KhachNo.SelectedItem = dsKhNo.FirstOrDefault(x => x.Goc.MaKH == _khDangChon.MaKH);
        }
        if (dg_KhachNo.SelectedItem is null && dsKhNo.Count > 0)
        {
            dg_KhachNo.SelectedIndex = 0;
        }
        else if (dsKhNo.Count == 0)
        {
            _khDangChon = null;
            lbl_TenKHChon.Text = "Không có khách hàng còn dư nợ";
            lbl_DuNoKHChon.Text = "Dư nợ: 0 đ";
            txt_SoTienThuNo.Text = string.Empty;
        }

        if (_nccDangChon is not null)
        {
            dg_NccNo.SelectedItem = dsNccNo.FirstOrDefault(x => x.Goc.MaNCC == _nccDangChon.MaNCC);
        }
        if (dg_NccNo.SelectedItem is null && dsNccNo.Count > 0)
        {
            dg_NccNo.SelectedIndex = 0;
        }
        else if (dsNccNo.Count == 0)
        {
            _nccDangChon = null;
            lbl_TenNCCChon.Text = "Không có nhà cung cấp còn dư nợ";
            lbl_DuNoNCCChon.Text = "Dư nợ: 0 đ";
            lbl_TkNganHangNCC.Text = "Ngân hàng: —";
            txt_SoTienChiNo.Text = string.Empty;
        }

        decimal tongPhaiThu = _dsKhachHang.Sum(x => x.DuNoPhaiThu);
        decimal tongPhaiTra = _dsNhaCungCap.Sum(x => x.DuNoPhaiTra);
        lbl_KpiPhaiThu.Text = $"Phải thu KH: {tongPhaiThu:N0} đ";
        lbl_KpiPhaiTra.Text = $"Phải trả NCC: {tongPhaiTra:N0} đ";
    }

    private async Task TaiSoQuyAsync()
    {
        DateTime? tu = dp_SoQuyTu.SelectedDate;
        DateTime? den = dp_SoQuyDen.SelectedDate;

        Task<List<SoQuyNgayDto>> tSoQuy = ApiClient.Instance.GetCashbookAsync(tu, den);
        Task<List<PhieuThuDto>> tThu = ApiClient.Instance.GetReceiptsAsync(tu, den);
        Task<List<PhieuChiDto>> tChi = ApiClient.Instance.GetPaymentsAsync(tu, den);
        await Task.WhenAll(tSoQuy, tThu, tChi);

        List<SoQuyNgayDto> dsQuy = tSoQuy.Result;
        _dsPhieuThu = tThu.Result;
        _dsPhieuChi = tChi.Result;

        dg_SoQuyNgay.ItemsSource = dsQuy;

        decimal tongThuTM = dsQuy.Sum(x => x.ThuTienMatChinhThuc);
        decimal tongChiTM = dsQuy.Sum(x => x.ChiTienMatChinhThuc);
        decimal tongThuQR = dsQuy.Sum(x => x.ThuVietQRChinhThuc + x.VietQRTamGiuChoDuyet);
        decimal tongChenhLech = dsQuy.Sum(x => x.ChenhLechTienMatThucTeTrongKet);

        lbl_TongThuTM.Text = $"{tongThuTM:N0} đ";
        lbl_TongChiTM.Text = $"{tongChiTM:N0} đ";
        lbl_TongThuQR.Text = $"{tongThuQR:N0} đ";
        lbl_TongChenhLechKet.Text = $"{tongChenhLech:N0} đ";

        SoQuyNgayDto? homNay = dsQuy.FirstOrDefault(x => x.Ngay.Date == DateTime.Today);
        decimal ketHomNay = homNay?.ChenhLechTienMatThucTeTrongKet ?? 0m;
        lbl_KpiTonKet.Text = $"Két hôm nay: {ketHomNay:N0} đ";

        HienThiDanhSachChungTuQuy();
    }

    private void HienThiDanhSachChungTuQuy()
    {
        if (rdo_XemPhieuThu.IsChecked == true)
        {
            dg_ChungTuQuy.ItemsSource = _dsPhieuThu.Select(x => new ChungTuQuyRowVM(x)).ToList();
        }
        else
        {
            dg_ChungTuQuy.ItemsSource = _dsPhieuChi.Select(x => new ChungTuQuyRowVM(x)).ToList();
        }
    }

    private async Task TaiVietQRAsync()
    {
        if (!SessionContext.IsOwner) return;

        List<VietQRChuaDoiSoatDto> ds = await ApiClient.Instance.GetUnreconciledVietQrAsync();
        dg_VietQR.ItemsSource = ds.Select(x => new VietQrRowVM(x)).ToList();

        int quaHan = ds.Count(x => x.CanhBaoQuaHan24h);
        lbl_KpiVietQr.Text = $"VietQR chờ đối soát: {ds.Count}";
        if (quaHan > 0)
        {
            btn_KpiVietQr.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FEF2F2"));
            lbl_KpiVietQr.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#DC2626"));
            lbl_ThongTinVietQR.Text = $"Có {ds.Count} phiếu thu VietQR chưa đối chiếu sao kê ({quaHan} phiếu quá hạn >= 24 giờ).";
        }
        else if (ds.Count > 0)
        {
            btn_KpiVietQr.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFFBEB"));
            lbl_KpiVietQr.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B45309"));
            lbl_ThongTinVietQR.Text = $"Có {ds.Count} phiếu thu VietQR đang chờ Chủ sở hữu đối chiếu sao kê ngân hàng.";
        }
        else
        {
            btn_KpiVietQr.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F0FDF4"));
            lbl_KpiVietQr.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#16A34A"));
            lbl_ThongTinVietQR.Text = "Tất cả phiếu thu VietQR đều đã được đối chiếu sao kê ngân hàng.";
        }
    }

    private void NapDanhSachChonDoiTuongSoNo()
    {
        string loai = (cbo_LocLoaiSoNo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ALL";
        List<DoiTuongLocItem> items = new() { new DoiTuongLocItem(null, null, "— Tất cả —") };

        if (loai is "ALL" or "KH")
        {
            items.AddRange(_dsKhachHang
                .Where(x => !x.LaMacDinh)
                .Select(x => new DoiTuongLocItem(x.MaKH, null, $"[KH] {x.TenKH}")));
        }
        if (loai is "ALL" or "NCC")
        {
            items.AddRange(_dsNhaCungCap
                .Select(x => new DoiTuongLocItem(null, x.MaNCC, $"[NCC] {x.TenNCC}")));
        }

        cbo_ChonDoiTuongSoNo.ItemsSource = items;
        cbo_ChonDoiTuongSoNo.SelectedIndex = 0;
    }

    private void ChonDoiTuongTrongCombo(int? maKH, int? maNCC)
    {
        if (cbo_ChonDoiTuongSoNo.ItemsSource is not List<DoiTuongLocItem> items) return;
        DoiTuongLocItem? found = items.FirstOrDefault(x => x.MaKH == maKH && x.MaNCC == maNCC);
        if (found is not null)
        {
            cbo_ChonDoiTuongSoNo.SelectedItem = found;
        }
    }

    private async Task TaiSoCongNoAsync()
    {
        if (!SessionContext.IsOwner) return;

        string loai = (cbo_LocLoaiSoNo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ALL";
        DoiTuongLocItem? chon = cbo_ChonDoiTuongSoNo.SelectedItem as DoiTuongLocItem;
        int top = int.TryParse((cbo_TopSoNo.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out int t) ? t : 100;

        List<SoCongNoDto> raw = await ApiClient.Instance.GetDebtLedgerAsync(chon?.MaKH, chon?.MaNCC, top);
        if (chon?.MaKH is null && chon?.MaNCC is null)
        {
            if (loai == "KH") raw = raw.Where(x => x.MaKH.HasValue).ToList();
            else if (loai == "NCC") raw = raw.Where(x => x.MaNCC.HasValue).ToList();
        }

        _dsSoCongNo = raw;
        dg_SoCongNo.ItemsSource = raw.Select(x => new SoCongNoRowVM(x)).ToList();
    }

    // ==================== EVENT HANDLERS ====================

    private void dg_KhachNo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_KhachNo.SelectedItem is not KhachNoRowVM row) return;
        _khDangChon = row.Goc;
        lbl_TenKHChon.Text = _khDangChon.TenKH;
        lbl_DuNoKHChon.Text = $"Dư nợ: {_khDangChon.DuNoPhaiThu:N0} đ";
        txt_SoTienThuNo.Text = _khDangChon.DuNoPhaiThu.ToString("N0", CultureInfo.InvariantCulture);
        txt_GhiChuThuNo.Text = $"Thu nợ khách hàng {_khDangChon.TenKH}";
    }

    private void dg_NccNo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_NccNo.SelectedItem is not NccNoRowVM row) return;
        _nccDangChon = row.Goc;
        lbl_TenNCCChon.Text = _nccDangChon.TenNCC;
        lbl_DuNoNCCChon.Text = $"Dư nợ: {_nccDangChon.DuNoPhaiTra:N0} đ";
        lbl_TkNganHangNCC.Text = string.IsNullOrWhiteSpace(_nccDangChon.NganHang) && string.IsNullOrWhiteSpace(_nccDangChon.SoTaiKhoan)
            ? "Ngân hàng: Chưa cập nhật STK"
            : $"Ngân hàng: {_nccDangChon.NganHang} • STK: {_nccDangChon.SoTaiKhoan}";
        txt_SoTienChiNo.Text = _nccDangChon.DuNoPhaiTra.ToString("N0", CultureInfo.InvariantCulture);
        txt_GhiChuChiNo.Text = $"Trả nợ nhà cung cấp {_nccDangChon.TenNCC}";
    }

    private void cbo_HinhThucThuNo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        string httt = (cbo_HinhThucThuNo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? PaymentMethods.TienMat;
        btn_XemQrThuNo.Visibility = httt == PaymentMethods.VietQR ? Visibility.Visible : Visibility.Collapsed;
    }

    private void btn_Thu50_Click(object sender, RoutedEventArgs e)
    {
        if (_khDangChon is null) return;
        decimal nua = Math.Round(_khDangChon.DuNoPhaiThu / 2m, 0, MidpointRounding.AwayFromZero);
        txt_SoTienThuNo.Text = nua.ToString("N0", CultureInfo.InvariantCulture);
    }

    private void btn_ThuHet_Click(object sender, RoutedEventArgs e)
    {
        if (_khDangChon is null) return;
        txt_SoTienThuNo.Text = _khDangChon.DuNoPhaiThu.ToString("N0", CultureInfo.InvariantCulture);
    }

    private void btn_Chi50_Click(object sender, RoutedEventArgs e)
    {
        if (_nccDangChon is null) return;
        decimal nua = Math.Round(_nccDangChon.DuNoPhaiTra / 2m, 0, MidpointRounding.AwayFromZero);
        txt_SoTienChiNo.Text = nua.ToString("N0", CultureInfo.InvariantCulture);
    }

    private void btn_ChiHet_Click(object sender, RoutedEventArgs e)
    {
        if (_nccDangChon is null) return;
        txt_SoTienChiNo.Text = _nccDangChon.DuNoPhaiTra.ToString("N0", CultureInfo.InvariantCulture);
    }

    private void btn_XemQrThuNo_Click(object sender, RoutedEventArgs e)
    {
        if (_khDangChon is null || !TryParseSoTien(txt_SoTienThuNo.Text, out decimal soTien) || soTien <= 0m)
        {
            MessageBox.Show("Vui lòng chọn khách hàng và nhập số tiền thu hợp lệ để tạo mã VietQR.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string noiDung = $"THU NO KH{_khDangChon.MaKH} {_khDangChon.TenKH}";
        string payload = VietQRBLL.TaoChuoiVietQR(VietQRBLL.MaNganHangMacDinh, VietQRBLL.SoTaiKhoanMacDinh, soTien, noiDung);
        byte[] png = VietQRBLL.TaoAnhQRPngBytes(payload, 8);

        BitmapImage bmp = new();
        using (MemoryStream ms = new(png))
        {
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
        }

        Window winQr = new()
        {
            Title = $"Mã VietQR Thu Nợ — {_khDangChon.TenKH}",
            Width = 380,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Background = Brushes.White,
            Owner = Window.GetWindow(this),
            Content = new StackPanel
            {
                Margin = new Thickness(20),
                Children =
                {
                    new TextBlock { Text = "MÃ VIETQR THU NỢ KHÁCH HÀNG", FontWeight = FontWeights.Bold, FontSize = 15, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#004AAD")), HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = $"{_khDangChon.TenKH} • {soTien:N0} đ", FontWeight = FontWeights.SemiBold, FontSize = 13.5, Margin = new Thickness(0, 4, 0, 12), HorizontalAlignment = HorizontalAlignment.Center },
                    new Image { Source = bmp, Width = 240, Height = 240, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = $"{VietQRBLL.TenNganHangMacDinh}\nSTK: {VietQRBLL.SoTaiKhoanMacDinh}\nChủ TK: {VietQRBLL.ChuTaiKhoanMacDinh}", TextAlignment = TextAlignment.Center, FontSize = 12, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#475569")), Margin = new Thickness(0, 10, 0, 0) }
                }
            }
        };
        winQr.ShowDialog();
    }

    private async void btn_LapPhieuThuNo_Click(object sender, RoutedEventArgs e)
    {
        if (_khDangChon is null)
        {
            MessageBox.Show("Vui lòng chọn khách hàng cần thu nợ.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryParseSoTien(txt_SoTienThuNo.Text, out decimal soTien) || soTien <= 0m)
        {
            MessageBox.Show("Số tiền thu nợ phải lớn hơn 0.", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_SoTienThuNo.Focus();
            return;
        }

        if (soTien > _khDangChon.DuNoPhaiThu)
        {
            MessageBox.Show($"Số tiền thu ({soTien:N0} đ) không được vượt quá dư nợ hiện tại ({_khDangChon.DuNoPhaiThu:N0} đ).", "Vượt quá dư nợ", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string httt = (cbo_HinhThucThuNo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? PaymentMethods.TienMat;
        string? ghiChu = string.IsNullOrWhiteSpace(txt_GhiChuThuNo.Text) ? null : txt_GhiChuThuNo.Text.Trim();

        btn_LapPhieuThuNo.IsEnabled = false;
        try
        {
            CreatedVoucherResponse res = await ApiClient.Instance.CollectDebtAsync(
                new LapPhieuThuNoRequest(_khDangChon.MaKH, soTien, httt, ghiChu));

            await TaiToanBoDuLieuAsync();
            await KhoDuLieuChung.NapTuApiAsync();

            MessageBox.Show(
                $"Lập Phiếu thu nợ thành công!\n• Số phiếu thu: {res.SoChungTu}\n• Khách hàng: {_khDangChon?.TenKH}\n• Số tiền: {soTien:N0} đ ({(httt == PaymentMethods.VietQR ? "VietQR" : "Tiền mặt")})",
                "Đã ghi nhận thu nợ",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lập phiếu thu nợ", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_LapPhieuThuNo.IsEnabled = true;
        }
    }

    private async void btn_LapPhieuChiNo_Click(object sender, RoutedEventArgs e)
    {
        if (_nccDangChon is null)
        {
            MessageBox.Show("Vui lòng chọn nhà cung cấp cần chi trả nợ.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryParseSoTien(txt_SoTienChiNo.Text, out decimal soTien) || soTien <= 0m)
        {
            MessageBox.Show("Số tiền chi trả nợ phải lớn hơn 0.", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_SoTienChiNo.Focus();
            return;
        }

        if (soTien > _nccDangChon.DuNoPhaiTra)
        {
            MessageBox.Show($"Số tiền chi ({soTien:N0} đ) không được vượt quá dư nợ phải trả ({_nccDangChon.DuNoPhaiTra:N0} đ).", "Vượt quá dư nợ", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string httt = (cbo_HinhThucChiNo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? PaymentMethods.TienMat;
        string? ghiChu = string.IsNullOrWhiteSpace(txt_GhiChuChiNo.Text) ? null : txt_GhiChuChiNo.Text.Trim();

        btn_LapPhieuChiNo.IsEnabled = false;
        try
        {
            CreatedVoucherResponse res = await ApiClient.Instance.PayDebtAsync(
                new LapPhieuChiTraNoRequest(_nccDangChon.MaNCC, soTien, httt, ghiChu));

            await TaiToanBoDuLieuAsync();
            await KhoDuLieuChung.NapTuApiAsync();

            MessageBox.Show(
                $"Lập Phiếu chi trả nợ thành công!\n• Số phiếu chi: {res.SoChungTu}\n• Nhà cung cấp: {_nccDangChon?.TenNCC}\n• Số tiền: {soTien:N0} đ ({(httt == PaymentMethods.ChuyenKhoan ? "Chuyển khoản" : "Tiền mặt")})",
                "Đã ghi nhận chi trả nợ",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lập phiếu chi trả nợ", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_LapPhieuChiNo.IsEnabled = true;
        }
    }

    private async void btn_HuyChungTuQuy_Click(object sender, RoutedEventArgs e)
    {
        if (!SessionContext.IsOwner)
        {
            MessageBox.Show("Chỉ Chủ sở hữu mới có quyền hủy phiếu thu / chi.", "Phân quyền", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (dg_ChungTuQuy.SelectedItem is not ChungTuQuyRowVM row)
        {
            MessageBox.Show("Vui lòng chọn một phiếu thu hoặc phiếu chi cần hủy.", "Chưa chọn phiếu", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (row.DaHuy)
        {
            MessageBox.Show("Phiếu này đã được hủy trước đó.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (!row.LaPhieuDocLap)
        {
            MessageBox.Show($"Phiếu {row.SoChungTu} gắn với chứng từ gốc ({row.ChungTuGoc}). Vui lòng hủy trực tiếp Hóa đơn / Phiếu thu mua gốc.", "Không thể hủy độc lập", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string? lyDo = HoiLyDoHuy($"Hủy phiếu {row.SoChungTu} ({row.SoTien:N0} đ)");
        if (string.IsNullOrWhiteSpace(lyDo)) return;

        try
        {
            await ApiClient.Instance.CancelCashVoucherAsync(new HuyPhieuThuChiRequest(row.LoaiPhieuApi, row.MaPhieu, lyDo));
            await TaiToanBoDuLieuAsync();
            await KhoDuLieuChung.NapTuApiAsync();
            MessageBox.Show($"Đã hủy phiếu {row.SoChungTu} và hoàn hồi công nợ tự động.", "Đã hủy phiếu", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể hủy phiếu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void btn_XacNhanSaoKeDong_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: long maPT })
        {
            await XacNhanSaoKeAsync(maPT);
        }
    }

    private async void btn_XacNhanSaoKeChon_Click(object sender, RoutedEventArgs e)
    {
        if (dg_VietQR.SelectedItem is not VietQrRowVM row)
        {
            MessageBox.Show("Vui lòng chọn một phiếu thu VietQR trong danh sách.", "Chưa chọn phiếu", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        await XacNhanSaoKeAsync(row.MaPT);
    }

    private async Task XacNhanSaoKeAsync(long maPT)
    {
        if (!SessionContext.IsOwner)
        {
            MessageBox.Show("Chỉ Chủ sở hữu mới có quyền xác nhận sao kê VietQR.", "Phân quyền", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (MessageBox.Show("Xác nhận đã kiểm tra sao kê ngân hàng và nhận đủ tiền cho phiếu thu VietQR này?",
                "Xác nhận sao kê VietQR", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            await ApiClient.Instance.ConfirmVietQrAsync(maPT);
            await TaiVietQRAsync();
            await TaiSoQuyAsync();
            MessageBox.Show("Đã xác nhận đối chiếu sao kê ngân hàng thành công!", "Hoàn tất đối soát", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể xác nhận sao kê", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void btn_XuatCsvSoCongNo_Click(object sender, RoutedEventArgs e)
    {
        if (_dsSoCongNo.Count == 0)
        {
            MessageBox.Show("Không có dữ liệu Sổ cái Công nợ để xuất.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        SaveFileDialog sfd = new()
        {
            Title = "Xuất biên bản đối soát Sổ cái Công nợ",
            Filter = "CSV (Excel tiếng Việt)|*.csv",
            FileName = $"SoCaiCongNo_{DateTime.Now:yyyyMMdd_HHmm}.csv"
        };

        if (sfd.ShowDialog() != true) return;

        try
        {
            StringBuilder sb = new();
            sb.AppendLine("NgayGhiNhan,LoaiDoiTuong,TenDoiTuong,LoaiGiaoDich,SoChungTu,DuNoTruoc,PhatSinhTang,PhatSinhGiam,DuNoSau,NguoiThucHien,GhiChu");
            foreach (SoCongNoDto r in _dsSoCongNo)
            {
                sb.AppendLine(string.Join(",",
                    Csv(r.NgayGhiNhan.ToString("dd/MM/yyyy HH:mm")),
                    Csv(r.LoaiDoiTuong),
                    Csv(r.TenDoiTuong ?? string.Empty),
                    Csv(r.LoaiGiaoDich),
                    Csv(r.SoChungTu),
                    r.DuNoTruoc.ToString(CultureInfo.InvariantCulture),
                    r.PhatSinhTang.ToString(CultureInfo.InvariantCulture),
                    r.PhatSinhGiam.ToString(CultureInfo.InvariantCulture),
                    r.DuNoSau.ToString(CultureInfo.InvariantCulture),
                    Csv(r.TenNguoiThucHien ?? $"NV #{r.NguoiThucHien}"),
                    Csv(r.GhiChu ?? string.Empty)));
            }

            File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(true));
            MessageBox.Show($"Đã xuất {_dsSoCongNo.Count} dòng đối soát công nợ tới:\n{sfd.FileName}", "Xuất tệp thành công", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Lỗi xuất tệp CSV", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private string? HoiLyDoHuy(string tieuDe)
    {
        TextBox txt = new() { Height = 34, Padding = new Thickness(8, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
        string? ketQua = null;

        Window dlg = new()
        {
            Title = tieuDe,
            Width = 420,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Background = Brushes.White,
            Owner = Window.GetWindow(this)
        };

        Button btnOk = new() { Content = "Xác nhận hủy", Style = (Style)FindResource("PrimaryButtonStyle"), Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#DC2626")) };
        Button btnCancel = new() { Content = "Đóng", Style = (Style)FindResource("SecondaryButtonStyle"), Margin = new Thickness(0, 0, 8, 0) };

        btnOk.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txt.Text))
            {
                MessageBox.Show("Vui lòng nhập lý do hủy phiếu.", "Thiếu lý do", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            ketQua = txt.Text.Trim();
            dlg.DialogResult = true;
        };
        btnCancel.Click += (_, _) => dlg.DialogResult = false;

        StackPanel btnPanel = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        btnPanel.Children.Add(btnCancel);
        btnPanel.Children.Add(btnOk);

        dlg.Content = new StackPanel
        {
            Margin = new Thickness(20),
            Children =
            {
                new TextBlock { Text = tieuDe, FontWeight = FontWeights.Bold, FontSize = 15, Margin = new Thickness(0, 0, 0, 6) },
                new TextBlock { Text = "Nhập lý do hủy chứng từ (bắt buộc lưu vết kiểm toán):", FontSize = 12.5, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#64748B")), Margin = new Thickness(0, 0, 0, 8) },
                txt,
                btnPanel
            }
        };

        return dlg.ShowDialog() == true ? ketQua : null;
    }

    private async void tab_CongNo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || !ReferenceEquals(e.Source, tab_CongNo)) return;
        try
        {
            if (tab_CongNo.SelectedIndex == 1) await TaiSoQuyAsync();
            else if (tab_CongNo.SelectedIndex == 2 && SessionContext.IsOwner) await TaiVietQRAsync();
            else if (tab_CongNo.SelectedIndex == 3 && SessionContext.IsOwner) await TaiSoCongNoAsync();
        }
        catch { }
    }

    private async void btn_LamMoiGachNo_Click(object sender, RoutedEventArgs e) => await TaiToanBoDuLieuAsync();
    private async void btn_TaiSoQuy_Click(object sender, RoutedEventArgs e) => await TaiSoQuyAsync();
    private async void btn_TaiVietQR_Click(object sender, RoutedEventArgs e) => await TaiVietQRAsync();
    private async void btn_TaiSoCongNo_Click(object sender, RoutedEventArgs e) => await TaiSoCongNoAsync();

    private void rdo_LoaiPhieuQuy_Checked(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) HienThiDanhSachChungTuQuy();
    }

    private async void cbo_LocLoaiSoNo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        NapDanhSachChonDoiTuongSoNo();
        await TaiSoCongNoAsync();
    }

    private async void btn_KyHomNay_Click(object sender, RoutedEventArgs e)
    {
        dp_SoQuyTu.SelectedDate = DateTime.Today;
        dp_SoQuyDen.SelectedDate = DateTime.Today;
        await TaiSoQuyAsync();
    }

    private async void btn_Ky7Ngay_Click(object sender, RoutedEventArgs e)
    {
        dp_SoQuyTu.SelectedDate = DateTime.Today.AddDays(-6);
        dp_SoQuyDen.SelectedDate = DateTime.Today;
        await TaiSoQuyAsync();
    }

    private async void btn_KyThangNay_Click(object sender, RoutedEventArgs e)
    {
        dp_SoQuyTu.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        dp_SoQuyDen.SelectedDate = DateTime.Today;
        await TaiSoQuyAsync();
    }

    private void btn_KpiGachNo_Click(object sender, RoutedEventArgs e) => tab_CongNo.SelectedIndex = 0;
    private void btn_KpiSoQuy_Click(object sender, RoutedEventArgs e) => tab_CongNo.SelectedIndex = 1;
    private void btn_KpiVietQr_Click(object sender, RoutedEventArgs e)
    {
        if (SessionContext.IsOwner) tab_CongNo.SelectedIndex = 2;
    }

    private static bool TryParseSoTien(string? text, out decimal value)
    {
        string clean = (text ?? string.Empty).Replace(",", "").Replace(".", "").Replace(" ", "").Replace("đ", "");
        return decimal.TryParse(clean, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }

    private static string Csv(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";

    private static void ChonComboBoxTag(ComboBox cbo, string tag)
    {
        foreach (object item in cbo.Items)
        {
            if (item is ComboBoxItem cbi && string.Equals(cbi.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                cbo.SelectedItem = cbi;
                return;
            }
        }
    }

    private sealed record DoiTuongLocItem(int? MaKH, int? MaNCC, string TenHienThi);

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

    private void DatePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is DatePicker dp && dp.IsKeyboardFocusWithin)
            DatConTroCuoiDatePicker(dp);
    }

    private void DatePicker_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is DatePicker dp && e.Key == Key.Enter)
        {
            ChuanHoaNgayDatePicker(dp, datConTroCuoi: true);
            e.Handled = true;
        }
    }

    private sealed class KhachNoRowVM
    {
        public KhachHangDto Goc { get; }
        public string TenKH => Goc.TenKH;
        public string LoaiHienThi => Goc.LoaiKhachHang == CustomerTypes.DaiLy ? "Đại lý" : Goc.LoaiKhachHang == CustomerTypes.NhaHang ? "Nhà hàng" : "Khách lẻ";
        public string SoDienThoai => string.IsNullOrWhiteSpace(Goc.SoDienThoai) ? "—" : Goc.SoDienThoai;
        public decimal DuNoPhaiThu => Goc.DuNoPhaiThu;
        public KhachNoRowVM(KhachHangDto goc) => Goc = goc;
    }

    private sealed class NccNoRowVM
    {
        public NhaCungCapDto Goc { get; }
        public string TenNCC => Goc.TenNCC;
        public string TaiKhoanHienThi => string.IsNullOrWhiteSpace(Goc.NganHang) && string.IsNullOrWhiteSpace(Goc.SoTaiKhoan) ? "—" : $"{Goc.NganHang} • {Goc.SoTaiKhoan}".Trim(' ', '•');
        public decimal DuNoPhaiTra => Goc.DuNoPhaiTra;
        public NccNoRowVM(NhaCungCapDto goc) => Goc = goc;
    }

    private sealed class ChungTuQuyRowVM
    {
        public long MaPhieu { get; }
        public string LoaiPhieuApi { get; }
        public string SoChungTu { get; }
        public DateTime NgayLap { get; }
        public string TenDoiTac { get; }
        public string ChungTuGoc { get; }
        public bool LaPhieuDocLap { get; }
        public string HinhThucHienThi { get; }
        public decimal SoTien { get; }
        public string MauSoTien { get; }
        public bool DaHuy { get; }
        public string TenTrangThai { get; }
        public string MauNenTrangThai { get; }
        public string MauChuTrangThai { get; }
        public string NguoiLap { get; }
        public string GhiChuHienThi { get; }

        public ChungTuQuyRowVM(PhieuThuDto pt)
        {
            MaPhieu = pt.MaPT;
            LoaiPhieuApi = "PhieuThu";
            SoChungTu = pt.SoPhieuThu;
            NgayLap = pt.NgayThu;
            TenDoiTac = pt.TenKH;
            LaPhieuDocLap = !pt.MaHD.HasValue;
            ChungTuGoc = string.IsNullOrWhiteSpace(pt.SoHoaDon) ? "Gạch nợ độc lập" : pt.SoHoaDon;
            HinhThucHienThi = pt.HinhThucTT == PaymentMethods.VietQR ? "VietQR" : "Tiền mặt";
            SoTien = pt.SoTien;
            MauSoTien = pt.TrangThai == 2 ? "#94A3B8" : "#16A34A";
            DaHuy = pt.TrangThai == 2;
            TenTrangThai = pt.TrangThai == 2 ? "Đã hủy" : (pt.HinhThucTT == PaymentMethods.VietQR && !pt.DaXacNhanSaoKe ? "Chờ sao kê" : "Hiệu lực");
            MauNenTrangThai = pt.TrangThai == 2 ? "#FEE2E2" : (pt.HinhThucTT == PaymentMethods.VietQR && !pt.DaXacNhanSaoKe ? "#FEF3C7" : "#DCFCE7");
            MauChuTrangThai = pt.TrangThai == 2 ? "#DC2626" : (pt.HinhThucTT == PaymentMethods.VietQR && !pt.DaXacNhanSaoKe ? "#B45309" : "#15803D");
            NguoiLap = pt.NguoiLap;
            GhiChuHienThi = pt.TrangThai == 2 && !string.IsNullOrWhiteSpace(pt.LyDoHuy) ? $"Hủy: {pt.LyDoHuy}" : (pt.GhiChu ?? "—");
        }

        public ChungTuQuyRowVM(PhieuChiDto pc)
        {
            MaPhieu = pc.MaPC;
            LoaiPhieuApi = "PhieuChi";
            SoChungTu = pc.SoPhieuChi;
            NgayLap = pc.NgayChi;
            TenDoiTac = pc.TenNCC;
            LaPhieuDocLap = !pc.MaPTM.HasValue;
            ChungTuGoc = string.IsNullOrWhiteSpace(pc.SoPhieuThuMua) ? "Trả nợ độc lập" : pc.SoPhieuThuMua;
            HinhThucHienThi = pc.HinhThucTT == PaymentMethods.ChuyenKhoan ? "Chuyển khoản" : "Tiền mặt";
            SoTien = pc.SoTien;
            MauSoTien = pc.TrangThai == 2 ? "#94A3B8" : "#DC2626";
            DaHuy = pc.TrangThai == 2;
            TenTrangThai = pc.TrangThai == 2 ? "Đã hủy" : "Hiệu lực";
            MauNenTrangThai = pc.TrangThai == 2 ? "#FEE2E2" : "#DCFCE7";
            MauChuTrangThai = pc.TrangThai == 2 ? "#DC2626" : "#15803D";
            NguoiLap = pc.NguoiLap;
            GhiChuHienThi = pc.TrangThai == 2 && !string.IsNullOrWhiteSpace(pc.LyDoHuy) ? $"Hủy: {pc.LyDoHuy}" : (pc.GhiChu ?? "—");
        }
    }

    private sealed class VietQrRowVM
    {
        public long MaPT { get; }
        public string SoPhieuThu { get; }
        public DateTime NgayThu { get; }
        public string TenKH { get; }
        public string SoHoaDonHienThi { get; }
        public decimal SoTien { get; }
        public string NguoiThu { get; }
        public string ThoiGianChoHienThi { get; }
        public string MauNenCanhBao { get; }
        public string MauChuCanhBao { get; }
        public string GhiChu { get; }

        public VietQrRowVM(VietQRChuaDoiSoatDto dto)
        {
            MaPT = dto.MaPT;
            SoPhieuThu = dto.SoPhieuThu;
            NgayThu = dto.NgayThu;
            TenKH = dto.TenKH;
            SoHoaDonHienThi = string.IsNullOrWhiteSpace(dto.SoHoaDon) ? "Phiếu thu nợ" : dto.SoHoaDon;
            SoTien = dto.SoTien;
            NguoiThu = dto.NguoiThu;
            ThoiGianChoHienThi = dto.CanhBaoQuaHan24h ? $"Quá hạn ({dto.SoGioChoXacNhan}h)" : $"Chờ {dto.SoGioChoXacNhan}h";
            MauNenCanhBao = dto.CanhBaoQuaHan24h ? "#FEE2E2" : "#FEF3C7";
            MauChuCanhBao = dto.CanhBaoQuaHan24h ? "#DC2626" : "#B45309";
            GhiChu = string.IsNullOrWhiteSpace(dto.GhiChu) ? "—" : dto.GhiChu;
        }
    }

    private sealed class SoCongNoRowVM
    {
        public DateTime NgayGhiNhan { get; }
        public string TenLoaiDoiTuong { get; }
        public string MauNenDoiTuong { get; }
        public string MauChuDoiTuong { get; }
        public string TenDoiTuongHienThi { get; }
        public string TenGiaoDich { get; }
        public string SoChungTu { get; }
        public decimal DuNoTruoc { get; }
        public decimal PhatSinhTang { get; }
        public decimal PhatSinhGiam { get; }
        public decimal DuNoSau { get; }
        public string TenNguoiThucHienHienThi { get; }
        public string GhiChu { get; }

        public SoCongNoRowVM(SoCongNoDto dto)
        {
            NgayGhiNhan = dto.NgayGhiNhan;
            bool laKh = dto.MaKH.HasValue;
            TenLoaiDoiTuong = laKh ? "Khách hàng" : "NCC";
            MauNenDoiTuong = laKh ? "#EFF6FF" : "#F0FDF4";
            MauChuDoiTuong = laKh ? "#0070F4" : "#15803D";
            TenDoiTuongHienThi = !string.IsNullOrWhiteSpace(dto.TenDoiTuong) ? dto.TenDoiTuong : (laKh ? $"KH #{dto.MaKH}" : $"NCC #{dto.MaNCC}");
            TenGiaoDich = dto.LoaiGiaoDich switch
            {
                "HOA_DON" => "Hóa đơn ghi nợ",
                "PHIEU_THU" => "Phiếu thu nợ",
                "HUY_HOA_DON" => "Hủy hóa đơn",
                "HUY_PHIEU_THU" => "Hủy phiếu thu",
                "PHIEU_THU_MUA" => "Thu mua ghi nợ",
                "PHIEU_CHI" => "Phiếu chi trả nợ",
                "HUY_PTM" => "Hủy thu mua",
                "HUY_PHIEU_CHI" => "Hủy phiếu chi",
                _ => dto.LoaiGiaoDich
            };
            SoChungTu = dto.SoChungTu;
            DuNoTruoc = dto.DuNoTruoc;
            PhatSinhTang = dto.PhatSinhTang;
            PhatSinhGiam = dto.PhatSinhGiam;
            DuNoSau = dto.DuNoSau;
            TenNguoiThucHienHienThi = !string.IsNullOrWhiteSpace(dto.TenNguoiThucHien) ? dto.TenNguoiThucHien : $"NV #{dto.NguoiThucHien}";
            GhiChu = string.IsNullOrWhiteSpace(dto.GhiChu) ? "—" : dto.GhiChu;
        }
    }
}
