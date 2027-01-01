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
using GUI.Views.Popups;
using Microsoft.Win32;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class ucCongNoThuChi : UserControl
{
    private static readonly SolidColorBrush PrimaryBlueBrush = Freeze(0, 112, 244);
    private static readonly SolidColorBrush PrimaryBlueSoftBg = Freeze(239, 246, 255);
    private static readonly SolidColorBrush GreenSoftBg = Freeze(240, 253, 244);
    private static readonly SolidColorBrush GreenBorderBrush = Freeze(187, 247, 208);
    private static readonly SolidColorBrush GreenStrongBrush = Freeze(21, 128, 61);
    private static readonly SolidColorBrush AmberSoftBg = Freeze(255, 251, 235);
    private static readonly SolidColorBrush AmberBorderBrush = Freeze(253, 230, 138);
    private static readonly SolidColorBrush AmberStrongBrush = Freeze(180, 83, 9);
    private static readonly SolidColorBrush AmberAmountBrush = Freeze(217, 119, 6);
    private static readonly SolidColorBrush RedSoftBg = Freeze(254, 242, 242);
    private static readonly SolidColorBrush RedBorderBrush = Freeze(254, 202, 202);
    private static readonly SolidColorBrush RedStrongBrush = Freeze(220, 38, 38);
    private static readonly SolidColorBrush DarkTextBrush = Freeze(15, 23, 42);
    private static readonly SolidColorBrush MutedTextBrush = Freeze(100, 116, 139);
    private static readonly SolidColorBrush DialogAccentBrush = Freeze(0, 74, 173);
    private static readonly SolidColorBrush DialogMutedBrush = Freeze(71, 85, 105);

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private List<KhachHangDto> _dsKhachHang = new();
    private List<NhaCungCapDto> _dsNhaCungCap = new();
    private List<SoQuyNgayDto> _dsSoQuyNgay = new();
    private List<PhieuThuDto> _dsPhieuThu = new();
    private List<PhieuChiDto> _dsPhieuChi = new();
    private List<VietQRChuaDoiSoatDto> _dsVietQr = new();
    private List<PhieuThuDto> _dsVietQrDaXacNhan = new();
    private List<SoCongNoDto> _dsSoCongNo = new();
    private List<SoCongNoDto> _dsSoCongNoHienThi = new();

    private KhachHangDto? _khDangChon;
    private NhaCungCapDto? _nccDangChon;

    // Trạng thái chế độ hiển thị từng tab
    private bool _cheDoThuKhach = true;
    private string _hinhThucGachNo = PaymentMethods.TienMat;
    private string _loaiPhieuQuyLoc = "ALL"; // ALL | THU | CHI
    private DateTime? _ngaySoQuyDangLoc;
    private bool _vietQrXemDaXacNhan;
    private string _loaiSoNoLoc = "ALL"; // ALL | KH | NCC

    // Cờ kiểm soát vòng lặp sự kiện và chống bấm đúp
    private bool _dangTuCapNhat;
    private bool _dangChuyenTabTuCode;
    private bool _dangCapNhatNgaySoQuy;
    private bool _dangCapNhatNgaySoNo;
    private bool _dangNapBoLocSoNo;
    private bool _dangFormatSoTien;
    private bool _dangTaiDuLieu;
    private bool _dangLapPhieu;
    private bool _dangHuyChungTu;
    private bool _dangXacNhanQr;

    private int _phienBanGachNo = -1;
    private int _phienBanSoQuy = -1;
    private int _phienBanVietQr = -1;
    private int _phienBanSoNo = -1;

    private readonly DispatcherTimer _soQuyDateDebounce;
    private readonly DispatcherTimer _soNoDateDebounce;

    public ucCongNoThuChi()
    {
        InitializeComponent();

        _soQuyDateDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _soQuyDateDebounce.Tick += async (_, _) =>
        {
            _soQuyDateDebounce.Stop();
            await TaiSoQuyAsync();
        };

        _soNoDateDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _soNoDateDebounce.Tick += async (_, _) =>
        {
            _soNoDateDebounce.Stop();
            await TaiSoCongNoAsync();
        };

        _dangCapNhatNgaySoQuy = true;
        dp_SoQuyTu.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        dp_SoQuyDen.SelectedDate = DateTime.Today;
        _dangCapNhatNgaySoQuy = false;

        DanhDauNutKySoQuy(btn_KyThangNay);
        PreviewKeyDown += UcCongNoThuChi_PreviewKeyDown;
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
        KhoDuLieuChung.DuLieuThayDoi += KhoDuLieuChung_DuLieuThayDoi;

        ApDungPhanQuyen();
        if (!_dangChuyenTabTuCode)
            await TaiDuLieuTabHienTaiAsync(force: false);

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
        _soQuyDateDebounce.Stop();
        _soNoDateDebounce.Stop();
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
    }

    private async void KhoDuLieuChung_DuLieuThayDoi()
    {
        if (_dangTuCapNhat || !IsLoaded) return;
        await Dispatcher.InvokeAsync(async () =>
        {
            if (!_dangTuCapNhat && IsLoaded)
                await TaiDuLieuTabHienTaiAsync(force: false);
        });
    }

    private void ApDungPhanQuyen()
    {
        bool isOwner = SessionContext.IsOwner;
        tab_VietQR.Visibility = isOwner ? Visibility.Visible : Visibility.Collapsed;
        tab_SoCaiCongNo.Visibility = isOwner ? Visibility.Visible : Visibility.Collapsed;

        if (!isOwner && tab_CongNo.SelectedIndex >= 2)
            tab_CongNo.SelectedIndex = 0;
    }

    public async Task MoTabVaChonDoiTuongAsync(int tabIndex, int? maKH, int? maNCC)
    {
        if (!SessionContext.IsOwner && tabIndex >= 2)
            tabIndex = 0;

        _dangChuyenTabTuCode = true;
        try
        {
            tab_CongNo.SelectedIndex = Math.Clamp(tabIndex, 0, tab_CongNo.Items.Count - 1);
            await TaiDanhSachCongNoAsync();

            if (tabIndex == 0)
            {
                txt_TimDoiTacNo.Text = string.Empty;
                if (maKH.HasValue)
                {
                    ChuyenCheDoGachNo(laThuKhach: true);
                    if (dg_KhachNo.ItemsSource is List<KhachNoRowVM> dsKh)
                    {
                        KhachNoRowVM? target = dsKh.FirstOrDefault(x => x.Goc.MaKH == maKH.Value);
                        if (target is not null) dg_KhachNo.SelectedItem = target;
                    }
                }
                else if (maNCC.HasValue)
                {
                    ChuyenCheDoGachNo(laThuKhach: false);
                    if (dg_NccNo.ItemsSource is List<NccNoRowVM> dsNcc)
                    {
                        NccNoRowVM? target = dsNcc.FirstOrDefault(x => x.Goc.MaNCC == maNCC.Value);
                        if (target is not null) dg_NccNo.SelectedItem = target;
                    }
                }
            }
            else if (tabIndex == 1)
            {
                await TaiSoQuyAsync();
            }
            else if (tabIndex == 2 && SessionContext.IsOwner)
            {
                await TaiVietQRAsync();
            }
            else if (tabIndex == 3 && SessionContext.IsOwner)
            {
                _dangNapBoLocSoNo = true;
                try
                {
                    if (maKH.HasValue)
                    {
                        DatLoaiSoNo("KH");
                        NapDanhSachChonDoiTuongSoNo();
                        ChonDoiTuongTrongCombo(maKH.Value, null);
                    }
                    else if (maNCC.HasValue)
                    {
                        DatLoaiSoNo("NCC");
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

            if (SessionContext.IsOwner && tabIndex != 2 && _phienBanVietQr != KhoDuLieuChung.PhienBanDuLieu)
                await TaiVietQRAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể mở dữ liệu Công nợ & Sổ quỹ", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangChuyenTabTuCode = false;
        }
    }

    private async Task TaiDuLieuTabHienTaiAsync(bool force)
    {
        if (!SessionContext.IsAuthenticated || _dangTaiDuLieu) return;

        int ver = KhoDuLieuChung.PhienBanDuLieu;
        _dangTaiDuLieu = true;
        try
        {
            List<Task> tasks = new();

            if (tab_CongNo.SelectedIndex == 0 && (force || _phienBanGachNo != ver))
                tasks.Add(TaiDanhSachCongNoAsync());
            else if (tab_CongNo.SelectedIndex == 1 && (force || _phienBanSoQuy != ver))
                tasks.Add(TaiSoQuyAsync());
            else if (tab_CongNo.SelectedIndex == 2 && SessionContext.IsOwner && (force || _phienBanVietQr != ver))
                tasks.Add(TaiVietQRAsync());
            else if (tab_CongNo.SelectedIndex == 3 && SessionContext.IsOwner && (force || _phienBanSoNo != ver))
            {
                if (_phienBanGachNo != ver)
                    tasks.Add(TaiDanhSachCongNoAsync());
                tasks.Add(TaiSoCongNoAsync());
            }

            // Luôn cập nhật badge VietQR cho Chủ sở hữu khi dữ liệu thay đổi
            if (SessionContext.IsOwner && tab_CongNo.SelectedIndex != 2 && (force || _phienBanVietQr != ver))
                tasks.Add(TaiVietQRAsync());

            if (tasks.Count > 0)
                await Task.WhenAll(tasks);

            if (tab_CongNo.SelectedIndex == 3 && SessionContext.IsOwner && cbo_ChonDoiTuongSoNo.ItemsSource is null)
                NapDanhSachChonDoiTuongSoNo();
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

    private async Task TaiToanBoSauGiaoDichAsync()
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

        _phienBanGachNo = -1;
        _phienBanSoQuy = -1;
        _phienBanVietQr = -1;
        _phienBanSoNo = -1;

        await TaiDuLieuTabHienTaiAsync(force: true);
    }

    // ==================== TAB 1: GẠCH NỢ HAI CHIỀU ====================

    private async Task TaiDanhSachCongNoAsync()
    {
        Task<List<KhachHangDto>> tKh = ApiClient.Instance.GetCustomersAsync(loai: null, onlyActive: false);
        Task<List<NhaCungCapDto>> tNcc = ApiClient.Instance.GetSuppliersAsync(onlyActive: false);
        await Task.WhenAll(tKh, tNcc);

        _dsKhachHang = tKh.Result;
        _dsNhaCungCap = tNcc.Result;
        _phienBanGachNo = KhoDuLieuChung.PhienBanDuLieu;

        CapNhatNhanChipGachNo();
        CapNhatDanhSachDoiTacNo();
        NapDanhSachChonDoiTuongSoNo();
    }

    private void CapNhatNhanChipGachNo()
    {
        int soKhNo = _dsKhachHang.Count(x => x.DuNoPhaiThu > 0m);
        decimal tongPhaiThu = _dsKhachHang.Sum(x => x.DuNoPhaiThu);
        btn_ModeThuKH.Content = soKhNo > 0
            ? $"Thu nợ Khách hàng ({soKhNo}) • {tongPhaiThu:N0} VNĐ"
            : "Thu nợ Khách hàng (0)";

        int soNccNo = _dsNhaCungCap.Count(x => x.DuNoPhaiTra > 0m);
        decimal tongPhaiTra = _dsNhaCungCap.Sum(x => x.DuNoPhaiTra);
        btn_ModeChiNCC.Content = soNccNo > 0
            ? $"Trả nợ NCC ({soNccNo}) • {tongPhaiTra:N0} VNĐ"
            : "Trả nợ NCC (0)";
    }

    private void ChuyenCheDoGachNo(bool laThuKhach)
    {
        _cheDoThuKhach = laThuKhach;
        btn_ModeThuKH.Tag = laThuKhach ? "Active" : null;
        btn_ModeChiNCC.Tag = laThuKhach ? null : "Active";

        dg_KhachNo.Visibility = laThuKhach ? Visibility.Visible : Visibility.Collapsed;
        dg_NccNo.Visibility = laThuKhach ? Visibility.Collapsed : Visibility.Visible;

        lbl_PlaceholderTimDoiTacNo.Text = laThuKhach
            ? "Tìm khách hàng còn nợ theo tên, SĐT..."
            : "Tìm nhà cung cấp còn nợ theo tên, SĐT, STK...";

        // Đặt lại hình thức thanh toán về Tiền mặt khi đổi chiều
        DatHinhThucGachNo(PaymentMethods.TienMat);
        CapNhatGiaoDienFormTheoCheDo();
        CapNhatDanhSachDoiTacNo();
    }

    private void CapNhatGiaoDienFormTheoCheDo()
    {
        if (_cheDoThuKhach)
        {
            bd_LoaiPhieuBadge.Background = PrimaryBlueSoftBg;
            lbl_LoaiPhieuBadge.Foreground = PrimaryBlueBrush;
            lbl_LoaiPhieuBadge.Text = "PHIẾU THU NỢ KHÁCH HÀNG";
            lbl_NhanDuNoHienTai.Text = "Dư nợ phải thu hiện tại";
            lbl_DuNoHienTai.Foreground = AmberAmountBrush;
            lbl_NhanSoTien.Text = "Số tiền thu (VNĐ) *";
            btn_ChonHet.Content = "Thu hết";
            lbl_NhanHinhThuc.Text = "Hình thức thu *";
            btn_HtttChuyenKhoan.Content = "Chuyển khoản";
            lbl_NhanGhiChu.Text = "Ghi chú phiếu thu";
            btn_LapPhieuGachNo.Content = "Lập phiếu thu nợ";
            btn_LapPhieuGachNo.Style = (Style)FindResource("PrimaryButtonStyle");
        }
        else
        {
            bd_LoaiPhieuBadge.Background = GreenSoftBg;
            lbl_LoaiPhieuBadge.Foreground = GreenStrongBrush;
            lbl_LoaiPhieuBadge.Text = "PHIẾU CHI TRẢ NỢ NHÀ CUNG CẤP";
            lbl_NhanDuNoHienTai.Text = "Dư nợ phải trả hiện tại";
            lbl_DuNoHienTai.Foreground = RedStrongBrush;
            lbl_NhanSoTien.Text = "Số tiền chi (VNĐ) *";
            btn_ChonHet.Content = "Trả hết";
            lbl_NhanHinhThuc.Text = "Hình thức chi *";
            btn_HtttChuyenKhoan.Content = "Chuyển khoản";
            lbl_NhanGhiChu.Text = "Ghi chú phiếu chi";
            btn_LapPhieuGachNo.Content = "Lập phiếu chi trả nợ";
            btn_LapPhieuGachNo.Style = (Style)FindResource("SuccessButtonStyle");
        }

        CapNhatNutQrThuNo();
    }

    private void CapNhatDanhSachDoiTacNo()
    {
        string tuKhoa = txt_TimDoiTacNo.Text.Trim();

        if (_cheDoThuKhach)
        {
            IEnumerable<KhachHangDto> query = _dsKhachHang.Where(x => x.DuNoPhaiThu > 0m);
            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                query = query.Where(x =>
                    x.TenKH.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(x.SoDienThoai) && x.SoDienThoai.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)));
            }

            List<KhachNoRowVM> ds = query
                .OrderByDescending(x => x.DuNoPhaiThu)
                .Select(x => new KhachNoRowVM(x))
                .ToList();

            dg_KhachNo.ItemsSource = ds;

            if (_khDangChon is not null)
                dg_KhachNo.SelectedItem = ds.FirstOrDefault(x => x.Goc.MaKH == _khDangChon.MaKH);

            if (dg_KhachNo.SelectedItem is null && ds.Count > 0)
                dg_KhachNo.SelectedIndex = 0;
            else if (ds.Count == 0)
            {
                _khDangChon = null;
                HienThiFormTrong(string.IsNullOrWhiteSpace(tuKhoa));
            }
            else
            {
                NapThongTinFormTuDoiTacDangChon();
            }
        }
        else
        {
            IEnumerable<NhaCungCapDto> query = _dsNhaCungCap.Where(x => x.DuNoPhaiTra > 0m);
            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                query = query.Where(x =>
                    x.TenNCC.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(x.SoDienThoai) && x.SoDienThoai.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrWhiteSpace(x.NganHang) && x.NganHang.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrWhiteSpace(x.SoTaiKhoan) && x.SoTaiKhoan.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)));
            }

            List<NccNoRowVM> ds = query
                .OrderByDescending(x => x.DuNoPhaiTra)
                .Select(x => new NccNoRowVM(x))
                .ToList();

            dg_NccNo.ItemsSource = ds;

            if (_nccDangChon is not null)
                dg_NccNo.SelectedItem = ds.FirstOrDefault(x => x.Goc.MaNCC == _nccDangChon.MaNCC);

            if (dg_NccNo.SelectedItem is null && ds.Count > 0)
                dg_NccNo.SelectedIndex = 0;
            else if (ds.Count == 0)
            {
                _nccDangChon = null;
                HienThiFormTrong(string.IsNullOrWhiteSpace(tuKhoa));
            }
            else
            {
                NapThongTinFormTuDoiTacDangChon();
            }
        }
    }

    private void HienThiFormTrong(bool khongCoTuKhoa)
    {
        grd_GachNoContent.Visibility = Visibility.Collapsed;
        bd_GachNoEmpty.Visibility = Visibility.Visible;

        if (khongCoTuKhoa)
        {
            bd_EmptyIconGachNo.Background = GreenSoftBg;
            lbl_EmptyIconGachNo.Text = "✓";
            lbl_EmptyIconGachNo.Foreground = GreenStrongBrush;
            btn_EmptyActionGachNo.Content = "Xem Sổ quỹ & Chứng từ";

            if (_cheDoThuKhach)
            {
                lbl_FormTrongTieuDe.Text = "Không còn nợ phải thu";
                lbl_FormTrongMoTa.Text = "Tất cả khách hàng đã thanh toán hết công nợ. Bạn có thể xem lại chứng từ ở Sổ quỹ.";
            }
            else
            {
                lbl_FormTrongTieuDe.Text = "Không còn nợ phải trả";
                lbl_FormTrongMoTa.Text = "Tất cả thương lái / hộ nuôi đều đã thanh toán hết công nợ.";
            }
        }
        else
        {
            bd_EmptyIconGachNo.Background = PrimaryBlueSoftBg;
            lbl_EmptyIconGachNo.Text = "!";
            lbl_EmptyIconGachNo.Foreground = PrimaryBlueBrush;
            btn_EmptyActionGachNo.Content = "Xóa từ khóa tìm kiếm";

            lbl_FormTrongTieuDe.Text = _cheDoThuKhach
                ? "Không tìm thấy khách hàng phù hợp"
                : "Không tìm thấy nhà cung cấp phù hợp";
            lbl_FormTrongMoTa.Text = $"Không có đối tác còn nợ khớp với từ khóa \"{txt_TimDoiTacNo.Text.Trim()}\".";
        }
    }

    private void NapThongTinFormTuDoiTacDangChon()
    {
        if (_cheDoThuKhach)
        {
            if (_khDangChon is null)
            {
                HienThiFormTrong(string.IsNullOrWhiteSpace(txt_TimDoiTacNo.Text));
                return;
            }

            bd_GachNoEmpty.Visibility = Visibility.Collapsed;
            grd_GachNoContent.Visibility = Visibility.Visible;
            pnl_TienIchNcc.Visibility = Visibility.Collapsed;

            string nhom = _khDangChon.LoaiKhachHang == CustomerTypes.DaiLy
                ? "Đại lý"
                : _khDangChon.LoaiKhachHang == CustomerTypes.NhaHang ? "Nhà hàng" : "Khách lẻ";
            string sdt = string.IsNullOrWhiteSpace(_khDangChon.SoDienThoai) ? "Chưa có SĐT" : _khDangChon.SoDienThoai;

            lbl_TenDoiTacChon.Text = _khDangChon.TenKH;
            lbl_ThongTinPhuDoiTac.Text = $"{nhom} • SĐT: {sdt}";
            lbl_DuNoHienTai.Text = $"{_khDangChon.DuNoPhaiThu:N0} VNĐ";

            DatSoTienGachNo(_khDangChon.DuNoPhaiThu);
            txt_GhiChuGachNo.Text = $"Thu nợ khách hàng {_khDangChon.TenKH}";
        }
        else
        {
            if (_nccDangChon is null)
            {
                HienThiFormTrong(string.IsNullOrWhiteSpace(txt_TimDoiTacNo.Text));
                return;
            }

            bd_GachNoEmpty.Visibility = Visibility.Collapsed;
            grd_GachNoContent.Visibility = Visibility.Visible;

            bool coStk = !string.IsNullOrWhiteSpace(_nccDangChon.SoTaiKhoan);
            bool coNganHang = !string.IsNullOrWhiteSpace(_nccDangChon.NganHang);
            lbl_TenDoiTacChon.Text = _nccDangChon.TenNCC;
            lbl_ThongTinPhuDoiTac.Text = !coNganHang && !coStk
                ? "Ngân hàng: Chưa cập nhật số tài khoản"
                : $"Ngân hàng: {_nccDangChon.NganHang} • STK: {_nccDangChon.SoTaiKhoan}".Trim(' ', '•');

            pnl_TienIchNcc.Visibility = coStk ? Visibility.Visible : Visibility.Collapsed;
            btn_QrTraNcc.Visibility = coStk && NganHangCatalog.TimTheoTuKhoa(_nccDangChon.NganHang) is not null
                ? Visibility.Visible
                : Visibility.Collapsed;

            lbl_DuNoHienTai.Text = $"{_nccDangChon.DuNoPhaiTra:N0} VNĐ";
            DatSoTienGachNo(_nccDangChon.DuNoPhaiTra);
            txt_GhiChuGachNo.Text = $"Trả nợ nhà cung cấp {_nccDangChon.TenNCC}";
        }

        CapNhatNutQrThuNo();
    }

    private decimal LayDuNoHienTai() => _cheDoThuKhach
        ? (_khDangChon?.DuNoPhaiThu ?? 0m)
        : (_nccDangChon?.DuNoPhaiTra ?? 0m);

    private void DatSoTienGachNo(decimal soTien)
    {
        _dangFormatSoTien = true;
        try
        {
            txt_SoTienGachNo.Text = soTien > 0m ? soTien.ToString("N0", CultureInfo.InvariantCulture) : string.Empty;
            txt_SoTienGachNo.CaretIndex = txt_SoTienGachNo.Text.Length;
        }
        finally
        {
            _dangFormatSoTien = false;
        }

        CapNhatPreviewDuNoConLai();
    }

    private void CapNhatPreviewDuNoConLai()
    {
        decimal duNo = LayDuNoHienTai();
        bool hopLe = TryParseSoTien(txt_SoTienGachNo.Text, out decimal soTien) && soTien > 0m;
        if (!hopLe)
        {
            lbl_DuNoConLai.Text = $"Còn lại: {duNo:N0} VNĐ";
            lbl_DuNoConLai.Foreground = MutedTextBrush;
            return;
        }

        decimal conLai = duNo - soTien;
        if (conLai < 0m)
        {
            lbl_DuNoConLai.Text = $"Vượt dư nợ {Math.Abs(conLai):N0} VNĐ";
            lbl_DuNoConLai.Foreground = RedStrongBrush;
        }
        else if (conLai == 0m)
        {
            lbl_DuNoConLai.Text = "Còn lại: 0 VNĐ (Tất toán)";
            lbl_DuNoConLai.Foreground = GreenStrongBrush;
        }
        else
        {
            lbl_DuNoConLai.Text = $"Còn lại: {conLai:N0} VNĐ";
            lbl_DuNoConLai.Foreground = AmberStrongBrush;
        }
    }

    private void DatHinhThucGachNo(string httt)
    {
        _hinhThucGachNo = httt;
        bool laTienMat = httt == PaymentMethods.TienMat;
        btn_HtttTienMat.Tag = laTienMat ? "Active" : null;
        btn_HtttChuyenKhoan.Tag = laTienMat ? null : "Active";
        CapNhatNutQrThuNo();
    }

    private void CapNhatNutQrThuNo()
    {
        bool hien = _cheDoThuKhach && _khDangChon is not null && _hinhThucGachNo == PaymentMethods.VietQR;
        btn_XemQrThuNo.Visibility = hien ? Visibility.Visible : Visibility.Collapsed;
    }

    // ==================== TAB 2: SỔ QUỸ & CHỨNG TỪ (MASTER–DETAIL) ====================

    private void DanhDauNutKySoQuy(Button? nutChon)
    {
        Button[] dsNut = [btn_KyHomNay, btn_Ky7Ngay, btn_KyThangNay, btn_KyTatCa];
        foreach (Button btn in dsNut)
            btn.Tag = ReferenceEquals(btn, nutChon) ? "Active" : null;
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

        _dsSoQuyNgay = tSoQuy.Result;
        _dsPhieuThu = tThu.Result;
        _dsPhieuChi = tChi.Result;
        _phienBanSoQuy = KhoDuLieuChung.PhienBanDuLieu;

        List<SoQuyNgayRowVM> rows = new();
        if (_dsSoQuyNgay.Count > 0)
        {
            rows.Add(SoQuyNgayRowVM.TaoDongTatCa(_dsSoQuyNgay));
            rows.AddRange(_dsSoQuyNgay.Select(x => new SoQuyNgayRowVM(x)));
        }

        dg_SoQuyNgay.ItemsSource = rows;
        bd_TrongSoQuyNgay.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // Giữ ngày đang lọc nếu vẫn có trong danh sách, ngược lại chọn "Tất cả ngày"
        SoQuyNgayRowVM? khopNgay = _ngaySoQuyDangLoc.HasValue
            ? rows.FirstOrDefault(x => x.Ngay == _ngaySoQuyDangLoc)
            : null;
        if (khopNgay is not null)
        {
            dg_SoQuyNgay.SelectedItem = khopNgay;
        }
        else
        {
            _ngaySoQuyDangLoc = null;
            if (rows.Count > 0) dg_SoQuyNgay.SelectedIndex = 0;
        }

        CapNhatKpiSoQuy();
        HienThiDanhSachChungTuQuy();
    }

    private void CapNhatKpiSoQuy()
    {
        decimal tongThuTM = _dsSoQuyNgay.Sum(x => x.ThuTienMatChinhThuc);
        decimal tongChiTM = _dsSoQuyNgay.Sum(x => x.ChiTienMatChinhThuc);
        decimal tongTmTamGiu = _dsSoQuyNgay.Sum(x => x.TienMatTamGiuChoDuyet);
        decimal tongChiCK = _dsSoQuyNgay.Sum(x => x.ChiChuyenKhoan);
        decimal tongThuQR = _dsSoQuyNgay.Sum(x => x.ThuVietQRChinhThuc + x.VietQRTamGiuChoDuyet);
        decimal tongChenhLech = _dsSoQuyNgay.Sum(x => x.ChenhLechTienMatThucTeTrongKet);

        lbl_TongThuTM.Text = $"{tongThuTM:N0} VNĐ";
        lbl_PhuThuTM.Text = tongTmTamGiu > 0m
            ? $"TM tạm giữ chờ duyệt: {tongTmTamGiu:N0} VNĐ"
            : "Tiền mặt đã ghi nhận chính thức";
        lbl_PhuThuTM.Foreground = tongTmTamGiu > 0m ? AmberStrongBrush : MutedTextBrush;

        lbl_TongChiTM.Text = $"{tongChiTM:N0} VNĐ";
        lbl_PhuChiCK.Text = $"Chi chuyển khoản: {tongChiCK:N0} VNĐ";

        lbl_TongThuQR.Text = $"{tongThuQR:N0} VNĐ";
        int soChoSaoKe = _dsPhieuThu.Count(p => p.TrangThai == 1 && p.HinhThucTT == PaymentMethods.VietQR && !p.DaXacNhanSaoKe);
        decimal tienChoSaoKe = _dsPhieuThu
            .Where(p => p.TrangThai == 1 && p.HinhThucTT == PaymentMethods.VietQR && !p.DaXacNhanSaoKe)
            .Sum(p => p.SoTien);
        if (soChoSaoKe > 0)
        {
            lbl_PhuVietQR.Text = $"Chờ sao kê: {tienChoSaoKe:N0} VNĐ ({soChoSaoKe} phiếu)";
            lbl_PhuVietQR.Foreground = AmberStrongBrush;
        }
        else
        {
            lbl_PhuVietQR.Text = "Đã khớp sao kê ngân hàng";
            lbl_PhuVietQR.Foreground = MutedTextBrush;
        }

        lbl_TongChenhLechKet.Text = $"{tongChenhLech:N0} VNĐ";
        lbl_TongChenhLechKet.Foreground = tongChenhLech < 0m ? RedStrongBrush : DarkTextBrush;
    }

    private void HienThiDanhSachChungTuQuy()
    {
        bool isOwner = SessionContext.IsOwner;
        IEnumerable<PhieuThuDto> qThu = _dsPhieuThu;
        IEnumerable<PhieuChiDto> qChi = _dsPhieuChi;

        if (_ngaySoQuyDangLoc.HasValue)
        {
            DateTime d = _ngaySoQuyDangLoc.Value.Date;
            qThu = qThu.Where(x => x.NgayThu.Date == d);
            qChi = qChi.Where(x => x.NgayChi.Date == d);
        }

        List<ChungTuQuyRowVM> dsThu = qThu.Select(x => new ChungTuQuyRowVM(x, isOwner)).ToList();
        List<ChungTuQuyRowVM> dsChi = qChi.Select(x => new ChungTuQuyRowVM(x, isOwner)).ToList();

        btn_LocTatCaPhieu.Content = $"Tất cả ({dsThu.Count + dsChi.Count})";
        btn_LocPhieuThu.Content = $"Phiếu Thu ({dsThu.Count})";
        btn_LocPhieuChi.Content = $"Phiếu Chi ({dsChi.Count})";

        IEnumerable<ChungTuQuyRowVM> source = _loaiPhieuQuyLoc switch
        {
            "THU" => dsThu,
            "CHI" => dsChi,
            _ => dsThu.Concat(dsChi).OrderByDescending(x => x.NgayLap).ThenByDescending(x => x.MaPhieu)
        };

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
        if (list.Count > 0) dg_ChungTuQuy.SelectedIndex = 0;
    }

    // ==================== TAB 3: ĐỐI SOÁT SAO KÊ VIETQR ====================

    private async Task TaiVietQRAsync()
    {
        if (!SessionContext.IsOwner) return;

        Task<List<VietQRChuaDoiSoatDto>> tCho = ApiClient.Instance.GetUnreconciledVietQrAsync();
        Task<List<PhieuThuDto>> tThu = ApiClient.Instance.GetReceiptsAsync(fromDate: null, toDate: null, maKH: null, trangThai: 1);
        await Task.WhenAll(tCho, tThu);

        // Sắp xếp phiếu quá hạn / chờ lâu nhất lên đầu
        _dsVietQr = tCho.Result
            .OrderByDescending(x => x.SoGioChoXacNhan)
            .ThenBy(x => x.NgayThu)
            .ToList();

        _dsVietQrDaXacNhan = tThu.Result
            .Where(x => x.HinhThucTT == PaymentMethods.VietQR && x.DaXacNhanSaoKe)
            .OrderByDescending(x => x.NgayXacNhanSaoKe ?? x.NgayThu)
            .ToList();

        _phienBanVietQr = KhoDuLieuChung.PhienBanDuLieu;

        CapNhatBadgeVaBannerVietQr();
        HienThiDanhSachVietQr();
    }

    private void CapNhatBadgeVaBannerVietQr()
    {
        int soCho = _dsVietQr.Count;
        int quaHan = _dsVietQr.Count(x => x.CanhBaoQuaHan24h);
        decimal tongTienCho = _dsVietQr.Sum(x => x.SoTien);

        btn_QrChoDoiSoat.Content = $"Chờ đối soát ({soCho})";
        btn_QrDaXacNhan.Content = $"Đã xác nhận ({_dsVietQrDaXacNhan.Count})";

        if (soCho > 0)
        {
            bd_BadgeVietQR.Visibility = Visibility.Visible;
            lbl_BadgeVietQR.Text = soCho.ToString(CultureInfo.InvariantCulture);
            bd_BadgeVietQR.Background = quaHan > 0 ? RedSoftBg : AmberSoftBg;
            lbl_BadgeVietQR.Foreground = quaHan > 0 ? RedStrongBrush : AmberStrongBrush;
        }
        else
        {
            bd_BadgeVietQR.Visibility = Visibility.Collapsed;
        }

        if (_vietQrXemDaXacNhan)
        {
            decimal tongDaKhop = _dsVietQrDaXacNhan.Sum(x => x.SoTien);
            bd_BannerVietQR.Background = GreenSoftBg;
            bd_BannerVietQR.BorderBrush = GreenBorderBrush;
            lbl_ThongTinVietQR.Foreground = GreenStrongBrush;
            lbl_ThongTinVietQR.Text = $"Hiển thị {_dsVietQrDaXacNhan.Count} phiếu thu chuyển khoản đã xác nhận sao kê ngân hàng • Tổng {tongDaKhop:N0} VNĐ.";
        }
        else if (quaHan > 0)
        {
            bd_BannerVietQR.Background = RedSoftBg;
            bd_BannerVietQR.BorderBrush = RedBorderBrush;
            lbl_ThongTinVietQR.Foreground = RedStrongBrush;
            lbl_ThongTinVietQR.Text = $"Có {soCho} phiếu chuyển khoản chưa đối chiếu sao kê • Tổng {tongTienCho:N0} VNĐ ({quaHan} phiếu quá hạn ≥ 24 giờ — ưu tiên cũ nhất trước).";
        }
        else if (soCho > 0)
        {
            bd_BannerVietQR.Background = AmberSoftBg;
            bd_BannerVietQR.BorderBrush = AmberBorderBrush;
            lbl_ThongTinVietQR.Foreground = AmberStrongBrush;
            lbl_ThongTinVietQR.Text = $"Có {soCho} phiếu chuyển khoản đang chờ đối chiếu sao kê ngân hàng • Tổng {tongTienCho:N0} VNĐ.";
        }
        else
        {
            bd_BannerVietQR.Background = GreenSoftBg;
            bd_BannerVietQR.BorderBrush = GreenBorderBrush;
            lbl_ThongTinVietQR.Foreground = GreenStrongBrush;
            lbl_ThongTinVietQR.Text = "Tất cả phiếu thu chuyển khoản đều đã được đối chiếu sao kê ngân hàng.";
        }
    }

    private void HienThiDanhSachVietQr()
    {
        string tuKhoa = txt_TimVietQR.Text.Trim();
        List<VietQrRowVM> list;

        if (_vietQrXemDaXacNhan)
        {
            IEnumerable<PhieuThuDto> q = _dsVietQrDaXacNhan;
            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                q = q.Where(x =>
                    x.SoPhieuThu.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                    x.TenKH.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(x.SoHoaDon) && x.SoHoaDon.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrWhiteSpace(x.GhiChu) && x.GhiChu.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)));
            }

            list = q.Select(x => new VietQrRowVM(x)).ToList();
            col_QrChon.Visibility = Visibility.Collapsed;
            col_QrThaoTac.Visibility = Visibility.Collapsed;
            btn_XacNhanHangLoat.Visibility = Visibility.Collapsed;
            lbl_TrongVietQR.Text = "Chưa có phiếu thu chuyển khoản nào đã xác nhận sao kê.";
        }
        else
        {
            IEnumerable<VietQRChuaDoiSoatDto> q = _dsVietQr;
            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                q = q.Where(x =>
                    x.SoPhieuThu.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                    x.TenKH.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(x.SoHoaDon) && x.SoHoaDon.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrWhiteSpace(x.GhiChu) && x.GhiChu.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)));
            }

            list = q.Select(x => new VietQrRowVM(x)).ToList();
            col_QrChon.Visibility = Visibility.Visible;
            col_QrThaoTac.Visibility = Visibility.Visible;
            btn_XacNhanHangLoat.Visibility = Visibility.Visible;
            lbl_TrongVietQR.Text = "Không có phiếu thu chuyển khoản nào chờ đối chiếu sao kê.";
        }

        chk_ChonTatCaQr.IsChecked = false;
        dg_VietQR.ItemsSource = list;
        bd_TrongVietQR.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (list.Count > 0) dg_VietQR.SelectedIndex = 0;

        CapNhatNutXacNhanHangLoat();
    }

    private void CapNhatNutXacNhanHangLoat()
    {
        if (_vietQrXemDaXacNhan || dg_VietQR.ItemsSource is not List<VietQrRowVM> list)
        {
            btn_XacNhanHangLoat.IsEnabled = false;
            btn_XacNhanHangLoat.Content = "Xác nhận đã chọn (0)";
            return;
        }

        List<VietQrRowVM> daChon = list.Where(x => x.IsSelected).ToList();
        if (daChon.Count == 0)
        {
            btn_XacNhanHangLoat.IsEnabled = false;
            btn_XacNhanHangLoat.Content = "Xác nhận đã chọn (0)";
        }
        else
        {
            decimal tongTien = daChon.Sum(x => x.SoTien);
            btn_XacNhanHangLoat.IsEnabled = !_dangXacNhanQr;
            btn_XacNhanHangLoat.Content = $"Xác nhận đã chọn ({daChon.Count} • {tongTien:N0} VNĐ)";
        }

        if (list.Count > 0)
            chk_ChonTatCaQr.IsChecked = daChon.Count == list.Count;
    }

    // ==================== TAB 4: SỔ CÁI CÔNG NỢ ====================

    private void DatLoaiSoNo(string loai)
    {
        _loaiSoNoLoc = loai;
        btn_SoNoTatCa.Tag = loai == "ALL" ? "Active" : null;
        btn_SoNoKH.Tag = loai == "KH" ? "Active" : null;
        btn_SoNoNCC.Tag = loai == "NCC" ? "Active" : null;
    }

    private void NapDanhSachChonDoiTuongSoNo()
    {
        _dangNapBoLocSoNo = true;
        try
        {
            DoiTuongLocItem? cu = cbo_ChonDoiTuongSoNo.SelectedItem as DoiTuongLocItem;

            List<DoiTuongLocItem> items = new() { new DoiTuongLocItem(null, null, "— Tất cả đối tượng —") };
            if (_loaiSoNoLoc is "ALL" or "KH")
            {
                items.AddRange(_dsKhachHang
                    .Where(x => !x.LaMacDinh)
                    .OrderBy(x => x.TenKH)
                    .Select(x => new DoiTuongLocItem(x.MaKH, null, $"[KH] {x.TenKH}")));
            }
            if (_loaiSoNoLoc is "ALL" or "NCC")
            {
                items.AddRange(_dsNhaCungCap
                    .OrderBy(x => x.TenNCC)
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

        DateTime? tu = dp_SoNoTu.SelectedDate;
        DateTime? den = dp_SoNoDen.SelectedDate;
        btn_XoaNgaySoNo.Visibility = tu.HasValue || den.HasValue ? Visibility.Visible : Visibility.Collapsed;

        if (tu.HasValue && den.HasValue && tu.Value.Date > den.Value.Date)
            return;

        DoiTuongLocItem? chon = cbo_ChonDoiTuongSoNo.SelectedItem as DoiTuongLocItem;
        int top = int.TryParse((cbo_TopSoNo.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out int t) ? t : 100;

        List<SoCongNoDto> raw = await ApiClient.Instance.GetDebtLedgerAsync(chon?.MaKH, chon?.MaNCC, top, tu, den);
        if (chon?.MaKH is null && chon?.MaNCC is null)
        {
            if (_loaiSoNoLoc == "KH") raw = raw.Where(x => x.MaKH.HasValue).ToList();
            else if (_loaiSoNoLoc == "NCC") raw = raw.Where(x => x.MaNCC.HasValue).ToList();
        }

        _dsSoCongNo = raw;
        _phienBanSoNo = KhoDuLieuChung.PhienBanDuLieu;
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

        // Tự ẩn cột Đối tượng khi đã chọn riêng 1 đối tượng để tăng không gian cho các cột số & ghi chú
        DoiTuongLocItem? chon = cbo_ChonDoiTuongSoNo.SelectedItem as DoiTuongLocItem;
        bool dangLocMotDoiTuong = chon is not null && (chon.MaKH.HasValue || chon.MaNCC.HasValue);
        col_SoNoDoiTuong.Visibility = dangLocMotDoiTuong ? Visibility.Collapsed : Visibility.Visible;

        dg_SoCongNo.ItemsSource = rows;
        bd_TrongSoCongNo.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        btn_XuatCsvSoCongNo.IsEnabled = rows.Count > 0;
        if (rows.Count > 0) dg_SoCongNo.SelectedIndex = 0;

        CapNhatTomTatSoCongNo(dangLocMotDoiTuong);
    }

    private void CapNhatTomTatSoCongNo(bool dangLocMotDoiTuong)
    {
        decimal tongTang = _dsSoCongNoHienThi.Sum(x => x.PhatSinhTang);
        decimal tongGiam = _dsSoCongNoHienThi.Sum(x => x.PhatSinhGiam);
        lbl_SoNoKpi2GiaTri.Text = $"{tongTang:N0} VNĐ";
        lbl_SoNoKpi3GiaTri.Text = $"{tongGiam:N0} VNĐ";

        if (dangLocMotDoiTuong && _dsSoCongNoHienThi.Count > 0)
        {
            // Danh sách sắp xếp mới nhất trước (MaSCN DESC)
            decimal dauKy = _dsSoCongNoHienThi[^1].DuNoTruoc;
            decimal cuoiKy = _dsSoCongNoHienThi[0].DuNoSau;
            lbl_SoNoKpi1Nhan.Text = "Đầu kỳ:";
            lbl_SoNoKpi1GiaTri.Text = $"{dauKy:N0} VNĐ";
            pnl_SoNoKpi4.Visibility = Visibility.Visible;
            lbl_SoNoKpi4Nhan.Text = "Cuối kỳ:";
            lbl_SoNoKpi4GiaTri.Text = $"{cuoiKy:N0} VNĐ";
            lbl_SoNoKpi4GiaTri.Foreground = cuoiKy > 0m ? AmberStrongBrush : GreenStrongBrush;
        }
        else
        {
            lbl_SoNoKpi1Nhan.Text = "Số bút toán:";
            lbl_SoNoKpi1GiaTri.Text = $"{_dsSoCongNoHienThi.Count:N0} dòng";
            pnl_SoNoKpi4.Visibility = Visibility.Collapsed;
        }
    }

    // ==================== EVENT HANDLERS ====================

    private void SoTien_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!e.Text.All(ch => char.IsDigit(ch) || ch == ',' || ch == '.'))
            e.Handled = true;
    }

    private void txt_SoTienGachNo_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_dangFormatSoTien || !IsLoaded) return;

        string raw = txt_SoTienGachNo.Text;
        string digits = new(raw.Where(char.IsDigit).ToArray());

        _dangFormatSoTien = true;
        try
        {
            if (string.IsNullOrEmpty(digits))
            {
                txt_SoTienGachNo.Text = string.Empty;
            }
            else if (decimal.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out decimal val))
            {
                int caretFromRight = raw.Length - txt_SoTienGachNo.CaretIndex;
                string formatted = val.ToString("N0", CultureInfo.InvariantCulture);
                if (!string.Equals(raw, formatted, StringComparison.Ordinal))
                {
                    txt_SoTienGachNo.Text = formatted;
                    txt_SoTienGachNo.CaretIndex = Math.Clamp(formatted.Length - caretFromRight, 0, formatted.Length);
                }
            }
        }
        finally
        {
            _dangFormatSoTien = false;
        }

        CapNhatPreviewDuNoConLai();
    }

    private void btn_ModeThuKH_Click(object sender, RoutedEventArgs e) => ChuyenCheDoGachNo(laThuKhach: true);
    private void btn_ModeChiNCC_Click(object sender, RoutedEventArgs e) => ChuyenCheDoGachNo(laThuKhach: false);

    private void btn_EmptyActionGachNo_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(txt_TimDoiTacNo.Text))
        {
            txt_TimDoiTacNo.Text = string.Empty;
            FocusControl(txt_TimDoiTacNo);
        }
        else
        {
            tab_CongNo.SelectedIndex = 1;
        }
    }

    private bool _dangChonGoiY;

    private void txt_TimDoiTacNo_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimDoiTacNo.Visibility = string.IsNullOrEmpty(txt_TimDoiTacNo.Text) ? Visibility.Visible : Visibility.Collapsed;
        CapNhatDanhSachDoiTacNo();
        if (!_dangChonGoiY && txt_TimDoiTacNo.IsKeyboardFocusWithin)
            CapNhatGoiYDoiTac(moPopup: true);
    }

    private void txt_TimDoiTacNo_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!_dangChonGoiY) CapNhatGoiYDoiTac(moPopup: true);
    }

    private void txt_TimDoiTacNo_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (txt_TimDoiTacNo.IsKeyboardFocusWithin && !pop_GoiYDoiTac.IsOpen)
            CapNhatGoiYDoiTac(moPopup: true);
    }

    private void btn_MoGoiYDoiTac_Click(object sender, RoutedEventArgs e)
    {
        if (pop_GoiYDoiTac.IsOpen)
        {
            pop_GoiYDoiTac.IsOpen = false;
            return;
        }
        CapNhatGoiYDoiTac(moPopup: true, hienTatCa: true);
    }

    private void txt_TimDoiTacNo_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && pop_GoiYDoiTac.IsOpen)
        {
            pop_GoiYDoiTac.IsOpen = false;
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && pop_GoiYDoiTac.IsOpen && lst_GoiYDoiTac.Items.Count > 0)
        {
            if (lst_GoiYDoiTac.SelectedItem is not GoiYDoiTacItem item)
                item = (GoiYDoiTacItem)lst_GoiYDoiTac.Items[0];
            ChonGoiYDoiTac(item);
            e.Handled = true;
        }
    }

    private void lst_GoiYDoiTac_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (lst_GoiYDoiTac.SelectedItem is GoiYDoiTacItem item)
            ChonGoiYDoiTac(item);
    }

    private void CapNhatGoiYDoiTac(bool moPopup, bool hienTatCa = false)
    {
        string tuKhoa = hienTatCa ? string.Empty : txt_TimDoiTacNo.Text.Trim();
        List<GoiYDoiTacItem> items = new();

        if (_cheDoThuKhach)
        {
            IEnumerable<KhachHangDto> q = _dsKhachHang.Where(x => !x.LaMacDinh);
            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                q = q.Where(x =>
                    x.TenKH.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(x.SoDienThoai) && x.SoDienThoai.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)));
            }

            items = q
                .OrderByDescending(x => x.DuNoPhaiThu > 0m)
                .ThenByDescending(x => x.DuNoPhaiThu)
                .ThenBy(x => x.TenKH)
                .Select(x => new GoiYDoiTacItem(
                    x.TenKH,
                    string.IsNullOrWhiteSpace(x.SoDienThoai) ? "Chưa có SĐT" : $"SĐT: {x.SoDienThoai}",
                    x.DuNoPhaiThu > 0m ? $"Còn nợ: {x.DuNoPhaiThu:N0} VNĐ" : "Đã trả hết",
                    x.DuNoPhaiThu > 0m ? AmberAmountBrush : GreenStrongBrush,
                    KhachHang: x,
                    NhaCungCap: null))
                .ToList();
        }
        else
        {
            IEnumerable<NhaCungCapDto> q = _dsNhaCungCap;
            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                q = q.Where(x =>
                    x.TenNCC.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrWhiteSpace(x.SoDienThoai) && x.SoDienThoai.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrWhiteSpace(x.SoTaiKhoan) && x.SoTaiKhoan.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase)));
            }

            items = q
                .OrderByDescending(x => x.DuNoPhaiTra > 0m)
                .ThenByDescending(x => x.DuNoPhaiTra)
                .ThenBy(x => x.TenNCC)
                .Select(x => new GoiYDoiTacItem(
                    x.TenNCC,
                    string.IsNullOrWhiteSpace(x.SoTaiKhoan)
                        ? (string.IsNullOrWhiteSpace(x.SoDienThoai) ? "Chưa có SĐT / STK" : $"SĐT: {x.SoDienThoai}")
                        : $"{x.NganHang} • STK: {x.SoTaiKhoan}".Trim(' ', '•'),
                    x.DuNoPhaiTra > 0m ? $"Còn nợ: {x.DuNoPhaiTra:N0} VNĐ" : "Đã trả hết",
                    x.DuNoPhaiTra > 0m ? RedStrongBrush : GreenStrongBrush,
                    KhachHang: null,
                    NhaCungCap: x))
                .ToList();
        }

        lst_GoiYDoiTac.ItemsSource = items;
        pop_GoiYDoiTac.IsOpen = moPopup && items.Count > 0;
    }

    private void ChonGoiYDoiTac(GoiYDoiTacItem item)
    {
        pop_GoiYDoiTac.IsOpen = false;
        _dangChonGoiY = true;
        try
        {
            if (item.KhachHang is not null)
            {
                if (item.KhachHang.DuNoPhaiThu > 0m)
                {
                    txt_TimDoiTacNo.Text = item.KhachHang.TenKH;
                    txt_TimDoiTacNo.CaretIndex = txt_TimDoiTacNo.Text.Length;
                    CapNhatDanhSachDoiTacNo();
                    if (dg_KhachNo.ItemsSource is List<KhachNoRowVM> ds)
                    {
                        KhachNoRowVM? target = ds.FirstOrDefault(x => x.Goc.MaKH == item.KhachHang.MaKH);
                        if (target is not null) dg_KhachNo.SelectedItem = target;
                    }
                }
                else
                {
                    frmChiTietCongNoKhachHang popup = new(item.KhachHang) { Owner = Window.GetWindow(this) };
                    popup.ShowDialog();
                }
            }
            else if (item.NhaCungCap is not null)
            {
                if (item.NhaCungCap.DuNoPhaiTra > 0m)
                {
                    txt_TimDoiTacNo.Text = item.NhaCungCap.TenNCC;
                    txt_TimDoiTacNo.CaretIndex = txt_TimDoiTacNo.Text.Length;
                    CapNhatDanhSachDoiTacNo();
                    if (dg_NccNo.ItemsSource is List<NccNoRowVM> ds)
                    {
                        NccNoRowVM? target = ds.FirstOrDefault(x => x.Goc.MaNCC == item.NhaCungCap.MaNCC);
                        if (target is not null) dg_NccNo.SelectedItem = target;
                    }
                }
                else
                {
                    frmChiTietCongNoNcc popup = new(item.NhaCungCap) { Owner = Window.GetWindow(this) };
                    popup.ShowDialog();
                }
            }
        }
        finally
        {
            _dangChonGoiY = false;
        }
    }

    private sealed record GoiYDoiTacItem(
        string Ten,
        string ThongTinPhu,
        string TrangThaiNoHienThi,
        Brush MauTrangThai,
        KhachHangDto? KhachHang,
        NhaCungCapDto? NhaCungCap);

    private void dg_KhachNo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_KhachNo.SelectedItem is not KhachNoRowVM row) return;
        _khDangChon = row.Goc;
        if (_cheDoThuKhach) NapThongTinFormTuDoiTacDangChon();
    }

    private void dg_KhachNo_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_khDangChon is not null)
        {
            frmChiTietCongNoKhachHang popup = new(_khDangChon) { Owner = Window.GetWindow(this) };
            popup.ShowDialog();
        }
    }

    private void dg_NccNo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_NccNo.SelectedItem is not NccNoRowVM row) return;
        _nccDangChon = row.Goc;
        if (!_cheDoThuKhach) NapThongTinFormTuDoiTacDangChon();
    }

    private void dg_NccNo_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_nccDangChon is not null)
        {
            frmChiTietCongNoNcc popup = new(_nccDangChon) { Owner = Window.GetWindow(this) };
            popup.ShowDialog();
        }
    }

    private void btn_Chon25_Click(object sender, RoutedEventArgs e)
    {
        decimal duNo = LayDuNoHienTai();
        if (duNo <= 0m) return;
        DatSoTienGachNo(Math.Round(duNo * 0.25m, 0, MidpointRounding.AwayFromZero));
    }

    private void btn_Chon50_Click(object sender, RoutedEventArgs e)
    {
        decimal duNo = LayDuNoHienTai();
        if (duNo <= 0m) return;
        DatSoTienGachNo(Math.Round(duNo * 0.50m, 0, MidpointRounding.AwayFromZero));
    }

    private void btn_ChonHet_Click(object sender, RoutedEventArgs e)
    {
        decimal duNo = LayDuNoHienTai();
        if (duNo <= 0m) return;
        DatSoTienGachNo(duNo);
    }

    private void btn_HtttTienMat_Click(object sender, RoutedEventArgs e) => DatHinhThucGachNo(PaymentMethods.TienMat);

    private void btn_HtttChuyenKhoan_Click(object sender, RoutedEventArgs e) =>
        DatHinhThucGachNo(_cheDoThuKhach ? PaymentMethods.VietQR : PaymentMethods.ChuyenKhoan);

    private void btn_CopyStkNcc_Click(object sender, RoutedEventArgs e)
    {
        if (_nccDangChon is null || string.IsNullOrWhiteSpace(_nccDangChon.SoTaiKhoan)) return;
        try
        {
            Clipboard.SetText(_nccDangChon.SoTaiKhoan.Trim());
            MessageBox.Show($"Đã sao chép số tài khoản {_nccDangChon.SoTaiKhoan.Trim()} ({_nccDangChon.NganHang}).", "Đã sao chép", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể sao chép STK", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void btn_QrTraNcc_Click(object sender, RoutedEventArgs e)
    {
        if (_nccDangChon is null || string.IsNullOrWhiteSpace(_nccDangChon.SoTaiKhoan)) return;
        NganHangInfo? bank = NganHangCatalog.TimTheoTuKhoa(_nccDangChon.NganHang);
        if (bank is null)
        {
            MessageBox.Show("Chưa nhận diện được mã BIN ngân hàng của nhà cung cấp này.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryParseSoTien(txt_SoTienGachNo.Text, out decimal soTien) || soTien <= 0m)
            soTien = _nccDangChon.DuNoPhaiTra;

        string noiDung = $"TRA NO NCC{_nccDangChon.MaNCC} {_nccDangChon.TenNCC}";
        HienPopupVietQr(
            $"Mã QR Trả Nợ — {_nccDangChon.TenNCC}",
            "MÃ QR CHUYỂN KHOẢN TRẢ NỢ NCC",
            $"{_nccDangChon.TenNCC} • {soTien:N0} VNĐ",
            bank.Bin,
            _nccDangChon.SoTaiKhoan.Trim(),
            bank.TenHienThi,
            _nccDangChon.TenNCC,
            soTien,
            noiDung);
    }

    private void btn_XemQrThuNo_Click(object sender, RoutedEventArgs e)
    {
        if (_khDangChon is null || !TryParseSoTien(txt_SoTienGachNo.Text, out decimal soTien) || soTien <= 0m)
        {
            MessageBox.Show("Vui lòng chọn khách hàng và nhập số tiền thu hợp lệ để tạo mã QR chuyển khoản.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string noiDung = $"THU NO KH{_khDangChon.MaKH} {_khDangChon.TenKH}";
        HienPopupVietQr(
            $"Mã QR chuyển khoản thu nợ — {_khDangChon.TenKH}",
            "MÃ QR CHUYỂN KHOẢN THU NỢ KHÁCH HÀNG",
            $"{_khDangChon.TenKH} • {soTien:N0} VNĐ",
            VietQRBLL.MaNganHangMacDinh,
            VietQRBLL.SoTaiKhoanMacDinh,
            VietQRBLL.TenNganHangMacDinh,
            VietQRBLL.ChuTaiKhoanMacDinh,
            soTien,
            noiDung);
    }

    private void HienPopupVietQr(
        string title,
        string heading,
        string subtitle,
        string bankBin,
        string accountNo,
        string bankName,
        string accountHolder,
        decimal soTien,
        string noiDung)
    {
        string payload = VietQRBLL.TaoChuoiVietQR(bankBin, accountNo, soTien, noiDung);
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
            Title = title,
            Width = 390,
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
                    new TextBlock { Text = heading, FontWeight = FontWeights.Bold, FontSize = 14.5, Foreground = DialogAccentBrush, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = subtitle, FontWeight = FontWeights.SemiBold, FontSize = 13.5, Margin = new Thickness(0, 4, 0, 12), HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
                    new Image { Source = bmp, Width = 240, Height = 240, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = $"{bankName}\nSTK: {accountNo}\nChủ TK: {accountHolder}", TextAlignment = TextAlignment.Center, FontSize = 12, Foreground = DialogMutedBrush, Margin = new Thickness(0, 10, 0, 0) },
                    btnDongQr
                }
            }
        };
        winQr.ShowDialog();
    }

    private async void btn_LapPhieuGachNo_Click(object sender, RoutedEventArgs e)
    {
        if (_dangLapPhieu) return;

        if (_cheDoThuKhach)
            await LapPhieuThuNoAsync();
        else
            await LapPhieuChiNoAsync();
    }

    private async Task LapPhieuThuNoAsync()
    {
        if (_khDangChon is null)
        {
            MessageBox.Show("Vui lòng chọn khách hàng cần thu nợ.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryParseSoTien(txt_SoTienGachNo.Text, out decimal soTien) || soTien <= 0m)
        {
            MessageBox.Show("Số tiền thu nợ phải lớn hơn 0.", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_SoTienGachNo);
            return;
        }

        if (soTien > _khDangChon.DuNoPhaiThu)
        {
            MessageBox.Show($"Số tiền thu ({soTien:N0} VNĐ) không được vượt quá dư nợ hiện tại ({_khDangChon.DuNoPhaiThu:N0} VNĐ).", "Vượt quá dư nợ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_SoTienGachNo);
            return;
        }

        KhachHangDto khChot = _khDangChon;
        string httt = _hinhThucGachNo == PaymentMethods.VietQR ? PaymentMethods.VietQR : PaymentMethods.TienMat;
        string tenHttt = httt == PaymentMethods.VietQR ? "Chuyển khoản" : "Tiền mặt";
        string? ghiChu = string.IsNullOrWhiteSpace(txt_GhiChuGachNo.Text) ? null : txt_GhiChuGachNo.Text.Trim();
        decimal duNoSau = khChot.DuNoPhaiThu - soTien;
        bool inNgay = chk_InNgaySauLuu.IsChecked == true;

        if (MessageBox.Show(
                $"Xác nhận lập Phiếu thu nợ cho [{khChot.TenKH}]?\n• Số tiền thu: {soTien:N0} VNĐ ({tenHttt})\n• Dư nợ trước thu: {khChot.DuNoPhaiThu:N0} VNĐ\n• Dư nợ còn lại: {duNoSau:N0} VNĐ",
                "Xác nhận lập phiếu thu",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        _dangLapPhieu = true;
        btn_LapPhieuGachNo.IsEnabled = false;
        try
        {
            CreatedVoucherResponse res = await ApiClient.Instance.CollectDebtAsync(
                new LapPhieuThuNoRequest(khChot.MaKH, soTien, httt, ghiChu));

            await TaiToanBoSauGiaoDichAsync();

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
            }, SessionContext.IsOwner);

            if (inNgay)
            {
                InChungTuQuy(phieuVuaLap);
            }
            else
            {
                MessageBox.Show(
                    $"Đã lập Phiếu thu nợ {res.SoChungTu} thành công!\n• Khách hàng: {khChot.TenKH}\n• Số tiền: {soTien:N0} VNĐ ({tenHttt})\n• Dư nợ còn lại: {duNoSau:N0} VNĐ",
                    "Đã ghi nhận thu nợ",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lập phiếu thu nợ", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangLapPhieu = false;
            btn_LapPhieuGachNo.IsEnabled = true;
        }
    }

    private async Task LapPhieuChiNoAsync()
    {
        if (_nccDangChon is null)
        {
            MessageBox.Show("Vui lòng chọn nhà cung cấp cần chi trả nợ.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryParseSoTien(txt_SoTienGachNo.Text, out decimal soTien) || soTien <= 0m)
        {
            MessageBox.Show("Số tiền chi trả nợ phải lớn hơn 0.", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_SoTienGachNo);
            return;
        }

        if (soTien > _nccDangChon.DuNoPhaiTra)
        {
            MessageBox.Show($"Số tiền chi ({soTien:N0} VNĐ) không được vượt quá dư nợ phải trả ({_nccDangChon.DuNoPhaiTra:N0} VNĐ).", "Vượt quá dư nợ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_SoTienGachNo);
            return;
        }

        NhaCungCapDto nccChot = _nccDangChon;
        string httt = _hinhThucGachNo == PaymentMethods.ChuyenKhoan ? PaymentMethods.ChuyenKhoan : PaymentMethods.TienMat;
        string tenHttt = httt == PaymentMethods.ChuyenKhoan ? "Chuyển khoản" : "Tiền mặt";
        string? ghiChu = string.IsNullOrWhiteSpace(txt_GhiChuGachNo.Text) ? null : txt_GhiChuGachNo.Text.Trim();
        decimal duNoSau = nccChot.DuNoPhaiTra - soTien;
        bool inNgay = chk_InNgaySauLuu.IsChecked == true;

        if (MessageBox.Show(
                $"Xác nhận lập Phiếu chi trả nợ cho [{nccChot.TenNCC}]?\n• Số tiền chi: {soTien:N0} VNĐ ({tenHttt})\n• Dư nợ trước chi: {nccChot.DuNoPhaiTra:N0} VNĐ\n• Dư nợ còn lại: {duNoSau:N0} VNĐ",
                "Xác nhận lập phiếu chi",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        _dangLapPhieu = true;
        btn_LapPhieuGachNo.IsEnabled = false;
        try
        {
            CreatedVoucherResponse res = await ApiClient.Instance.PayDebtAsync(
                new LapPhieuChiTraNoRequest(nccChot.MaNCC, soTien, httt, ghiChu));

            await TaiToanBoSauGiaoDichAsync();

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
            }, SessionContext.IsOwner);

            if (inNgay)
            {
                InChungTuQuy(phieuVuaLap);
            }
            else
            {
                MessageBox.Show(
                    $"Đã lập Phiếu chi trả nợ {res.SoChungTu} thành công!\n• Nhà cung cấp: {nccChot.TenNCC}\n• Số tiền: {soTien:N0} VNĐ ({tenHttt})\n• Dư nợ còn lại: {duNoSau:N0} VNĐ",
                    "Đã ghi nhận chi trả nợ",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lập phiếu chi trả nợ", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangLapPhieu = false;
            btn_LapPhieuGachNo.IsEnabled = true;
        }
    }

    // --- Tab 2 Events ---

    private async void btn_KyHomNay_Click(object sender, RoutedEventArgs e)
    {
        DanhDauNutKySoQuy(btn_KyHomNay);
        await DatKhoangNgaySoQuyVaTaiAsync(DateTime.Today, DateTime.Today);
    }

    private async void btn_Ky7Ngay_Click(object sender, RoutedEventArgs e)
    {
        DanhDauNutKySoQuy(btn_Ky7Ngay);
        await DatKhoangNgaySoQuyVaTaiAsync(DateTime.Today.AddDays(-6), DateTime.Today);
    }

    private async void btn_KyThangNay_Click(object sender, RoutedEventArgs e)
    {
        DanhDauNutKySoQuy(btn_KyThangNay);
        await DatKhoangNgaySoQuyVaTaiAsync(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), DateTime.Today);
    }

    private async void btn_KyTatCa_Click(object sender, RoutedEventArgs e)
    {
        DanhDauNutKySoQuy(btn_KyTatCa);
        await DatKhoangNgaySoQuyVaTaiAsync(null, null);
    }

    private async Task DatKhoangNgaySoQuyVaTaiAsync(DateTime? tu, DateTime? den)
    {
        _soQuyDateDebounce.Stop();
        _dangCapNhatNgaySoQuy = true;
        try
        {
            dp_SoQuyTu.SelectedDate = tu;
            dp_SoQuyDen.SelectedDate = den;
        }
        finally
        {
            _dangCapNhatNgaySoQuy = false;
        }

        _ngaySoQuyDangLoc = null;
        await TaiSoQuyAsync();
    }

    private void DatePicker_SoQuy_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is DatePicker dp && dp.IsKeyboardFocusWithin)
            DatConTroCuoiDatePicker(dp);

        if (!IsLoaded || _dangCapNhatNgaySoQuy) return;
        DanhDauNutKySoQuy(null);
        _soQuyDateDebounce.Stop();
        _soQuyDateDebounce.Start();
    }

    private void dg_SoQuyNgay_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_SoQuyNgay.SelectedItem is not SoQuyNgayRowVM row) return;
        _ngaySoQuyDangLoc = row.LaTatCa ? null : row.Ngay;
        HienThiDanhSachChungTuQuy();
    }

    private void DatLocLoaiPhieuQuy(string loai)
    {
        _loaiPhieuQuyLoc = loai;
        btn_LocTatCaPhieu.Tag = loai == "ALL" ? "Active" : null;
        btn_LocPhieuThu.Tag = loai == "THU" ? "Active" : null;
        btn_LocPhieuChi.Tag = loai == "CHI" ? "Active" : null;
        HienThiDanhSachChungTuQuy();
    }

    private void btn_LocTatCaPhieu_Click(object sender, RoutedEventArgs e) => DatLocLoaiPhieuQuy("ALL");
    private void btn_LocPhieuThu_Click(object sender, RoutedEventArgs e) => DatLocLoaiPhieuQuy("THU");
    private void btn_LocPhieuChi_Click(object sender, RoutedEventArgs e) => DatLocLoaiPhieuQuy("CHI");

    private void txt_TimChungTuQuy_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimChungTu.Visibility = string.IsNullOrEmpty(txt_TimChungTuQuy.Text) ? Visibility.Visible : Visibility.Collapsed;
        HienThiDanhSachChungTuQuy();
    }

    private void dg_ChungTuQuy_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (dg_ChungTuQuy.SelectedItem is ChungTuQuyRowVM row)
            XemChiTietChungTuQuy(row);
    }

    private void btn_InChungTuDong_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ChungTuQuyRowVM row })
            InChungTuQuy(row);
    }

    private async void btn_HuyChungTuDong_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: ChungTuQuyRowVM row })
            await HuyChungTuQuyAsync(row);
    }

    private void XemChiTietChungTuQuy(ChungTuQuyRowVM row)
    {
        Window dlg = new()
        {
            Title = $"Chi tiết chứng từ — {row.SoChungTu}",
            Width = 440,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Background = Brushes.White,
            Owner = Window.GetWindow(this)
        };

        StackPanel body = new() { Margin = new Thickness(22, 18, 22, 18) };
        body.Children.Add(new TextBlock
        {
            Text = row.LaPhieuThu ? "PHIẾU THU TIỀN" : "PHIẾU CHI TIỀN",
            FontSize = 11.5,
            FontWeight = FontWeights.Bold,
            Foreground = row.LaPhieuThu ? PrimaryBlueBrush : RedStrongBrush
        });
        body.Children.Add(new TextBlock
        {
            Text = $"{row.SoChungTu} • {row.SoTien:N0} VNĐ",
            FontSize = 17,
            FontWeight = FontWeights.Bold,
            Foreground = DarkTextBrush,
            Margin = new Thickness(0, 3, 0, 12)
        });

        Grid infoGrid = new() { Margin = new Thickness(0, 0, 0, 14) };
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(132) });
        infoGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        List<(string Nhan, string GiaTri)> rowsInfo =
        [
            ("Thời gian lập:", row.NgayLap.ToString("dd/MM/yyyy HH:mm")),
            (row.LaPhieuThu ? "Khách hàng:" : "Nhà cung cấp:", row.TenDoiTac),
            ("Chứng từ gốc:", row.ChungTuGoc),
            ("Hình thức TT:", row.HinhThucHienThi),
            ("Trạng thái:", row.TenTrangThai),
            ("Người lập:", row.NguoiLap)
        ];
        if (row.NgayXacNhanSaoKe.HasValue)
            rowsInfo.Add(("Khớp sao kê:", row.NgayXacNhanSaoKe.Value.ToString("dd/MM/yyyy HH:mm")));
        rowsInfo.Add(("Ghi chú:", row.GhiChuHienThi));

        for (int i = 0; i < rowsInfo.Count; i++)
        {
            infoGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            TextBlock lbl = new()
            {
                Text = rowsInfo[i].Nhan,
                Foreground = MutedTextBrush,
                FontSize = 12.5,
                Margin = new Thickness(0, 4, 8, 4)
            };
            TextBlock val = new()
            {
                Text = rowsInfo[i].GiaTri,
                Foreground = DarkTextBrush,
                FontSize = 12.5,
                FontWeight = i == 1 ? FontWeights.SemiBold : FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 4)
            };
            Grid.SetRow(lbl, i);
            Grid.SetColumn(lbl, 0);
            Grid.SetRow(val, i);
            Grid.SetColumn(val, 1);
            infoGrid.Children.Add(lbl);
            infoGrid.Children.Add(val);
        }
        body.Children.Add(infoGrid);

        Button btnDong = new()
        {
            Content = "Đóng",
            Style = (Style)FindResource("SecondaryButtonStyle"),
            Height = 32,
            Margin = new Thickness(0, 0, 8, 0),
            IsCancel = true
        };
        Button btnIn = new()
        {
            Content = "In phiếu",
            Style = (Style)FindResource("PrimaryButtonStyle"),
            Height = 32,
            IsDefault = true
        };
        btnIn.Click += (_, _) =>
        {
            dlg.DialogResult = true;
            InChungTuQuy(row);
        };

        StackPanel footer = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        footer.Children.Add(btnDong);
        footer.Children.Add(btnIn);
        body.Children.Add(footer);

        dlg.Content = body;
        dlg.ShowDialog();
    }

    private static void InChungTuQuy(ChungTuQuyRowVM row)
    {
        CauHinhHeThongDTO cfg = CauHinhHeThongBLL.HienTai;
        bool laPhieuThu = row.LaPhieuThu;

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

    private async Task HuyChungTuQuyAsync(ChungTuQuyRowVM row)
    {
        if (_dangHuyChungTu) return;
        if (!SessionContext.IsOwner)
        {
            MessageBox.Show("Chỉ Chủ sở hữu mới có quyền hủy phiếu thu / chi.", "Phân quyền", MessageBoxButton.OK, MessageBoxImage.Warning);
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
        try
        {
            await ApiClient.Instance.CancelCashVoucherAsync(new HuyPhieuThuChiRequest(row.LoaiPhieuApi, row.MaPhieu, lyDo));
            await TaiToanBoSauGiaoDichAsync();
            MessageBox.Show($"Đã hủy phiếu {row.SoChungTu} và hoàn hồi công nợ tự động.", "Đã hủy phiếu", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể hủy phiếu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangHuyChungTu = false;
        }
    }

    // --- Tab 3 Events (VietQR) ---

    private void btn_QrChoDoiSoat_Click(object sender, RoutedEventArgs e)
    {
        _vietQrXemDaXacNhan = false;
        btn_QrChoDoiSoat.Tag = "Active";
        btn_QrDaXacNhan.Tag = null;
        CapNhatBadgeVaBannerVietQr();
        HienThiDanhSachVietQr();
    }

    private void btn_QrDaXacNhan_Click(object sender, RoutedEventArgs e)
    {
        _vietQrXemDaXacNhan = true;
        btn_QrChoDoiSoat.Tag = null;
        btn_QrDaXacNhan.Tag = "Active";
        CapNhatBadgeVaBannerVietQr();
        HienThiDanhSachVietQr();
    }

    private void txt_TimVietQR_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimVietQR.Visibility = string.IsNullOrEmpty(txt_TimVietQR.Text) ? Visibility.Visible : Visibility.Collapsed;
        HienThiDanhSachVietQr();
    }

    private void chk_ChonTatCaQr_Click(object sender, RoutedEventArgs e)
    {
        if (dg_VietQR.ItemsSource is not List<VietQrRowVM> list) return;
        bool chon = chk_ChonTatCaQr.IsChecked == true;
        foreach (VietQrRowVM row in list)
            row.IsSelected = chon;
        CapNhatNutXacNhanHangLoat();
    }

    private void chk_ChonDongQr_Click(object sender, RoutedEventArgs e) => CapNhatNutXacNhanHangLoat();

    private async void btn_XacNhanSaoKeDong_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: long maPT })
            await XacNhanSaoKeAsync([maPT]);
    }

    private async void btn_XacNhanHangLoat_Click(object sender, RoutedEventArgs e)
    {
        if (dg_VietQR.ItemsSource is not List<VietQrRowVM> list) return;
        List<VietQrRowVM> daChon = list.Where(x => x.IsSelected).ToList();
        if (daChon.Count == 0) return;

        await XacNhanSaoKeAsync(daChon.Select(x => x.MaPT).ToList());
    }

    private async Task XacNhanSaoKeAsync(List<long> dsMaPT)
    {
        if (_dangXacNhanQr || dsMaPT.Count == 0) return;

        if (!SessionContext.IsOwner)
        {
            MessageBox.Show("Chỉ Chủ sở hữu mới có quyền xác nhận sao kê chuyển khoản.", "Phân quyền", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        decimal tongTien = _dsVietQr.Where(x => dsMaPT.Contains(x.MaPT)).Sum(x => x.SoTien);
        string msg = dsMaPT.Count == 1
            ? $"Xác nhận đã kiểm tra sao kê ngân hàng và nhận đủ {tongTien:N0} VNĐ cho phiếu thu chuyển khoản này?"
            : $"Xác nhận đã kiểm tra sao kê ngân hàng cho {dsMaPT.Count} phiếu thu chuyển khoản?\n• Tổng số tiền: {tongTien:N0} VNĐ";

        if (MessageBox.Show(msg, "Xác nhận sao kê chuyển khoản", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        _dangXacNhanQr = true;
        btn_XacNhanHangLoat.IsEnabled = false;
        try
        {
            foreach (long maPT in dsMaPT)
                await ApiClient.Instance.ConfirmVietQrAsync(maPT);

            _phienBanSoQuy = -1;
            await TaiVietQRAsync();
            MessageBox.Show(
                dsMaPT.Count == 1
                    ? "Đã xác nhận đối chiếu sao kê ngân hàng thành công!"
                    : $"Đã xác nhận đối chiếu sao kê thành công cho {dsMaPT.Count} phiếu thu ({tongTien:N0} VNĐ)!",
                "Hoàn tất đối soát",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể xác nhận sao kê", MessageBoxButton.OK, MessageBoxImage.Error);
            await TaiVietQRAsync();
        }
        finally
        {
            _dangXacNhanQr = false;
            CapNhatNutXacNhanHangLoat();
        }
    }

    // --- Tab 4 Events (Sổ cái Công nợ) ---

    private async void btn_SoNoTatCa_Click(object sender, RoutedEventArgs e)
    {
        DatLoaiSoNo("ALL");
        NapDanhSachChonDoiTuongSoNo();
        await TaiSoCongNoAsync();
    }

    private async void btn_SoNoKH_Click(object sender, RoutedEventArgs e)
    {
        DatLoaiSoNo("KH");
        NapDanhSachChonDoiTuongSoNo();
        await TaiSoCongNoAsync();
    }

    private async void btn_SoNoNCC_Click(object sender, RoutedEventArgs e)
    {
        DatLoaiSoNo("NCC");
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

    private void DatePicker_SoNo_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is DatePicker dp && dp.IsKeyboardFocusWithin)
            DatConTroCuoiDatePicker(dp);

        if (!IsLoaded || _dangCapNhatNgaySoNo) return;
        _soNoDateDebounce.Stop();
        _soNoDateDebounce.Start();
    }

    private async void btn_XoaNgaySoNo_Click(object sender, RoutedEventArgs e)
    {
        _soNoDateDebounce.Stop();
        _dangCapNhatNgaySoNo = true;
        try
        {
            dp_SoNoTu.SelectedDate = null;
            dp_SoNoDen.SelectedDate = null;
        }
        finally
        {
            _dangCapNhatNgaySoNo = false;
        }

        await TaiSoCongNoAsync();
    }

    private void txt_TimSoCongNo_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimSoCongNo.Visibility = string.IsNullOrEmpty(txt_TimSoCongNo.Text) ? Visibility.Visible : Visibility.Collapsed;
        ApDungLocSoCongNo();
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
            sb.AppendLine("Thời gian,Loại đối tượng,Tên đối tượng,Nghiệp vụ,Số chứng từ,Dư nợ trước (VNĐ),Phát sinh tăng (VNĐ),Phát sinh giảm (VNĐ),Dư nợ sau (VNĐ),Người thực hiện,Ghi chú");
            foreach (SoCongNoDto r in dsXuat)
            {
                string loaiDt = r.MaKH.HasValue ? "Khách hàng" : "Nhà cung cấp";
                sb.AppendLine(string.Join(",",
                    Csv(r.NgayGhiNhan.ToString("dd/MM/yyyy HH:mm")),
                    Csv(loaiDt),
                    Csv(r.TenDoiTuong ?? string.Empty),
                    Csv(SoCongNoRowVM.DichLoaiGiaoDich(r.LoaiGiaoDich)),
                    Csv(r.SoChungTu),
                    r.DuNoTruoc.ToString(CultureInfo.InvariantCulture),
                    r.PhatSinhTang.ToString(CultureInfo.InvariantCulture),
                    r.PhatSinhGiam.ToString(CultureInfo.InvariantCulture),
                    r.DuNoSau.ToString(CultureInfo.InvariantCulture),
                    Csv(r.TenNguoiThucHien ?? $"NV #{r.NguoiThucHien}"),
                    Csv(r.GhiChu ?? string.Empty)));
            }

            decimal tongTang = dsXuat.Sum(x => x.PhatSinhTang);
            decimal tongGiam = dsXuat.Sum(x => x.PhatSinhGiam);
            sb.AppendLine(string.Join(",",
                Csv("TỔNG CỘNG"),
                Csv(string.Empty),
                Csv($"{dsXuat.Count} bút toán"),
                Csv(string.Empty),
                Csv(string.Empty),
                string.Empty,
                tongTang.ToString(CultureInfo.InvariantCulture),
                tongGiam.ToString(CultureInfo.InvariantCulture),
                string.Empty,
                Csv(string.Empty),
                Csv(string.Empty)));

            File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(true));
            MessageBox.Show($"Đã xuất {dsXuat.Count} dòng đối soát công nợ tới:\n{sfd.FileName}", "Xuất tệp thành công", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Lỗi xuất tệp CSV", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // --- Tab Switch & Refresh ---

    private async void tab_CongNo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || _dangChuyenTabTuCode || _dangTaiDuLieu || !ReferenceEquals(e.Source, tab_CongNo)) return;
        await TaiDuLieuTabHienTaiAsync(force: false);
    }

    private async void btn_LamMoiGachNo_Click(object sender, RoutedEventArgs e) => await TaiDuLieuTabHienTaiAsync(force: true);
    private async void btn_LamMoiSoQuy_Click(object sender, RoutedEventArgs e) => await TaiSoQuyAsync();
    private async void btn_TaiVietQR_Click(object sender, RoutedEventArgs e) => await TaiVietQRAsync();

    // --- Dialog & Helpers ---

    private string? HoiLyDoHuy(string tieuDe)
    {
        TextBox txt = new() { Style = (Style)FindResource("CleanFormTextBoxStyle"), MaxLength = 250 };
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

        Button btnOk = new() { Content = "Xác nhận hủy", Style = (Style)FindResource("CleanDangerButtonStyle"), IsDefault = true };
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
                new TextBlock { Text = tieuDe, FontWeight = FontWeights.Bold, FontSize = 15, Foreground = DarkTextBrush, Margin = new Thickness(0, 0, 0, 6) },
                new TextBlock { Text = "Nhập lý do hủy chứng từ (bắt buộc lưu vết kiểm toán):", FontSize = 12.5, Foreground = MutedTextBrush, Margin = new Thickness(0, 0, 0, 8) },
                txt,
                btnPanel
            }
        };
        dlg.Loaded += (_, _) => txt.Focus();

        return dlg.ShowDialog() == true ? ketQua : null;
    }

    private static bool TryParseSoTien(string? text, out decimal value)
    {
        string clean = (text ?? string.Empty)
            .Replace(",", "")
            .Replace(".", "")
            .Replace(" ", "")
            .Replace("đ", "")
            .Replace("VNĐ", "", StringComparison.OrdinalIgnoreCase)
            .Replace("VND", "", StringComparison.OrdinalIgnoreCase);
        return decimal.TryParse(clean, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
    }

    private static string Csv(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
}
