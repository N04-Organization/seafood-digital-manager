using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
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
    private static readonly SolidColorBrush QrRedBgBrush = TaoBrushDongBang(254, 242, 242);
    private static readonly SolidColorBrush QrRedFgBrush = TaoBrushDongBang(220, 38, 38);
    private static readonly SolidColorBrush QrAmberBgBrush = TaoBrushDongBang(255, 251, 235);
    private static readonly SolidColorBrush QrAmberFgBrush = TaoBrushDongBang(180, 83, 9);
    private static readonly SolidColorBrush QrGreenBgBrush = TaoBrushDongBang(240, 253, 244);
    private static readonly SolidColorBrush QrGreenFgBrush = TaoBrushDongBang(22, 163, 74);
    private static readonly SolidColorBrush DialogAccentBrush = TaoBrushDongBang(0, 74, 173);
    private static readonly SolidColorBrush DialogMutedBrush = TaoBrushDongBang(71, 85, 105);
    private static readonly SolidColorBrush DialogGrayBrush = TaoBrushDongBang(100, 116, 139);
    private static readonly SolidColorBrush QuyenChuBgBrush = TaoBrushDongBang(239, 246, 255);
    private static readonly SolidColorBrush QuyenChuFgBrush = TaoBrushDongBang(29, 78, 216);
    private static readonly SolidColorBrush QuyenNvBgBrush = TaoBrushDongBang(254, 243, 199);
    private static readonly SolidColorBrush QuyenNvFgBrush = TaoBrushDongBang(146, 64, 14);

    private static SolidColorBrush TaoBrushDongBang(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private List<KhachHangDto> _dsKhachHang = new();
    private List<NhaCungCapDto> _dsNhaCungCap = new();
    private List<PhieuThuDto> _dsPhieuThu = new();
    private List<PhieuChiDto> _dsPhieuChi = new();
    private List<VietQRChuaDoiSoatDto> _dsVietQr = new();
    private List<SoCongNoDto> _dsSoCongNo = new();
    private List<SoCongNoDto> _dsSoCongNoHienThi = new();

    private KhachHangDto? _khDangChon;
    private NhaCungCapDto? _nccDangChon;
    private DateTime? _ngayDangXemChungTu;
    private bool _dangTuCapNhat;
    private bool _dangChuyenTabTuCode;
    private bool _dangNapBoLocSoNo;
    private bool _dangXacNhanQr;
    private bool _dangTaiDuLieu;
    private bool _dangLapPhieuThu;
    private bool _dangLapPhieuChi;
    private bool _dangHuyChungTu;
    private int _phienBanDaNap = -1;

    public ucCongNoThuChi()
    {
        InitializeComponent();
        dp_SoQuyTu.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        dp_SoQuyDen.SelectedDate = DateTime.Today;
        PreviewKeyDown += UcCongNoThuChi_PreviewKeyDown;
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
        KhoDuLieuChung.DuLieuThayDoi += KhoDuLieuChung_DuLieuThayDoi;

        ApDungPhanQuyen();
        if (!_dangChuyenTabTuCode && _phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
            await TaiToanBoDuLieuAsync();

        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (tab_CongNo.SelectedItem is TabItem active && active.IsVisible)
                active.Focus();
            else
                tab_GachNo.Focus();
        });
    }

    private void UserControl_Unloaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
    }

    private async void KhoDuLieuChung_DuLieuThayDoi()
    {
        if (_dangTuCapNhat || !IsLoaded || _phienBanDaNap == KhoDuLieuChung.PhienBanDuLieu) return;
        await Dispatcher.InvokeAsync(async () =>
        {
            if (!_dangTuCapNhat && IsLoaded && _phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
                await TaiToanBoDuLieuAsync();
        });
    }

    private void ApDungPhanQuyen()
    {
        bool isOwner = SessionContext.IsOwner;
        bd_QuyenCongNo.Background = isOwner ? QuyenChuBgBrush : QuyenNvBgBrush;
        lbl_QuyenCongNo.Foreground = isOwner ? QuyenChuFgBrush : QuyenNvFgBrush;
        lbl_QuyenCongNo.Text = isOwner ? "Quyền: Chủ sở hữu" : "Quyền: Nhân viên (Thu / Chi & Quỹ)";

        btn_HuyChungTuQuy.Visibility = isOwner ? Visibility.Visible : Visibility.Collapsed;
        tab_VietQR.Visibility = isOwner ? Visibility.Visible : Visibility.Collapsed;
        tab_SoCaiCongNo.Visibility = isOwner ? Visibility.Visible : Visibility.Collapsed;
        bd_KpiVietQr.Visibility = isOwner ? Visibility.Visible : Visibility.Collapsed;

        if (!isOwner && tab_CongNo.SelectedIndex >= 2)
            tab_CongNo.SelectedIndex = 0;
    }

    public async void MoTabVaChonDoiTuong(int tabIndex, int? maKH, int? maNCC)
    {
        if (!SessionContext.IsOwner && tabIndex >= 2)
            tabIndex = 0;

        _dangChuyenTabTuCode = true;
        try
        {
            tab_CongNo.SelectedIndex = Math.Clamp(tabIndex, 0, tab_CongNo.Items.Count - 1);
            await TaiToanBoDuLieuAsync();

            if (tabIndex == 0)
            {
                txt_TimKhachNo.Text = string.Empty;
                txt_TimNccNo.Text = string.Empty;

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
                _dangNapBoLocSoNo = true;
                try
                {
                    if (maKH.HasValue)
                    {
                        ChonComboBoxTag(cbo_LocLoaiSoNo, "KH");
                        NapDanhSachChonDoiTuongSoNo();
                        ChonDoiTuongTrongCombo(maKH.Value, null);
                    }
                    else if (maNCC.HasValue)
                    {
                        ChonComboBoxTag(cbo_LocLoaiSoNo, "NCC");
                        NapDanhSachChonDoiTuongSoNo();
                        ChonDoiTuongTrongCombo(null, maNCC.Value);
                    }
                }
                finally
                {
                    _dangNapBoLocSoNo = false;
                }

                await TaiSoCongNoAsync();
            }
        }
        finally
        {
            _dangChuyenTabTuCode = false;
        }
    }

    private async Task TaiToanBoDuLieuAsync()
    {
        if (!SessionContext.IsAuthenticated || _dangTaiDuLieu) return;

        _dangTaiDuLieu = true;
        try
        {
            if (SessionContext.IsOwner)
            {
                await Task.WhenAll(
                    TaiDanhSachCongNoAsync(),
                    TaiSoQuyAsync(),
                    TaiVietQRAsync(),
                    TaiSoCongNoAsync());
                NapDanhSachChonDoiTuongSoNo();
            }
            else
            {
                await Task.WhenAll(
                    TaiDanhSachCongNoAsync(),
                    TaiSoQuyAsync());
            }
            _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể tải dữ liệu Công nợ & Sổ quỹ", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangTaiDuLieu = false;
        }
    }

    private async Task TaiDanhSachCongNoAsync()
    {
        Task<List<KhachHangDto>> tKh = ApiClient.Instance.GetCustomersAsync(loai: null, onlyActive: false);
        Task<List<NhaCungCapDto>> tNcc = ApiClient.Instance.GetSuppliersAsync(onlyActive: false);
        await Task.WhenAll(tKh, tNcc);

        _dsKhachHang = tKh.Result;
        _dsNhaCungCap = tNcc.Result;

        CapNhatDanhSachKhachNo();
        CapNhatDanhSachNccNo();

        decimal tongPhaiThu = _dsKhachHang.Sum(x => x.DuNoPhaiThu);
        decimal tongPhaiTra = _dsNhaCungCap.Sum(x => x.DuNoPhaiTra);
        lbl_KpiPhaiThu.Text = $"Phải thu KH: {tongPhaiThu:N0} VNĐ";
        lbl_KpiPhaiTra.Text = $"Phải trả NCC: {tongPhaiTra:N0} VNĐ";
    }

    private void CapNhatDanhSachKhachNo()
    {
        string tuKhoa = txt_TimKhachNo.Text.Trim();
        IEnumerable<KhachHangDto> query = _dsKhachHang.Where(x => x.DuNoPhaiThu > 0m);
        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            query = query.Where(x =>
                x.TenKH.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(x.SoDienThoai) && x.SoDienThoai.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)));
        }

        List<KhachNoRowVM> dsKhNo = query
            .OrderByDescending(x => x.DuNoPhaiThu)
            .Select(x => new KhachNoRowVM(x))
            .ToList();

        dg_KhachNo.ItemsSource = dsKhNo;
        bd_TrongKhachNo.Visibility = dsKhNo.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        lbl_TrongKhachNo.Text = string.IsNullOrWhiteSpace(tuKhoa)
            ? "Hiện không có khách hàng nào còn dư nợ phải thu."
            : "Không tìm thấy khách hàng còn nợ phù hợp.";

        if (_khDangChon is not null)
            dg_KhachNo.SelectedItem = dsKhNo.FirstOrDefault(x => x.Goc.MaKH == _khDangChon.MaKH);

        if (dg_KhachNo.SelectedItem is null && dsKhNo.Count > 0)
        {
            dg_KhachNo.SelectedIndex = 0;
        }
        else if (dsKhNo.Count == 0)
        {
            _khDangChon = null;
            lbl_TenKHChon.Text = string.IsNullOrWhiteSpace(tuKhoa)
                ? "Không có khách hàng còn dư nợ"
                : "Không tìm thấy khách hàng phù hợp";
            lbl_DuNoKHChon.Text = "Dư nợ: 0 VNĐ";
            txt_SoTienThuNo.Text = string.Empty;
            txt_GhiChuThuNo.Text = string.Empty;
        }

        CapNhatTrangThaiFormThuNo();
    }

    private void CapNhatDanhSachNccNo()
    {
        string tuKhoa = txt_TimNccNo.Text.Trim();
        IEnumerable<NhaCungCapDto> query = _dsNhaCungCap.Where(x => x.DuNoPhaiTra > 0m);
        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            query = query.Where(x =>
                x.TenNCC.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(x.SoDienThoai) && x.SoDienThoai.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(x.NganHang) && x.NganHang.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(x.SoTaiKhoan) && x.SoTaiKhoan.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)));
        }

        List<NccNoRowVM> dsNccNo = query
            .OrderByDescending(x => x.DuNoPhaiTra)
            .Select(x => new NccNoRowVM(x))
            .ToList();

        dg_NccNo.ItemsSource = dsNccNo;
        bd_TrongNccNo.Visibility = dsNccNo.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        lbl_TrongNccNo.Text = string.IsNullOrWhiteSpace(tuKhoa)
            ? "Hiện không có nhà cung cấp nào còn dư nợ phải trả."
            : "Không tìm thấy nhà cung cấp còn nợ phù hợp.";

        if (_nccDangChon is not null)
            dg_NccNo.SelectedItem = dsNccNo.FirstOrDefault(x => x.Goc.MaNCC == _nccDangChon.MaNCC);

        if (dg_NccNo.SelectedItem is null && dsNccNo.Count > 0)
        {
            dg_NccNo.SelectedIndex = 0;
        }
        else if (dsNccNo.Count == 0)
        {
            _nccDangChon = null;
            lbl_TenNCCChon.Text = string.IsNullOrWhiteSpace(tuKhoa)
                ? "Không có nhà cung cấp còn dư nợ"
                : "Không tìm thấy nhà cung cấp phù hợp";
            lbl_DuNoNCCChon.Text = "Dư nợ: 0 VNĐ";
            lbl_TkNganHangNCC.Text = "Ngân hàng: —";
            txt_SoTienChiNo.Text = string.Empty;
            txt_GhiChuChiNo.Text = string.Empty;
        }

        CapNhatTrangThaiFormChiNo();
    }

    private void CapNhatTrangThaiFormThuNo()
    {
        bool coKhach = _khDangChon is not null;
        pnl_FormThuNo.IsEnabled = coKhach;
        btn_LapPhieuThuNo.IsEnabled = coKhach;
        btn_XemQrThuNo.IsEnabled = coKhach;
    }

    private void CapNhatTrangThaiFormChiNo()
    {
        bool coNcc = _nccDangChon is not null;
        pnl_FormChiNo.IsEnabled = coNcc;
        btn_LapPhieuChiNo.IsEnabled = coNcc;
    }

    private async Task TaiSoQuyAsync()
    {
        DateTime? tu = dp_SoQuyTu.SelectedDate;
        DateTime? den = dp_SoQuyDen.SelectedDate;

        if (tu.HasValue && den.HasValue && tu.Value.Date > den.Value.Date)
        {
            MessageBox.Show("Từ ngày không được lớn hơn Đến ngày!", "Khoảng ngày không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(dp_SoQuyTu);
            return;
        }

        Task<List<SoQuyNgayDto>> tSoQuy = ApiClient.Instance.GetCashbookAsync(tu, den);
        Task<List<PhieuThuDto>> tThu = ApiClient.Instance.GetReceiptsAsync(tu, den);
        Task<List<PhieuChiDto>> tChi = ApiClient.Instance.GetPaymentsAsync(tu, den);
        await Task.WhenAll(tSoQuy, tThu, tChi);

        List<SoQuyNgayDto> dsQuy = tSoQuy.Result;
        _dsPhieuThu = tThu.Result;
        _dsPhieuChi = tChi.Result;

        dg_SoQuyNgay.ItemsSource = dsQuy;
        lbl_TieuDeSoQuyNgay.Text = dsQuy.Count > 0 ? $"Tổng hợp theo ngày ({dsQuy.Count} dòng)" : "Tổng hợp theo ngày";
        bd_TrongSoQuyNgay.Visibility = dsQuy.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (dsQuy.Count > 0) dg_SoQuyNgay.SelectedIndex = 0;

        decimal tongThuTM = dsQuy.Sum(x => x.ThuTienMatChinhThuc);
        decimal tongChiTM = dsQuy.Sum(x => x.ChiTienMatChinhThuc);
        decimal tongThuQR = dsQuy.Sum(x => x.ThuVietQRChinhThuc + x.VietQRTamGiuChoDuyet);
        decimal tongChenhLech = dsQuy.Sum(x => x.ChenhLechTienMatThucTeTrongKet);

        lbl_TongThuTM.Text = $"{tongThuTM:N0} VNĐ";
        lbl_TongChiTM.Text = $"{tongChiTM:N0} VNĐ";
        lbl_TongThuQR.Text = $"{tongThuQR:N0} VNĐ";
        lbl_TongChenhLechKet.Text = $"{tongChenhLech:N0} VNĐ";

        SoQuyNgayDto? homNay = dsQuy.FirstOrDefault(x => x.Ngay.Date == DateTime.Today);
        decimal ketHomNay = homNay?.ChenhLechTienMatThucTeTrongKet ?? 0m;
        lbl_KpiTonKet.Text = $"Két hôm nay: {ketHomNay:N0} VNĐ";

        if (ovl_ChiTietChungTuQuy.Visibility == Visibility.Visible && _ngayDangXemChungTu.HasValue)
        {
            SoQuyNgayDto? dongMoi = dsQuy.FirstOrDefault(x => x.Ngay.Date == _ngayDangXemChungTu.Value.Date);
            if (dongMoi is not null)
            {
                lbl_TomTatPopupChungTu.Text = $"Thu tiền mặt: {dongMoi.ThuTienMatChinhThuc:N0} VNĐ  •  Chi tiền mặt: {dongMoi.ChiTienMatChinhThuc:N0} VNĐ  •  Thu VietQR: {dongMoi.ThuVietQRChinhThuc:N0} VNĐ";
            }
            HienThiDanhSachChungTuQuy();
        }
    }

    private void dg_SoQuyNgay_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        DependencyObject? cur = e.OriginalSource as DependencyObject;
        while (cur is not null && cur is not DataGridRow)
            cur = VisualTreeHelper.GetParent(cur);

        if (cur is DataGridRow { Item: SoQuyNgayDto ngayRow })
        {
            MoPopupChungTuTheoNgay(ngayRow);
        }
    }

    private void MoPopupChungTuTheoNgay(SoQuyNgayDto ngayRow)
    {
        _ngayDangXemChungTu = ngayRow.Ngay.Date;
        lbl_TieuDePopupChungTu.Text = $"Chi tiết chứng từ ngày {ngayRow.Ngay:dd/MM/yyyy}";
        lbl_TomTatPopupChungTu.Text = $"Thu tiền mặt: {ngayRow.ThuTienMatChinhThuc:N0} VNĐ  •  Chi tiền mặt: {ngayRow.ChiTienMatChinhThuc:N0} VNĐ  •  Thu VietQR: {ngayRow.ThuVietQRChinhThuc:N0} VNĐ";

        if (!string.IsNullOrEmpty(txt_TimChungTuQuy.Text))
            txt_TimChungTuQuy.Text = string.Empty;

        int soThu = _dsPhieuThu.Count(x => x.NgayThu.Date == _ngayDangXemChungTu.Value.Date);
        int soChi = _dsPhieuChi.Count(x => x.NgayChi.Date == _ngayDangXemChungTu.Value.Date);
        if (soThu == 0 && soChi > 0)
            rdo_XemPhieuChi.IsChecked = true;
        else
            rdo_XemPhieuThu.IsChecked = true;

        ovl_ChiTietChungTuQuy.Visibility = Visibility.Visible;
        HienThiDanhSachChungTuQuy();

        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (dg_ChungTuQuy.Items.Count > 0)
                FocusDataGridRow(dg_ChungTuQuy, 0);
            else
                FocusControl(txt_TimChungTuQuy);
        });
    }

    private void DongPopupChungTuQuy()
    {
        if (ovl_ChiTietChungTuQuy.Visibility != Visibility.Visible) return;
        ovl_ChiTietChungTuQuy.Visibility = Visibility.Collapsed;
        _ngayDangXemChungTu = null;

        if (tab_CongNo.SelectedItem == tab_SoQuy && dg_SoQuyNgay.Items.Count > 0)
        {
            int idx = Math.Max(0, dg_SoQuyNgay.SelectedIndex);
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () => FocusDataGridRow(dg_SoQuyNgay, idx));
        }
    }

    private void btn_DongPopupChungTu_Click(object sender, RoutedEventArgs e) => DongPopupChungTuQuy();

    private void ovl_ChiTietChungTuQuy_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DongPopupChungTuQuy();

    private void pnl_PopupChungTuQuy_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private void HienThiDanhSachChungTuQuy()
    {
        IEnumerable<PhieuThuDto> dsThuLoc = _ngayDangXemChungTu.HasValue
            ? _dsPhieuThu.Where(x => x.NgayThu.Date == _ngayDangXemChungTu.Value.Date)
            : _dsPhieuThu;
        IEnumerable<PhieuChiDto> dsChiLoc = _ngayDangXemChungTu.HasValue
            ? _dsPhieuChi.Where(x => x.NgayChi.Date == _ngayDangXemChungTu.Value.Date)
            : _dsPhieuChi;

        int soThu = dsThuLoc.Count();
        int soChi = dsChiLoc.Count();
        rdo_XemPhieuThu.Content = $"Phiếu Thu (KH) ({soThu})";
        rdo_XemPhieuChi.Content = $"Phiếu Chi (NCC) ({soChi})";

        IEnumerable<ChungTuQuyRowVM> source = rdo_XemPhieuThu.IsChecked == true
            ? dsThuLoc.Select(x => new ChungTuQuyRowVM(x))
            : dsChiLoc.Select(x => new ChungTuQuyRowVM(x));

        string tuKhoa = txt_TimChungTuQuy.Text.Trim();
        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            source = source.Where(x =>
                x.SoChungTu.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                x.TenDoiTac.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                x.ChungTuGoc.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                x.NguoiLap.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                x.GhiChuHienThi.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase));
        }

        List<ChungTuQuyRowVM> list = source.ToList();
        dg_ChungTuQuy.ItemsSource = list;
        bd_TrongChungTuQuy.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        btn_InChungTuQuy.IsEnabled = list.Count > 0;
        btn_HuyChungTuQuy.IsEnabled = list.Count > 0;
        lbl_DemChungTuQuy.Text = list.Count > 0
            ? $"Hiển thị {list.Count} bản ghi  •  Nhấp đúp hoặc nhấn Enter để in phiếu  •  Nhấn Esc để đóng"
            : "Không có bản ghi nào phù hợp  •  Nhấn Esc để đóng";
        if (list.Count > 0) dg_ChungTuQuy.SelectedIndex = 0;
    }

    private async Task TaiVietQRAsync()
    {
        if (!SessionContext.IsOwner) return;

        _dsVietQr = await ApiClient.Instance.GetUnreconciledVietQrAsync();
        HienThiDanhSachVietQr();

        int quaHan = _dsVietQr.Count(x => x.CanhBaoQuaHan24h);
        lbl_KpiVietQr.Text = $"VietQR chờ đối soát: {_dsVietQr.Count}";
        if (quaHan > 0)
        {
            bd_KpiVietQr.Background = QrRedBgBrush;
            lbl_KpiVietQr.Foreground = QrRedFgBrush;
            lbl_ThongTinVietQR.Text = $"Có {_dsVietQr.Count} phiếu thu VietQR chưa đối chiếu sao kê ({quaHan} phiếu quá hạn >= 24 giờ).";
        }
        else if (_dsVietQr.Count > 0)
        {
            bd_KpiVietQr.Background = QrAmberBgBrush;
            lbl_KpiVietQr.Foreground = QrAmberFgBrush;
            lbl_ThongTinVietQR.Text = $"Có {_dsVietQr.Count} phiếu thu VietQR đang chờ Chủ sở hữu đối chiếu sao kê ngân hàng.";
        }
        else
        {
            bd_KpiVietQr.Background = QrGreenBgBrush;
            lbl_KpiVietQr.Foreground = QrGreenFgBrush;
            lbl_ThongTinVietQR.Text = "Tất cả phiếu thu VietQR đều đã được đối chiếu sao kê ngân hàng.";
        }
    }

    private void HienThiDanhSachVietQr()
    {
        string tuKhoa = txt_TimVietQR.Text.Trim();
        IEnumerable<VietQRChuaDoiSoatDto> query = _dsVietQr;
        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            query = query.Where(x =>
                x.SoPhieuThu.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                x.TenKH.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(x.SoHoaDon) && x.SoHoaDon.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(x.GhiChu) && x.GhiChu.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)));
        }

        List<VietQrRowVM> list = query.Select(x => new VietQrRowVM(x)).ToList();
        dg_VietQR.ItemsSource = list;
        bd_TrongVietQR.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        btn_XacNhanSaoKeChon.IsEnabled = list.Count > 0;
        if (list.Count > 0) dg_VietQR.SelectedIndex = 0;
    }

    private void NapDanhSachChonDoiTuongSoNo()
    {
        _dangNapBoLocSoNo = true;
        try
        {
            string loai = (cbo_LocLoaiSoNo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ALL";
            DoiTuongLocItem? cu = cbo_ChonDoiTuongSoNo.SelectedItem as DoiTuongLocItem;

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
            DoiTuongLocItem? khop = cu is not null
                ? items.FirstOrDefault(x => x.MaKH == cu.MaKH && x.MaNCC == cu.MaNCC)
                : null;
            cbo_ChonDoiTuongSoNo.SelectedItem = khop ?? items[0];
        }
        finally
        {
            _dangNapBoLocSoNo = false;
        }
    }

    private void ChonDoiTuongTrongCombo(int? maKH, int? maNCC)
    {
        if (cbo_ChonDoiTuongSoNo.ItemsSource is not List<DoiTuongLocItem> items) return;
        DoiTuongLocItem? found = items.FirstOrDefault(x => x.MaKH == maKH && x.MaNCC == maNCC);
        if (found is not null)
            cbo_ChonDoiTuongSoNo.SelectedItem = found;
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
        ApDungLocSoCongNo();
    }

    private void ApDungLocSoCongNo()
    {
        string tuKhoa = txt_TimSoCongNo.Text.Trim();
        IEnumerable<SoCongNoDto> query = _dsSoCongNo;
        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            query = query.Where(x =>
                x.SoChungTu.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                (!string.IsNullOrWhiteSpace(x.TenDoiTuong) && x.TenDoiTuong.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(x.GhiChu) && x.GhiChu.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(x.TenNguoiThucHien) && x.TenNguoiThucHien.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)));
        }

        _dsSoCongNoHienThi = query.ToList();
        List<SoCongNoRowVM> rows = _dsSoCongNoHienThi.Select(x => new SoCongNoRowVM(x)).ToList();
        dg_SoCongNo.ItemsSource = rows;
        bd_TrongSoCongNo.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        btn_XuatCsvSoCongNo.IsEnabled = rows.Count > 0;
        if (rows.Count > 0) dg_SoCongNo.SelectedIndex = 0;
    }

    // ==================== EVENT HANDLERS ====================

    private void SoTien_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!e.Text.All(ch => char.IsDigit(ch) || ch == ',' || ch == '.'))
            e.Handled = true;
    }

    private void txt_TimKhachNo_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimKhachNo.Visibility = string.IsNullOrEmpty(txt_TimKhachNo.Text) ? Visibility.Visible : Visibility.Collapsed;
        CapNhatDanhSachKhachNo();
    }

    private void txt_TimNccNo_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimNccNo.Visibility = string.IsNullOrEmpty(txt_TimNccNo.Text) ? Visibility.Visible : Visibility.Collapsed;
        CapNhatDanhSachNccNo();
    }

    private void txt_TimChungTuQuy_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimChungTu.Visibility = string.IsNullOrEmpty(txt_TimChungTuQuy.Text) ? Visibility.Visible : Visibility.Collapsed;
        HienThiDanhSachChungTuQuy();
    }

    private void txt_TimVietQR_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimVietQR.Visibility = string.IsNullOrEmpty(txt_TimVietQR.Text) ? Visibility.Visible : Visibility.Collapsed;
        HienThiDanhSachVietQr();
    }

    private void txt_TimSoCongNo_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimSoCongNo.Visibility = string.IsNullOrEmpty(txt_TimSoCongNo.Text) ? Visibility.Visible : Visibility.Collapsed;
        ApDungLocSoCongNo();
    }

    private void dg_KhachNo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_KhachNo.SelectedItem is not KhachNoRowVM row) return;
        _khDangChon = row.Goc;
        lbl_TenKHChon.Text = _khDangChon.TenKH;
        lbl_DuNoKHChon.Text = $"Dư nợ: {_khDangChon.DuNoPhaiThu:N0} VNĐ";
        txt_SoTienThuNo.Text = _khDangChon.DuNoPhaiThu.ToString("N0", CultureInfo.InvariantCulture);
        txt_GhiChuThuNo.Text = $"Thu nợ khách hàng {_khDangChon.TenKH}";
        CapNhatTrangThaiFormThuNo();
    }

    private void dg_NccNo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_NccNo.SelectedItem is not NccNoRowVM row) return;
        _nccDangChon = row.Goc;
        lbl_TenNCCChon.Text = _nccDangChon.TenNCC;
        lbl_DuNoNCCChon.Text = $"Dư nợ: {_nccDangChon.DuNoPhaiTra:N0} VNĐ";
        lbl_TkNganHangNCC.Text = string.IsNullOrWhiteSpace(_nccDangChon.NganHang) && string.IsNullOrWhiteSpace(_nccDangChon.SoTaiKhoan)
            ? "Ngân hàng: Chưa cập nhật STK"
            : $"Ngân hàng: {_nccDangChon.NganHang} • STK: {_nccDangChon.SoTaiKhoan}";
        txt_SoTienChiNo.Text = _nccDangChon.DuNoPhaiTra.ToString("N0", CultureInfo.InvariantCulture);
        txt_GhiChuChiNo.Text = $"Trả nợ nhà cung cấp {_nccDangChon.TenNCC}";
        CapNhatTrangThaiFormChiNo();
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

        Button btnDongQr = new()
        {
            Content = "Đóng (Esc)",
            Width = 104,
            Height = 32,
            Margin = new Thickness(0, 14, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            Style = (Style)FindResource("SecondaryButtonStyle"),
            IsCancel = true
        };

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
                    new TextBlock { Text = "MÃ VIETQR THU NỢ KHÁCH HÀNG", FontWeight = FontWeights.Bold, FontSize = 15, Foreground = DialogAccentBrush, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = $"{_khDangChon.TenKH} • {soTien:N0} VNĐ", FontWeight = FontWeights.SemiBold, FontSize = 13.5, Margin = new Thickness(0, 4, 0, 12), HorizontalAlignment = HorizontalAlignment.Center },
                    new Image { Source = bmp, Width = 240, Height = 240, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = $"{VietQRBLL.TenNganHangMacDinh}\nSTK: {VietQRBLL.SoTaiKhoanMacDinh}\nChủ TK: {VietQRBLL.ChuTaiKhoanMacDinh}", TextAlignment = TextAlignment.Center, FontSize = 12, Foreground = DialogMutedBrush, Margin = new Thickness(0, 10, 0, 0) },
                    btnDongQr
                }
            }
        };
        winQr.ShowDialog();
    }

    private async void btn_LapPhieuThuNo_Click(object sender, RoutedEventArgs e)
    {
        if (_dangLapPhieuThu) return;
        if (_khDangChon is null)
        {
            MessageBox.Show("Vui lòng chọn khách hàng cần thu nợ.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryParseSoTien(txt_SoTienThuNo.Text, out decimal soTien) || soTien <= 0m)
        {
            MessageBox.Show("Số tiền thu nợ phải lớn hơn 0.", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_SoTienThuNo);
            return;
        }

        if (soTien > _khDangChon.DuNoPhaiThu)
        {
            MessageBox.Show($"Số tiền thu ({soTien:N0} VNĐ) không được vượt quá dư nợ hiện tại ({_khDangChon.DuNoPhaiThu:N0} VNĐ).", "Vượt quá dư nợ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_SoTienThuNo);
            return;
        }

        KhachHangDto khChot = _khDangChon;
        string httt = (cbo_HinhThucThuNo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? PaymentMethods.TienMat;
        string tenHttt = httt == PaymentMethods.VietQR ? "VietQR (Chuyển khoản)" : "Tiền mặt";
        string? ghiChu = string.IsNullOrWhiteSpace(txt_GhiChuThuNo.Text) ? null : txt_GhiChuThuNo.Text.Trim();
        decimal duNoSau = khChot.DuNoPhaiThu - soTien;

        if (MessageBox.Show(
                $"Xác nhận lập Phiếu thu nợ cho [{khChot.TenKH}]?\n• Số tiền thu: {soTien:N0} VNĐ ({tenHttt})\n• Dư nợ trước thu: {khChot.DuNoPhaiThu:N0} VNĐ\n• Dư nợ còn lại: {duNoSau:N0} VNĐ",
                "Xác nhận lập phiếu thu",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        _dangLapPhieuThu = true;
        btn_LapPhieuThuNo.IsEnabled = false;
        try
        {
            CreatedVoucherResponse res = await ApiClient.Instance.CollectDebtAsync(
                new LapPhieuThuNoRequest(khChot.MaKH, soTien, httt, ghiChu));

            _dangTuCapNhat = true;
            try
            {
                await KhoDuLieuChung.NapTuApiAsync();
                _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
            }
            finally
            {
                _dangTuCapNhat = false;
            }
            await TaiToanBoDuLieuAsync();

            MessageBoxResult inNgay = MessageBox.Show(
                $"Lập Phiếu thu nợ thành công!\n• Số phiếu thu: {res.SoChungTu}\n• Khách hàng: {khChot.TenKH}\n• Số tiền: {soTien:N0} VNĐ ({tenHttt})\n• Dư nợ còn lại: {duNoSau:N0} VNĐ\n\nBạn có muốn IN Phiếu thu này ngay không?",
                "Đã ghi nhận thu nợ",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);

            if (inNgay == MessageBoxResult.Yes)
            {
                ChungTuQuyRowVM phieuVuaLap = new(new PhieuThuDto
                {
                    MaPT = res.Id,
                    SoPhieuThu = res.SoChungTu,
                    MaKH = khChot.MaKH,
                    TenKH = khChot.TenKH,
                    NguoiLap = SessionContext.HoTen,
                    NgayThu = DateTime.Now,
                    SoTien = soTien,
                    HinhThucTT = httt,
                    DaXacNhanSaoKe = httt != PaymentMethods.VietQR,
                    GhiChu = ghiChu,
                    TrangThai = 1
                });
                InChungTuQuy(phieuVuaLap);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lập phiếu thu nợ", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangLapPhieuThu = false;
            CapNhatTrangThaiFormThuNo();
        }
    }

    private async void btn_LapPhieuChiNo_Click(object sender, RoutedEventArgs e)
    {
        if (_dangLapPhieuChi) return;
        if (_nccDangChon is null)
        {
            MessageBox.Show("Vui lòng chọn nhà cung cấp cần chi trả nợ.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryParseSoTien(txt_SoTienChiNo.Text, out decimal soTien) || soTien <= 0m)
        {
            MessageBox.Show("Số tiền chi trả nợ phải lớn hơn 0.", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_SoTienChiNo);
            return;
        }

        if (soTien > _nccDangChon.DuNoPhaiTra)
        {
            MessageBox.Show($"Số tiền chi ({soTien:N0} VNĐ) không được vượt quá dư nợ phải trả ({_nccDangChon.DuNoPhaiTra:N0} VNĐ).", "Vượt quá dư nợ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_SoTienChiNo);
            return;
        }

        NhaCungCapDto nccChot = _nccDangChon;
        string httt = (cbo_HinhThucChiNo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? PaymentMethods.TienMat;
        string tenHttt = httt == PaymentMethods.ChuyenKhoan ? "Chuyển khoản" : "Tiền mặt";
        string? ghiChu = string.IsNullOrWhiteSpace(txt_GhiChuChiNo.Text) ? null : txt_GhiChuChiNo.Text.Trim();
        decimal duNoSau = nccChot.DuNoPhaiTra - soTien;

        if (MessageBox.Show(
                $"Xác nhận lập Phiếu chi trả nợ cho [{nccChot.TenNCC}]?\n• Số tiền chi: {soTien:N0} VNĐ ({tenHttt})\n• Dư nợ trước chi: {nccChot.DuNoPhaiTra:N0} VNĐ\n• Dư nợ còn lại: {duNoSau:N0} VNĐ",
                "Xác nhận lập phiếu chi",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        _dangLapPhieuChi = true;
        btn_LapPhieuChiNo.IsEnabled = false;
        try
        {
            CreatedVoucherResponse res = await ApiClient.Instance.PayDebtAsync(
                new LapPhieuChiTraNoRequest(nccChot.MaNCC, soTien, httt, ghiChu));

            _dangTuCapNhat = true;
            try
            {
                await KhoDuLieuChung.NapTuApiAsync();
                _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
            }
            finally
            {
                _dangTuCapNhat = false;
            }
            await TaiToanBoDuLieuAsync();

            MessageBoxResult inNgay = MessageBox.Show(
                $"Lập Phiếu chi trả nợ thành công!\n• Số phiếu chi: {res.SoChungTu}\n• Nhà cung cấp: {nccChot.TenNCC}\n• Số tiền: {soTien:N0} VNĐ ({tenHttt})\n• Dư nợ còn lại: {duNoSau:N0} VNĐ\n\nBạn có muốn IN Phiếu chi này ngay không?",
                "Đã ghi nhận chi trả nợ",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);

            if (inNgay == MessageBoxResult.Yes)
            {
                ChungTuQuyRowVM phieuVuaLap = new(new PhieuChiDto
                {
                    MaPC = res.Id,
                    SoPhieuChi = res.SoChungTu,
                    MaNCC = nccChot.MaNCC,
                    TenNCC = nccChot.TenNCC,
                    NguoiLap = SessionContext.HoTen,
                    NgayChi = DateTime.Now,
                    SoTien = soTien,
                    HinhThucTT = httt,
                    GhiChu = ghiChu,
                    TrangThai = 1
                });
                InChungTuQuy(phieuVuaLap);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lập phiếu chi trả nợ", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangLapPhieuChi = false;
            CapNhatTrangThaiFormChiNo();
        }
    }

    private void btn_InChungTuQuy_Click(object sender, RoutedEventArgs e) => InChungTuDangChon();
    private void dg_ChungTuQuy_MouseDoubleClick(object sender, MouseButtonEventArgs e) => InChungTuDangChon();

    private void InChungTuDangChon()
    {
        if (dg_ChungTuQuy.SelectedItem is not ChungTuQuyRowVM row)
        {
            MessageBox.Show("Vui lòng chọn một phiếu thu hoặc phiếu chi để in.", "Chưa chọn phiếu", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        InChungTuQuy(row);
    }

    private static void InChungTuQuy(ChungTuQuyRowVM row)
    {
        CauHinhHeThongDTO cfg = CauHinhHeThongBLL.HienTai;
        bool laPhieuThu = string.Equals(row.LoaiPhieuApi, "PhieuThu", StringComparison.Ordinal);

        FlowDocument doc = new()
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
            PagePadding = new Thickness(40),
            ColumnWidth = double.PositiveInfinity
        };

        doc.Blocks.Add(new Paragraph(new Run(cfg.TenCuaHang.ToUpperInvariant()))
        {
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = DialogAccentBrush,
            Margin = new Thickness(0, 0, 0, 2)
        });
        doc.Blocks.Add(new Paragraph(new Run($"Địa chỉ: {cfg.DiaChi}  •  SĐT: {cfg.SoDienThoai}  •  MST: {cfg.MaSoThue}"))
        {
            FontSize = 11.5,
            Foreground = DialogMutedBrush,
            Margin = new Thickness(0, 0, 0, 14)
        });

        doc.Blocks.Add(new Paragraph(new Run(laPhieuThu ? "PHIẾU THU TIỀN" : "PHIẾU CHI TIỀN"))
        {
            FontSize = 20,
            FontWeight = FontWeights.Bold,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 4, 0, 2)
        });
        doc.Blocks.Add(new Paragraph(new Run($"Số chứng từ: {row.SoChungTu}  •  Ngày lập: {row.NgayLap:dd/MM/yyyy HH:mm}"))
        {
            FontSize = 12,
            Foreground = DialogMutedBrush,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 0, 0, 16)
        });

        Table tbl = new() { CellSpacing = 0, Margin = new Thickness(0, 0, 0, 18) };
        tbl.Columns.Add(new TableColumn { Width = new GridLength(160) });
        tbl.Columns.Add(new TableColumn { Width = GridLength.Auto });
        TableRowGroup rg = new();
        tbl.RowGroups.Add(rg);

        ThemDongIn(rg, laPhieuThu ? "Người nộp / Khách hàng:" : "Đơn vị nhận / NCC:", row.TenDoiTac, dam: true);
        ThemDongIn(rg, "Chứng từ gốc:", row.ChungTuGoc);
        ThemDongIn(rg, "Hình thức thanh toán:", row.HinhThucHienThi);
        ThemDongIn(rg, "Số tiền:", $"{row.SoTien:N0} VNĐ", dam: true);
        ThemDongIn(rg, "Trạng thái:", row.TenTrangThai);
        ThemDongIn(rg, "Người lập phiếu:", row.NguoiLap);
        ThemDongIn(rg, "Nội dung / Ghi chú:", row.GhiChuHienThi);
        doc.Blocks.Add(tbl);

        Table signTbl = new() { CellSpacing = 0, Margin = new Thickness(0, 20, 0, 0) };
        signTbl.Columns.Add(new TableColumn());
        signTbl.Columns.Add(new TableColumn());
        TableRowGroup signRg = new();
        TableRow signRow = new();
        signRow.Cells.Add(new TableCell(new Paragraph(new Run(laPhieuThu ? "Người nộp tiền\n\n\n\n(Ký, ghi rõ họ tên)" : "Người nhận tiền\n\n\n\n(Ký, ghi rõ họ tên)"))
        {
            TextAlignment = TextAlignment.Center
        }));
        signRow.Cells.Add(new TableCell(new Paragraph(new Run("Người lập / Thủ quỹ\n\n\n\n(Ký, ghi rõ họ tên)"))
        {
            TextAlignment = TextAlignment.Center
        }));
        signRg.Rows.Add(signRow);
        signTbl.RowGroups.Add(signRg);
        doc.Blocks.Add(signTbl);

        PrintDialog dlg = new();
        if (dlg.ShowDialog() == true)
        {
            doc.PageWidth = dlg.PrintableAreaWidth;
            dlg.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, $"{row.LoaiPhieuApi}_{row.SoChungTu}");
        }
    }

    private static void ThemDongIn(TableRowGroup rg, string nhan, string giaTri, bool dam = false)
    {
        TableRow tr = new();
        tr.Cells.Add(new TableCell(new Paragraph(new Run(nhan)) { Margin = new Thickness(0, 4, 8, 4), Foreground = DialogMutedBrush }));
        tr.Cells.Add(new TableCell(new Paragraph(new Run(giaTri))
        {
            Margin = new Thickness(0, 4, 0, 4),
            FontWeight = dam ? FontWeights.Bold : FontWeights.Normal
        }));
        rg.Rows.Add(tr);
    }

    private async void btn_HuyChungTuQuy_Click(object sender, RoutedEventArgs e)
    {
        if (_dangHuyChungTu) return;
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

        string? lyDo = HoiLyDoHuy($"Hủy phiếu {row.SoChungTu} ({row.SoTien:N0} VNĐ)");
        if (string.IsNullOrWhiteSpace(lyDo)) return;

        _dangHuyChungTu = true;
        btn_HuyChungTuQuy.IsEnabled = false;
        try
        {
            await ApiClient.Instance.CancelCashVoucherAsync(new HuyPhieuThuChiRequest(row.LoaiPhieuApi, row.MaPhieu, lyDo));

            _dangTuCapNhat = true;
            try
            {
                await KhoDuLieuChung.NapTuApiAsync();
                _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
            }
            finally
            {
                _dangTuCapNhat = false;
            }
            await TaiToanBoDuLieuAsync();
            MessageBox.Show($"Đã hủy phiếu {row.SoChungTu} và hoàn hồi công nợ tự động.", "Đã hủy phiếu", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể hủy phiếu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangHuyChungTu = false;
            btn_HuyChungTuQuy.IsEnabled = dg_ChungTuQuy.Items.Count > 0;
        }
    }

    private async void btn_XacNhanSaoKeDong_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: long maPT })
            await XacNhanSaoKeAsync(maPT);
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
        if (_dangXacNhanQr) return;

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

        _dangXacNhanQr = true;
        btn_XacNhanSaoKeChon.IsEnabled = false;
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
        finally
        {
            _dangXacNhanQr = false;
            btn_XacNhanSaoKeChon.IsEnabled = dg_VietQR.Items.Count > 0;
        }
    }

    private void btn_XuatCsvSoCongNo_Click(object sender, RoutedEventArgs e)
    {
        List<SoCongNoDto> dsXuat = _dsSoCongNoHienThi;
        if (dsXuat.Count == 0)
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
            foreach (SoCongNoDto r in dsXuat)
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
            MessageBox.Show($"Đã xuất {dsXuat.Count} dòng đối soát công nợ tới:\n{sfd.FileName}", "Xuất tệp thành công", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Lỗi xuất tệp CSV", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private string? HoiLyDoHuy(string tieuDe)
    {
        TextBox txt = new() { Height = 34, Padding = new Thickness(8, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center, MaxLength = 250 };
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

        Button btnOk = new() { Content = "Xác nhận hủy", Style = (Style)FindResource("PrimaryButtonStyle"), Background = QrRedFgBrush, IsDefault = true };
        Button btnCancel = new() { Content = "Đóng", Style = (Style)FindResource("SecondaryButtonStyle"), Margin = new Thickness(0, 0, 8, 0), IsCancel = true };

        btnOk.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txt.Text))
            {
                MessageBox.Show("Vui lòng nhập lý do hủy phiếu.", "Thiếu lý do", MessageBoxButton.OK, MessageBoxImage.Warning);
                txt.Focus();
                return;
            }
            ketQua = txt.Text.Trim();
            dlg.DialogResult = true;
        };

        StackPanel btnPanel = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        btnPanel.Children.Add(btnCancel);
        btnPanel.Children.Add(btnOk);

        dlg.Content = new StackPanel
        {
            Margin = new Thickness(20),
            Children =
            {
                new TextBlock { Text = tieuDe, FontWeight = FontWeights.Bold, FontSize = 15, Margin = new Thickness(0, 0, 0, 6) },
                new TextBlock { Text = "Nhập lý do hủy chứng từ (bắt buộc lưu vết kiểm toán):", FontSize = 12.5, Foreground = DialogGrayBrush, Margin = new Thickness(0, 0, 0, 8) },
                txt,
                btnPanel
            }
        };
        dlg.Loaded += (_, _) => txt.Focus();

        return dlg.ShowDialog() == true ? ketQua : null;
    }

    private async void tab_CongNo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _dangChuyenTabTuCode || _dangTaiDuLieu || !ReferenceEquals(e.Source, tab_CongNo)) return;
        if (ovl_ChiTietChungTuQuy.Visibility == Visibility.Visible)
            DongPopupChungTuQuy();
        try
        {
            if (tab_CongNo.SelectedIndex == 1) await TaiSoQuyAsync();
            else if (tab_CongNo.SelectedIndex == 2 && SessionContext.IsOwner) await TaiVietQRAsync();
            else if (tab_CongNo.SelectedIndex == 3 && SessionContext.IsOwner) await TaiSoCongNoAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Lỗi tải dữ liệu tab", MessageBoxButton.OK, MessageBoxImage.Error);
        }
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
        if (!IsLoaded || _dangNapBoLocSoNo) return;
        NapDanhSachChonDoiTuongSoNo();
        await TaiSoCongNoAsync();
    }

    private async void cbo_ChonDoiTuongSoNo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _dangNapBoLocSoNo) return;
        await TaiSoCongNoAsync();
    }

    private async void cbo_TopSoNo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _dangNapBoLocSoNo) return;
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

    private static bool TryParseSoTien(string? text, out decimal value)
    {
        string clean = (text ?? string.Empty).Replace(",", "").Replace(".", "").Replace(" ", "").Replace("đ", "").Replace("VNĐ", "", StringComparison.OrdinalIgnoreCase).Replace("VND", "", StringComparison.OrdinalIgnoreCase);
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

    private void DatePicker_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is DatePicker dp && dp.IsKeyboardFocusWithin)
            DatConTroCuoiDatePicker(dp);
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

    private bool FocusControlNgang(Control[] row, int curIdx, Key key)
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

        // 0. Pop-up Chi tiết chứng từ đang mở: Esc để đóng, phím điều hướng giữ trong Pop-up
        if (ovl_ChiTietChungTuQuy.Visibility == Visibility.Visible)
        {
            if (phim == Key.Escape)
            {
                DongPopupChungTuQuy();
                e.Handled = true;
                return;
            }
            if (phim is Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter or Key.Delete)
                XuLyPhimPopupChungTuQuy(e, phim);
            return;
        }

        // 1. ComboBox đang mở dropdown: xoay vòng Lên/Xuống, Enter chọn, Trái/Phải nhảy sang ô kế
        ComboBox? openCombo = cbo_HinhThucThuNo.IsDropDownOpen ? cbo_HinhThucThuNo
                            : cbo_HinhThucChiNo.IsDropDownOpen ? cbo_HinhThucChiNo
                            : cbo_LocLoaiSoNo.IsDropDownOpen ? cbo_LocLoaiSoNo
                            : cbo_ChonDoiTuongSoNo.IsDropDownOpen ? cbo_ChonDoiTuongSoNo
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
            else if (phim is Key.Left or Key.Right)
            {
                Control[] row = openCombo == cbo_HinhThucThuNo
                    ? [txt_SoTienThuNo, cbo_HinhThucThuNo]
                    : openCombo == cbo_HinhThucChiNo
                        ? [txt_SoTienChiNo, cbo_HinhThucChiNo]
                        : [cbo_LocLoaiSoNo, cbo_ChonDoiTuongSoNo, cbo_TopSoNo, txt_TimSoCongNo, btn_XuatCsvSoCongNo, btn_TaiSoCongNo];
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

        if (dp_SoQuyTu.IsDropDownOpen || dp_SoQuyDen.IsDropDownOpen) return;

        if (phim is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter or Key.Delete))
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
                if (tab_CongNo.SelectedItem == tab_GachNo) FocusControl(txt_TimKhachNo);
                else if (tab_CongNo.SelectedItem == tab_SoQuy) FocusControl(dp_SoQuyTu);
                else if (tab_CongNo.SelectedItem == tab_VietQR) FocusControl(txt_TimVietQR);
                else if (tab_CongNo.SelectedItem == tab_SoCaiCongNo) FocusControl(cbo_LocLoaiSoNo);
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
        if (phim is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            bool dangTrongTextBox = Keyboard.FocusedElement is TextBox;
            if (!dangTrongTextBox)
            {
                if (tab_CongNo.SelectedItem == tab_GachNo) FocusControl(txt_TimKhachNo);
                else if (tab_CongNo.SelectedItem == tab_SoQuy) FocusControl(dp_SoQuyTu);
                else if (tab_CongNo.SelectedItem == tab_VietQR) FocusControl(txt_TimVietQR);
                else if (tab_CongNo.SelectedItem == tab_SoCaiCongNo) FocusControl(cbo_LocLoaiSoNo);
                e.Handled = true;
            }
        }
    }

    private void XuLyPhimTabGachNo(KeyEventArgs e, Key phim)
    {
        // --- CỘT TRÁI: THU NỢ KHÁCH HÀNG ---
        Control[] leftTop = [txt_TimKhachNo, btn_LamMoiGachNo];
        int ltIdx = Array.FindIndex(leftTop, c => c.IsKeyboardFocusWithin);
        if (ltIdx >= 0)
        {
            if (phim == Key.Up) { tab_GachNo.Focus(); e.Handled = true; }
            else if (phim == Key.Down)
            {
                if (dg_KhachNo.Items.Count > 0) FocusDataGridRow(dg_KhachNo, Math.Max(0, dg_KhachNo.SelectedIndex));
                else if (pnl_FormThuNo.IsEnabled) FocusControl(txt_SoTienThuNo);
                else FocusControl(txt_TimNccNo);
                e.Handled = true;
            }
            else if (phim is Key.Left or Key.Right)
            {
                if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                {
                    if (phim == Key.Left && tb.CaretIndex > 0) return;
                    if (phim == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                }
                Control? ke = TimControlHopLe(leftTop, ltIdx, phim == Key.Left ? -1 : 1);
                if (ke is not null) { FocusControl(ke); e.Handled = true; }
                else if (phim == Key.Right) { FocusControl(txt_TimNccNo); e.Handled = true; }
            }
            return;
        }

        if (dg_KhachNo.IsKeyboardFocusWithin)
        {
            int cur = dg_KhachNo.SelectedIndex;
            if (phim == Key.Up)
            {
                if (cur > 0) FocusDataGridRow(dg_KhachNo, cur - 1);
                else FocusControl(txt_TimKhachNo);
                e.Handled = true;
            }
            else if (phim == Key.Down)
            {
                if (cur < dg_KhachNo.Items.Count - 1) FocusDataGridRow(dg_KhachNo, cur + 1);
                else if (pnl_FormThuNo.IsEnabled) FocusControl(btn_Thu50);
                e.Handled = true;
            }
            else if (phim == Key.Right)
            {
                if (dg_NccNo.Items.Count > 0) FocusDataGridRow(dg_NccNo, Math.Max(0, dg_NccNo.SelectedIndex));
                else FocusControl(txt_TimNccNo);
                e.Handled = true;
            }
            else if (phim == Key.Enter && pnl_FormThuNo.IsEnabled)
            {
                FocusControl(txt_SoTienThuNo);
                e.Handled = true;
            }
            return;
        }

        if (pnl_FormThuNo.IsKeyboardFocusWithin)
        {
            Control[] pctRow = [btn_Thu50, btn_ThuHet];
            int pIdx = Array.FindIndex(pctRow, c => c.IsKeyboardFocusWithin);
            if (pIdx >= 0)
            {
                if (phim == Key.Up)
                {
                    if (dg_KhachNo.Items.Count > 0) FocusDataGridRow(dg_KhachNo, dg_KhachNo.Items.Count - 1);
                    else FocusControl(txt_TimKhachNo);
                    e.Handled = true;
                }
                else if (phim == Key.Down) { FocusControl(pIdx == 1 ? (Control)cbo_HinhThucThuNo : txt_SoTienThuNo); e.Handled = true; }
                else if (phim is Key.Left or Key.Right)
                {
                    Control? ke = TimControlHopLe(pctRow, pIdx, phim == Key.Left ? -1 : 1);
                    if (ke is not null) { FocusControl(ke); e.Handled = true; }
                    else if (phim == Key.Right)
                    {
                        FocusControl(pnl_FormChiNo.IsEnabled ? btn_Chi50 : txt_TimNccNo);
                        e.Handled = true;
                    }
                }
                return;
            }

            Control[] amtRow = [txt_SoTienThuNo, cbo_HinhThucThuNo];
            int aIdx = Array.FindIndex(amtRow, c => c.IsKeyboardFocusWithin);
            if (aIdx >= 0)
            {
                if (phim == Key.Up) { FocusControl(aIdx == 1 ? btn_ThuHet : btn_Thu50); e.Handled = true; }
                else if (phim == Key.Down) { FocusControl(txt_GhiChuThuNo); e.Handled = true; }
                else if (phim is Key.Left or Key.Right)
                {
                    if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                    {
                        if (phim == Key.Left && tb.CaretIndex > 0) return;
                        if (phim == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                    }
                    Control? ke = TimControlHopLe(amtRow, aIdx, phim == Key.Left ? -1 : 1);
                    if (ke is not null) { FocusControl(ke); e.Handled = true; }
                    else if (phim == Key.Right)
                    {
                        FocusControl(pnl_FormChiNo.IsEnabled ? txt_SoTienChiNo : txt_TimNccNo);
                        e.Handled = true;
                    }
                }
                else if (phim == Key.Enter)
                {
                    if (amtRow[aIdx] is ComboBox combo)
                        combo.IsDropDownOpen = true;
                    else
                        FocusControl(txt_GhiChuThuNo);
                    e.Handled = true;
                }
                return;
            }

            if (txt_GhiChuThuNo.IsKeyboardFocusWithin)
            {
                if (phim == Key.Up) { FocusControl(txt_SoTienThuNo); e.Handled = true; }
                else if (phim is Key.Down or Key.Enter) { FocusControl(btn_LapPhieuThuNo); e.Handled = true; }
                else if (phim == Key.Right && txt_GhiChuThuNo.CaretIndex >= txt_GhiChuThuNo.Text.Length)
                {
                    FocusControl(pnl_FormChiNo.IsEnabled ? txt_GhiChuChiNo : txt_TimNccNo);
                    e.Handled = true;
                }
                return;
            }

            Control[] actRow = [btn_XemQrThuNo, btn_LapPhieuThuNo];
            int actIdx = Array.FindIndex(actRow, c => c.IsKeyboardFocusWithin);
            if (actIdx >= 0)
            {
                if (phim == Key.Up) { FocusControl(txt_GhiChuThuNo); e.Handled = true; }
                else if (phim is Key.Left or Key.Right)
                {
                    Control? ke = TimControlHopLe(actRow, actIdx, phim == Key.Left ? -1 : 1);
                    if (ke is not null) { FocusControl(ke); e.Handled = true; }
                    else if (phim == Key.Right)
                    {
                        FocusControl(pnl_FormChiNo.IsEnabled ? btn_LapPhieuChiNo : txt_TimNccNo);
                        e.Handled = true;
                    }
                }
                return;
            }
        }

        // --- CỘT PHẢI: CHI TRẢ NỢ NHÀ CUNG CẤP ---
        if (txt_TimNccNo.IsKeyboardFocusWithin)
        {
            if (phim == Key.Up) { tab_GachNo.Focus(); e.Handled = true; }
            else if (phim == Key.Down)
            {
                if (dg_NccNo.Items.Count > 0) FocusDataGridRow(dg_NccNo, Math.Max(0, dg_NccNo.SelectedIndex));
                else if (pnl_FormChiNo.IsEnabled) FocusControl(txt_SoTienChiNo);
                e.Handled = true;
            }
            else if (phim == Key.Left && txt_TimNccNo.CaretIndex == 0)
            {
                FocusControl(btn_LamMoiGachNo);
                e.Handled = true;
            }
            return;
        }

        if (dg_NccNo.IsKeyboardFocusWithin)
        {
            int cur = dg_NccNo.SelectedIndex;
            if (phim == Key.Up)
            {
                if (cur > 0) FocusDataGridRow(dg_NccNo, cur - 1);
                else FocusControl(txt_TimNccNo);
                e.Handled = true;
            }
            else if (phim == Key.Down)
            {
                if (cur < dg_NccNo.Items.Count - 1) FocusDataGridRow(dg_NccNo, cur + 1);
                else if (pnl_FormChiNo.IsEnabled) FocusControl(btn_Chi50);
                e.Handled = true;
            }
            else if (phim == Key.Left)
            {
                if (dg_KhachNo.Items.Count > 0) FocusDataGridRow(dg_KhachNo, Math.Max(0, dg_KhachNo.SelectedIndex));
                else FocusControl(txt_TimKhachNo);
                e.Handled = true;
            }
            else if (phim == Key.Enter && pnl_FormChiNo.IsEnabled)
            {
                FocusControl(txt_SoTienChiNo);
                e.Handled = true;
            }
            return;
        }

        if (pnl_FormChiNo.IsKeyboardFocusWithin)
        {
            Control[] pctRow = [btn_Chi50, btn_ChiHet];
            int pIdx = Array.FindIndex(pctRow, c => c.IsKeyboardFocusWithin);
            if (pIdx >= 0)
            {
                if (phim == Key.Up)
                {
                    if (dg_NccNo.Items.Count > 0) FocusDataGridRow(dg_NccNo, dg_NccNo.Items.Count - 1);
                    else FocusControl(txt_TimNccNo);
                    e.Handled = true;
                }
                else if (phim == Key.Down) { FocusControl(pIdx == 1 ? (Control)cbo_HinhThucChiNo : txt_SoTienChiNo); e.Handled = true; }
                else if (phim is Key.Left or Key.Right)
                {
                    Control? ke = TimControlHopLe(pctRow, pIdx, phim == Key.Left ? -1 : 1);
                    if (ke is not null) { FocusControl(ke); e.Handled = true; }
                    else if (phim == Key.Left)
                    {
                        FocusControl(pnl_FormThuNo.IsEnabled ? btn_ThuHet : txt_TimKhachNo);
                        e.Handled = true;
                    }
                }
                return;
            }

            Control[] amtRow = [txt_SoTienChiNo, cbo_HinhThucChiNo];
            int aIdx = Array.FindIndex(amtRow, c => c.IsKeyboardFocusWithin);
            if (aIdx >= 0)
            {
                if (phim == Key.Up) { FocusControl(aIdx == 1 ? btn_ChiHet : btn_Chi50); e.Handled = true; }
                else if (phim == Key.Down) { FocusControl(txt_GhiChuChiNo); e.Handled = true; }
                else if (phim is Key.Left or Key.Right)
                {
                    if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                    {
                        if (phim == Key.Left && tb.CaretIndex > 0) return;
                        if (phim == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                    }
                    Control? ke = TimControlHopLe(amtRow, aIdx, phim == Key.Left ? -1 : 1);
                    if (ke is not null) { FocusControl(ke); e.Handled = true; }
                    else if (phim == Key.Left)
                    {
                        FocusControl(pnl_FormThuNo.IsEnabled ? cbo_HinhThucThuNo : txt_TimKhachNo);
                        e.Handled = true;
                    }
                }
                else if (phim == Key.Enter)
                {
                    if (amtRow[aIdx] is ComboBox combo)
                        combo.IsDropDownOpen = true;
                    else
                        FocusControl(txt_GhiChuChiNo);
                    e.Handled = true;
                }
                return;
            }

            if (txt_GhiChuChiNo.IsKeyboardFocusWithin)
            {
                if (phim == Key.Up) { FocusControl(txt_SoTienChiNo); e.Handled = true; }
                else if (phim is Key.Down or Key.Enter) { FocusControl(btn_LapPhieuChiNo); e.Handled = true; }
                else if (phim == Key.Left && txt_GhiChuChiNo.CaretIndex == 0)
                {
                    FocusControl(pnl_FormThuNo.IsEnabled ? txt_GhiChuThuNo : txt_TimKhachNo);
                    e.Handled = true;
                }
                return;
            }

            if (btn_LapPhieuChiNo.IsKeyboardFocusWithin)
            {
                if (phim == Key.Up) { FocusControl(txt_GhiChuChiNo); e.Handled = true; }
                else if (phim == Key.Left)
                {
                    FocusControl(pnl_FormThuNo.IsEnabled ? btn_LapPhieuThuNo : txt_TimKhachNo);
                    e.Handled = true;
                }
            }
        }
    }

    private void XuLyPhimTabSoQuy(KeyEventArgs e, Key phim)
    {
        Control[] filterRow = [dp_SoQuyTu, dp_SoQuyDen, btn_KyHomNay, btn_Ky7Ngay, btn_KyThangNay, btn_TaiSoQuy];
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
                if (dg_SoQuyNgay.Items.Count > 0) FocusDataGridRow(dg_SoQuyNgay, Math.Max(0, dg_SoQuyNgay.SelectedIndex));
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

        if (dg_SoQuyNgay.IsKeyboardFocusWithin)
        {
            int cur = dg_SoQuyNgay.SelectedIndex;
            if (phim == Key.Up)
            {
                if (cur > 0) FocusDataGridRow(dg_SoQuyNgay, cur - 1);
                else FocusControl(dp_SoQuyTu);
                e.Handled = true;
            }
            else if (phim == Key.Down && cur < dg_SoQuyNgay.Items.Count - 1)
            {
                FocusDataGridRow(dg_SoQuyNgay, cur + 1);
                e.Handled = true;
            }
            else if (phim == Key.Enter && dg_SoQuyNgay.SelectedItem is SoQuyNgayDto ngayRow)
            {
                MoPopupChungTuTheoNgay(ngayRow);
                e.Handled = true;
            }
        }
    }

    private void XuLyPhimPopupChungTuQuy(KeyEventArgs e, Key phim)
    {
        Control[] midBar = [rdo_XemPhieuThu, rdo_XemPhieuChi, txt_TimChungTuQuy, btn_InChungTuQuy, btn_HuyChungTuQuy, btn_DongPopupChungTu];
        int mIdx = Array.FindIndex(midBar, c => c.IsKeyboardFocusWithin);
        if (mIdx >= 0)
        {
            if (phim == Key.Down && dg_ChungTuQuy.Items.Count > 0)
            {
                FocusDataGridRow(dg_ChungTuQuy, Math.Max(0, dg_ChungTuQuy.SelectedIndex));
                e.Handled = true;
            }
            else if (phim is Key.Left or Key.Right)
            {
                if (FocusControlNgang(midBar, mIdx, phim)) e.Handled = true;
            }
            else if (phim == Key.Enter && midBar[mIdx] is RadioButton rdo)
            {
                rdo.IsChecked = true;
                e.Handled = true;
            }
            return;
        }

        if (dg_ChungTuQuy.IsKeyboardFocusWithin)
        {
            int cur = dg_ChungTuQuy.SelectedIndex;
            if (phim == Key.Up)
            {
                if (cur > 0) FocusDataGridRow(dg_ChungTuQuy, cur - 1);
                else FocusControl(rdo_XemPhieuThu);
                e.Handled = true;
            }
            else if (phim == Key.Down && cur < dg_ChungTuQuy.Items.Count - 1)
            {
                FocusDataGridRow(dg_ChungTuQuy, cur + 1);
                e.Handled = true;
            }
            else if (phim == Key.Enter)
            {
                InChungTuDangChon();
                e.Handled = true;
            }
            else if (phim == Key.Delete && SessionContext.IsOwner)
            {
                btn_HuyChungTuQuy_Click(btn_HuyChungTuQuy, new RoutedEventArgs());
                e.Handled = true;
            }
        }
    }

    private void XuLyPhimTabVietQr(KeyEventArgs e, Key phim)
    {
        Control[] bar = [txt_TimVietQR, btn_TaiVietQR, btn_XacNhanSaoKeChon];
        int idx = Array.FindIndex(bar, c => c.IsKeyboardFocusWithin);
        if (idx >= 0)
        {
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
                else FocusControl(txt_TimVietQR);
                e.Handled = true;
            }
            else if (phim == Key.Down && cur < dg_VietQR.Items.Count - 1)
            {
                FocusDataGridRow(dg_VietQR, cur + 1);
                e.Handled = true;
            }
            else if (phim == Key.Enter && dg_VietQR.SelectedItem is VietQrRowVM row)
            {
                _ = XacNhanSaoKeAsync(row.MaPT);
                e.Handled = true;
            }
        }
    }

    private void XuLyPhimTabSoCai(KeyEventArgs e, Key phim)
    {
        Control[] bar = [cbo_LocLoaiSoNo, cbo_ChonDoiTuongSoNo, cbo_TopSoNo, txt_TimSoCongNo, btn_XuatCsvSoCongNo, btn_TaiSoCongNo];
        int idx = Array.FindIndex(bar, c => c.IsKeyboardFocusWithin);
        if (idx >= 0)
        {
            if (phim == Key.Up) { tab_SoCaiCongNo.Focus(); e.Handled = true; }
            else if (phim == Key.Down && dg_SoCongNo.Items.Count > 0)
            {
                FocusDataGridRow(dg_SoCongNo, Math.Max(0, dg_SoCongNo.SelectedIndex));
                e.Handled = true;
            }
            else if (phim is Key.Left or Key.Right)
            {
                if (FocusControlNgang(bar, idx, phim)) e.Handled = true;
            }
            else if (phim == Key.Enter && bar[idx] is ComboBox combo)
            {
                combo.IsDropDownOpen = true;
                e.Handled = true;
            }
            return;
        }

        if (dg_SoCongNo.IsKeyboardFocusWithin)
        {
            int cur = dg_SoCongNo.SelectedIndex;
            if (phim == Key.Up)
            {
                if (cur > 0) FocusDataGridRow(dg_SoCongNo, cur - 1);
                else FocusControl(cbo_LocLoaiSoNo);
                e.Handled = true;
            }
            else if (phim == Key.Down && cur < dg_SoCongNo.Items.Count - 1)
            {
                FocusDataGridRow(dg_SoCongNo, cur + 1);
                e.Handled = true;
            }
        }
    }

    // ==================== VIEW MODELS ====================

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
