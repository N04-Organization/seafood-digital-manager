using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using GUI.BLL;
using GUI.DTO;

namespace GUI.Views;

public partial class winHoaDonThanhToan : Window
{
    private readonly ChungTuGanNhatDTO _chungTu;
    private readonly bool _cheDoXacNhan;
    private readonly bool _laChuyenKhoan;

    public winHoaDonThanhToan(ChungTuGanNhatDTO chungTu, bool cheDoXacNhan)
    {
        InitializeComponent();

        _chungTu = chungTu;
        _cheDoXacNhan = cheDoXacNhan;
        _laChuyenKhoan = chungTu.PhuongThucTT.Contains("VietQR", StringComparison.OrdinalIgnoreCase);

        NapThongTinHoaDon();
        PreviewKeyDown += WinHoaDonThanhToan_PreviewKeyDown;
    }

    private void WinHoaDonThanhToan_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && _cheDoXacNhan)
        {
            if (Keyboard.FocusedElement != btn_HuyBo && Keyboard.FocusedElement != btn_InChungTu)
            {
                btn_XacNhanThanhToan_Click(btn_XacNhanThanhToan, new RoutedEventArgs());
                e.Handled = true;
            }
        }
    }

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

        decimal tongGiam = _chungTu.DanhSachDong.Count > 0
            ? _chungTu.DanhSachDong.Sum(d => d.TienGiamGia)
            : _chungTu.TongGiamGia;

        if (tongGiam > 0m)
        {
            List<decimal> mucGiam = _chungTu.DanhSachDong
                .Select(d => d.PhanTramGiamGia)
                .Distinct()
                .ToList();
            bool dongMucGiam = mucGiam.Count == 1 && mucGiam[0] > 0m;
            lbl_NhanGiamGiaIn.Text = dongMucGiam ? $"Giảm giá ({mucGiam[0]:0.##}%):" : "Giảm giá:";
            lbl_TongGiamGiaIn.Text = $"-{tongGiam:N0} VNĐ";
            pnl_DongGiamGiaIn.Visibility = Visibility.Visible;
        }
        else
        {
            pnl_DongGiamGiaIn.Visibility = Visibility.Collapsed;
        }

        lbl_TongThanhToan.Text = $"{_chungTu.TongTien:N0} VNĐ";

        string maSoThue = string.IsNullOrWhiteSpace(_chungTu.MaSoThue)
            ? VietQRBLL.MaSoThueMacDinh
            : _chungTu.MaSoThue;
        lbl_MaSoThue.Text = $"Mã số thuế: {maSoThue}";
        lbl_KhSoHoaDon.Text = $"KH - Số HĐ: {_chungTu.MaChungTu}";

        if (!string.IsNullOrWhiteSpace(_chungTu.GhiChu))
        {
            lbl_GhiChuPhieu.Text = $"Ghi chú: {_chungTu.GhiChu}";
            lbl_GhiChuPhieu.Visibility = Visibility.Visible;
        }

        bool mienThanhToan = _chungTu.TongTien == 0m;
        bool laDonXuatGiao = _chungTu.MaChungTu.StartsWith("HBS", StringComparison.OrdinalIgnoreCase)
            || _chungTu.TrangThai.Contains("Đang giao", StringComparison.OrdinalIgnoreCase)
            || _chungTu.PhuongThucTT.Contains("Ghi nợ", StringComparison.OrdinalIgnoreCase)
            || _chungTu.PhuongThucTT.Contains("Xuất đi giao", StringComparison.OrdinalIgnoreCase);
        bool laTienMat = !mienThanhToan && !_laChuyenKhoan && !laDonXuatGiao;
        bool hienVietQr = !mienThanhToan && (_laChuyenKhoan || (laDonXuatGiao && cfg.InKemMaVietQR));

        lbl_PhuongThuc.Text = mienThanhToan
            ? "Miễn thanh toán (Giảm 100%)"
            : (laTienMat
                ? "Thanh toán bằng tiền mặt"
                : (_laChuyenKhoan
                    ? "Thanh toán chuyển khoản (VietQR)"
                    : _chungTu.PhuongThucTT));

        string noiDungCK = VietQRBLL.TaoNoiDungChuyenKhoan(_chungTu.MaChungTu);
        lbl_MaSoHoaDon.Text = _chungTu.MaChungTu;
        lbl_NoiDungCKQr.Text = noiDungCK;
        bd_DuongKeVietQr.Visibility = hienVietQr ? Visibility.Visible : Visibility.Collapsed;
        pnl_KhoiVietQr.Visibility = hienVietQr ? Visibility.Visible : Visibility.Collapsed;
        Title = hienVietQr ? "Hóa đơn thanh toán & mã QR" : "Hóa đơn thanh toán";
        if (hienVietQr)
            TaoMaQRThanhToan();

        if (mienThanhToan)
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
            lbl_NoiDungCK.Text = noiDungCK;
        }
        else if (laDonXuatGiao)
        {
            pnl_TienMat.Visibility = Visibility.Collapsed;
            pnl_ChuyenKhoan.Visibility = Visibility.Collapsed;
        }
        else
        {
            pnl_TienMat.Visibility = Visibility.Visible;
            pnl_ChuyenKhoan.Visibility = Visibility.Collapsed;

            decimal tienKhachDua = _chungTu.TienKhachDua > 0 ? _chungTu.TienKhachDua : _chungTu.TongTien;
            txt_TienKhachDua.Text = $"{tienKhachDua:N0}";
            txt_TienKhachDua.IsReadOnly = !_cheDoXacNhan;
            if (!_cheDoXacNhan)
            {
                txt_TienKhachDua.BorderThickness = new Thickness(0);
            }

            CapNhatTienThua(tienKhachDua);
        }

        if (_cheDoXacNhan)
        {
            btn_HuyBo.Visibility = Visibility.Visible;
            btn_XacNhanThanhToan.Visibility = Visibility.Visible;
            btn_Dong.Visibility = Visibility.Collapsed;

            btn_XacNhanThanhToan.Content = mienThanhToan
                ? "Xác nhận hoàn tất"
                : (laDonXuatGiao
                    ? "Xác nhận xuất giao"
                    : (_laChuyenKhoan
                        ? "Xác nhận đã nhận tiền"
                        : "Hoàn tất thanh toán"));
        }
        else
        {
            btn_HuyBo.Visibility = Visibility.Collapsed;
            btn_XacNhanThanhToan.Visibility = Visibility.Collapsed;
            btn_Dong.Visibility = Visibility.Visible;
        }
    }

    private void TaoMaQRThanhToan()
    {
        string noiDungCK = VietQRBLL.TaoNoiDungChuyenKhoan(_chungTu.MaChungTu);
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
        if (!_cheDoXacNhan || _laChuyenKhoan)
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
        PrintDialog printDialog = new();
        if (printDialog.ShowDialog() == true)
        {
            printDialog.PrintVisual(pnl_PhieuIn, _chungTu.MaChungTu);
        }
    }

    private void btn_XacNhanThanhToan_Click(object sender, RoutedEventArgs e)
    {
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

        DialogResult = true;
    }

    private void btn_HuyBo_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void btn_Dong_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
