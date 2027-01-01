using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using GUI.BLL;
using GUI.DTO;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class winHoaDonThanhToan : Window
{
    private readonly ChungTuGanNhatDTO _chungTu;
    private bool _cheDoXacNhan;
    private readonly bool _choPhepChonPhuongThuc;
    private bool _laChuyenKhoan;
    private bool _laGhiNo;
    private readonly Func<Task<string>>? _onXacNhanLuuAsync;
    private bool _dangLuu;
    private bool _dangKhoiTao = true;

    public bool DaLuuThanhCong { get; private set; }
    public string HinhThucTTChon { get; private set; } = PaymentMethods.TienMat;

    public winHoaDonThanhToan(
        ChungTuGanNhatDTO chungTu,
        bool cheDoXacNhan,
        Func<Task<string>>? onXacNhanLuuAsync = null,
        bool choPhepChonPhuongThuc = false)
    {
        InitializeComponent();

        _chungTu = chungTu;
        _cheDoXacNhan = cheDoXacNhan;
        _choPhepChonPhuongThuc = choPhepChonPhuongThuc && cheDoXacNhan;
        _onXacNhanLuuAsync = onXacNhanLuuAsync;

        DongBoCoPhuongThucTuChungTu();
        if (_choPhepChonPhuongThuc)
        {
            pnl_ChonPhuongThucTT.Visibility = Visibility.Visible;
            rb_TienMat.IsChecked = !_laChuyenKhoan && !_laGhiNo;
            rb_ChuyenKhoan.IsChecked = _laChuyenKhoan;
            rb_GhiNo.IsChecked = _laGhiNo;
        }

        _dangKhoiTao = false;
        NapThongTinHoaDon();
        CapNhatTrangThaiMaHoaDonVaQr();
        PreviewKeyDown += WinHoaDonThanhToan_PreviewKeyDown;
    }

    private void DongBoCoPhuongThucTuChungTu()
    {
        _laChuyenKhoan = _chungTu.PhuongThucTT.Contains("Chuyển khoản", StringComparison.OrdinalIgnoreCase)
            || _chungTu.PhuongThucTT.Contains("VietQR", StringComparison.OrdinalIgnoreCase);
        _laGhiNo = _chungTu.PhuongThucTT.Contains("Ghi nợ", StringComparison.OrdinalIgnoreCase);
        HinhThucTTChon = _laChuyenKhoan
            ? PaymentMethods.VietQR
            : (_laGhiNo ? PaymentMethods.GhiNo : PaymentMethods.TienMat);
    }

    private void rb_PhuongThucTT_Checked(object sender, RoutedEventArgs e)
    {
        if (_dangKhoiTao || !_choPhepChonPhuongThuc || !_cheDoXacNhan) return;

        if (rb_ChuyenKhoan.IsChecked == true)
        {
            _laChuyenKhoan = true;
            _laGhiNo = false;
            HinhThucTTChon = PaymentMethods.VietQR;
            _chungTu.PhuongThucTT = "Chuyển khoản";
            _chungTu.TrangThai = "Hoàn tất (thanh toán 100%)";
            _chungTu.TienKhachDua = _chungTu.TongTien;
            _chungTu.TienThua = 0m;
        }
        else if (rb_GhiNo.IsChecked == true)
        {
            _laChuyenKhoan = false;
            _laGhiNo = true;
            HinhThucTTChon = PaymentMethods.GhiNo;
            _chungTu.PhuongThucTT = "Ghi nợ (Giao ngay tại quầy)";
            _chungTu.TrangThai = "Hoàn tất (Ghi nợ)";
            _chungTu.TienKhachDua = 0m;
            _chungTu.TienThua = 0m;
        }
        else
        {
            _laChuyenKhoan = false;
            _laGhiNo = false;
            HinhThucTTChon = PaymentMethods.TienMat;
            _chungTu.PhuongThucTT = "Tiền mặt";
            _chungTu.TrangThai = "Hoàn tất (thanh toán 100%)";
            if (_chungTu.TienKhachDua <= 0m)
                _chungTu.TienKhachDua = _chungTu.TongTien;
        }

        CapNhatHienThiPhuongThuc();
        CapNhatTrangThaiMaHoaDonVaQr();
    }

    private void WinHoaDonThanhToan_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (!_dangLuu)
            {
                DialogResult = DaLuuThanhCong;
                e.Handled = true;
            }
        }
        else if (e.Key == Key.Enter && _cheDoXacNhan && !_dangLuu)
        {
            if (Keyboard.FocusedElement != btn_HuyBo && Keyboard.FocusedElement != btn_InChungTu)
            {
                btn_XacNhanThanhToan_Click(btn_XacNhanThanhToan, new RoutedEventArgs());
                e.Handled = true;
            }
        }
    }

    private bool LaMaChoLuu =>
        string.IsNullOrWhiteSpace(_chungTu.MaChungTu)
        || string.Equals(_chungTu.MaChungTu, "HD-CHO-LUU", StringComparison.OrdinalIgnoreCase);

    private void NapThongTinHoaDon()
    {
        CauHinhHeThongDTO cfg = CauHinhHeThongBLL.HienTai;
        pnl_PhieuIn.Width = cfg.KhoGiayIn switch
        {
            "K58" => 296,
            "A5" => 440,
            _ => 360
        };

        lbl_TenCuaHang.Text = cfg.TenCuaHang.ToUpperInvariant();
        lbl_CauChaoCuoi.Text = string.IsNullOrWhiteSpace(cfg.CauChaoCuoiHoaDon)
            ? "Cảm ơn quý khách! Hẹn gặp lại."
            : cfg.CauChaoCuoiHoaDon;
        lbl_LoaiChungTu.Text = _chungTu.LoaiChungTu.ToUpperInvariant();
        lbl_ThoiGianKhach.Text = $"{_chungTu.ThoiGian:dd/MM/yyyy HH:mm:ss} • {_chungTu.KhachHang}";
        lbl_TrangThaiChungTu.Text = _chungTu.TrangThai;

        ic_ChiTietIn.ItemsSource = _chungTu.DanhSachDong;
        lbl_TongThanhToan.Text = $"{_chungTu.TongTien:N0} VNĐ";

        string maSoThue = string.IsNullOrWhiteSpace(_chungTu.MaSoThue)
            ? VietQRBLL.MaSoThueMacDinh
            : _chungTu.MaSoThue;
        lbl_MaSoThue.Text = $"Mã số thuế: {maSoThue}";

        if (!string.IsNullOrWhiteSpace(_chungTu.GhiChu))
        {
            lbl_GhiChuPhieu.Text = $"Ghi chú: {_chungTu.GhiChu}";
            lbl_GhiChuPhieu.Visibility = Visibility.Visible;
        }

        CapNhatHienThiPhuongThuc();
    }

    private void CapNhatHienThiPhuongThuc()
    {
        CauHinhHeThongDTO cfg = CauHinhHeThongBLL.HienTai;
        lbl_TrangThaiChungTu.Text = _chungTu.TrangThai;

        bool mienThanhToan = _chungTu.TongTien == 0m;
        bool laDonXuatGiao = _chungTu.MaChungTu.StartsWith("HBS", StringComparison.OrdinalIgnoreCase)
            || _chungTu.TrangThai.Contains("Đang giao", StringComparison.OrdinalIgnoreCase)
            || _chungTu.PhuongThucTT.Contains("Xuất đi giao", StringComparison.OrdinalIgnoreCase);
        bool laTienMat = !mienThanhToan && !_laChuyenKhoan && !_laGhiNo && !laDonXuatGiao;
        bool hienVietQr = !mienThanhToan && (_laChuyenKhoan || (laDonXuatGiao && cfg.InKemMaVietQR));

        lbl_PhuongThuc.Text = mienThanhToan
            ? "Miễn thanh toán"
            : (laTienMat
                ? "Thanh toán bằng tiền mặt"
                : (_laChuyenKhoan
                    ? "Thanh toán chuyển khoản (VietQR)"
                    : _chungTu.PhuongThucTT));

        string noiDungCK = VietQRBLL.TaoNoiDungChuyenKhoan(_chungTu.MaChungTu);
        lbl_MaSoHoaDon.Text = _chungTu.MaChungTu;
        lbl_NoiDungCKQr.Text = noiDungCK;
        bd_DuongKeVietQr.Visibility = hienVietQr && !LaMaChoLuu ? Visibility.Visible : Visibility.Collapsed;
        pnl_KhoiVietQr.Visibility = hienVietQr && !LaMaChoLuu ? Visibility.Visible : Visibility.Collapsed;
        Title = hienVietQr ? "Hóa đơn thanh toán & mã QR" : "Hóa đơn thanh toán";
        if (hienVietQr && !LaMaChoLuu)
            TaoMaQRThanhToan(noiDungCK);

        if (mienThanhToan || _laGhiNo || laDonXuatGiao)
        {
            pnl_TienMat.Visibility = Visibility.Collapsed;
            pnl_ChuyenKhoan.Visibility = Visibility.Collapsed;
        }
        else if (_laChuyenKhoan)
        {
            pnl_TienMat.Visibility = Visibility.Collapsed;
            pnl_ChuyenKhoan.Visibility = Visibility.Visible;
            lbl_TenNganHang.Text = VietQRBLL.TenNganHangMacDinh;
            lbl_SoTaiKhoan.Text = $"{VietQRBLL.SoTaiKhoanMacDinh} - {VietQRBLL.ChuTaiKhoanMacDinh}";
        }
        else
        {
            pnl_TienMat.Visibility = Visibility.Visible;
            pnl_ChuyenKhoan.Visibility = Visibility.Collapsed;

            decimal tienKhachDua = _chungTu.TienKhachDua > 0 ? _chungTu.TienKhachDua : _chungTu.TongTien;
            txt_TienKhachDua.Text = $"{tienKhachDua:N0}";
            txt_TienKhachDua.IsReadOnly = !_cheDoXacNhan;
            txt_TienKhachDua.BorderThickness = _cheDoXacNhan ? new Thickness(0, 0, 0, 1) : new Thickness(0);

            CapNhatTienThua(tienKhachDua);
        }

        CapNhatNutDieuKhien(laDonXuatGiao);
    }

    private void CapNhatNutDieuKhien(bool laDonXuatGiao)
    {
        if (_cheDoXacNhan)
        {
            btn_HuyBo.Visibility = Visibility.Visible;
            btn_XacNhanThanhToan.Visibility = Visibility.Visible;
            btn_Dong.Visibility = Visibility.Collapsed;
            btn_XacNhanThanhToan.Content = "Lưu và tạo hoá đơn";
        }
        else
        {
            btn_HuyBo.Visibility = Visibility.Collapsed;
            btn_XacNhanThanhToan.Visibility = Visibility.Collapsed;
            btn_Dong.Visibility = Visibility.Visible;
            btn_Dong.Content = DaLuuThanhCong ? "Hoàn tất & Đóng" : "Đóng";
        }
    }

    private void CapNhatTrangThaiMaHoaDonVaQr()
    {
        CauHinhHeThongDTO cfg = CauHinhHeThongBLL.HienTai;
        bool choLuu = LaMaChoLuu;

        if (choLuu)
        {
            lbl_KhSoHoaDon.Text = "KH - Số HĐ: (Tự sinh khi lưu hóa đơn)";
            lbl_NoiDungCK.Text = "(Tự sinh theo số hóa đơn thật)";
            pnl_KhoiVietQr.Visibility = Visibility.Collapsed;
            btn_InChungTu.IsEnabled = false;
            btn_InChungTu.ToolTip = "Hãy nhấn lưu hóa đơn trước để cấp số hóa đơn thật và mã QR chuyển khoản.";
            return;
        }

        string noiDungCK = VietQRBLL.TaoNoiDungChuyenKhoan(_chungTu.MaChungTu);
        lbl_KhSoHoaDon.Text = $"KH - Số HĐ: {_chungTu.MaChungTu}";
        lbl_MaSoHoaDon.Text = _chungTu.MaChungTu;
        lbl_NoiDungCKQr.Text = noiDungCK;
        lbl_NoiDungCK.Text = noiDungCK;
        btn_InChungTu.IsEnabled = true;
        btn_InChungTu.ToolTip = "In chứng từ";

        bool mienThanhToan = _chungTu.TongTien == 0m;
        bool hienQr = !mienThanhToan && (_laChuyenKhoan || (cfg.InKemMaVietQR && _chungTu.TrangThai.Contains("Đang giao", StringComparison.OrdinalIgnoreCase)));
        bd_DuongKeVietQr.Visibility = hienQr ? Visibility.Visible : Visibility.Collapsed;
        pnl_KhoiVietQr.Visibility = hienQr ? Visibility.Visible : Visibility.Collapsed;
        Title = hienQr ? "Hóa đơn thanh toán & mã QR" : "Hóa đơn thanh toán";
        if (hienQr)
        {
            TaoMaQRThanhToan(noiDungCK);
        }
    }

    private void TaoMaQRThanhToan(string noiDungCK)
    {
        string chuoiVietQR = VietQRBLL.TaoChuoiVietQR(
            VietQRBLL.MaNganHangMacDinh,
            VietQRBLL.SoTaiKhoanMacDinh,
            _chungTu.TongTien,
            noiDungCK);

        img_QrThanhToan.Source = TaoBitmapTuPng(VietQRBLL.TaoAnhQRPngBytes(chuoiVietQR, 10));
    }

    private static BitmapImage TaoBitmapTuPng(byte[] pngBytes)
    {
        BitmapImage bitmap = new();
        using MemoryStream ms = new(pngBytes);
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = ms;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    private void txt_TienKhachDua_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_cheDoXacNhan || _laChuyenKhoan || _laGhiNo)
        {
            return;
        }

        string chiSo = new(txt_TienKhachDua.Text.Where(char.IsDigit).ToArray());
        decimal tienKhachDua = decimal.TryParse(chiSo, NumberStyles.Integer, CultureInfo.InvariantCulture, out decimal parsed)
            ? parsed
            : 0m;

        CapNhatTienThua(tienKhachDua);
    }

    private void CapNhatTienThua(decimal tienKhachDua)
    {
        decimal tienThua = Math.Max(0m, tienKhachDua - _chungTu.TongTien);
        _chungTu.TienKhachDua = tienKhachDua;
        _chungTu.TienThua = tienThua;
        lbl_TienThua.Text = $"{tienThua:N0} VNĐ";
    }

    private void btn_InChungTu_Click(object sender, RoutedEventArgs e)
    {
        if (LaMaChoLuu)
        {
            MessageBox.Show("Vui lòng lưu hóa đơn để nhận số chứng từ thật trước khi in.", "Chưa lưu hóa đơn", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        PrintDialog printDialog = new();
        if (printDialog.ShowDialog() == true)
        {
            printDialog.PrintVisual(pnl_PhieuIn, _chungTu.MaChungTu);
        }
    }

    private async void btn_XacNhanThanhToan_Click(object sender, RoutedEventArgs e)
    {
        if (_dangLuu) return;

        if (_cheDoXacNhan && pnl_TienMat.Visibility == Visibility.Visible && _chungTu.TienKhachDua < _chungTu.TongTien)
        {
            decimal thieu = _chungTu.TongTien - _chungTu.TienKhachDua;
            MessageBox.Show(
                $"Tiền khách đưa ({_chungTu.TienKhachDua:N0} VNĐ) còn thiếu {thieu:N0} VNĐ so với tổng thanh toán ({_chungTu.TongTien:N0} VNĐ)!",
                "Chưa đủ tiền thanh toán",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            txt_TienKhachDua.Focus();
            txt_TienKhachDua.SelectAll();
            return;
        }

        if (_onXacNhanLuuAsync is null)
        {
            DialogResult = true;
            return;
        }

        _dangLuu = true;
        pnl_ChonPhuongThucTT.IsEnabled = false;
        btn_XacNhanThanhToan.IsEnabled = false;
        btn_HuyBo.IsEnabled = false;
        btn_XacNhanThanhToan.Content = "Đang lưu hóa đơn...";
        try
        {
            string soHoaDonThat = await _onXacNhanLuuAsync();
            _chungTu.MaChungTu = soHoaDonThat;
            DaLuuThanhCong = true;
            _cheDoXacNhan = false;
            pnl_ChonPhuongThucTT.Visibility = Visibility.Collapsed;
            txt_TienKhachDua.IsReadOnly = true;
            txt_TienKhachDua.BorderThickness = new Thickness(0);

            lbl_TrangThaiChungTu.Text = $"Đã lưu thành công • {soHoaDonThat}";
            CapNhatTrangThaiMaHoaDonVaQr();
            CapNhatNutDieuKhien(laDonXuatGiao: false);
            btn_Dong.Focus();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lập hóa đơn", MessageBoxButton.OK, MessageBoxImage.Error);
            pnl_ChonPhuongThucTT.IsEnabled = true;
            btn_XacNhanThanhToan.IsEnabled = true;
            btn_HuyBo.IsEnabled = true;
            CapNhatNutDieuKhien(laDonXuatGiao: _chungTu.TrangThai.Contains("Đang giao", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            _dangLuu = false;
        }
    }

    private void btn_HuyBo_Click(object sender, RoutedEventArgs e)
    {
        if (!_dangLuu)
            DialogResult = false;
    }

    private void btn_Dong_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = DaLuuThanhCong;
    }
}
