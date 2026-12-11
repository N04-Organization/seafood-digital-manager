using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GUI.BLL;
using GUI.Services;
using Microsoft.Win32;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class ucBaoCao : UserControl
{
    private List<BaoCaoPnLNgayDto> _dsPnL = new();
    private List<LoiNhuanGopHoaDonDto> _dsLaiHD = new();
    private List<TopMatHangBanChayDto> _dsTopSP = new();
    private bool _daNapLanDau;

    public ucBaoCao()
    {
        InitializeComponent();
        dp_TuNgay.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        dp_DenNgay.SelectedDate = DateTime.Today;
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        if (!_daNapLanDau)
        {
            _daNapLanDau = true;
            await TaiToanBoBaoCaoAsync();
        }
    }

    private async Task TaiToanBoBaoCaoAsync()
    {
        if (!SessionContext.IsAuthenticated || !SessionContext.IsOwner) return;

        DateTime? tu = dp_TuNgay.SelectedDate;
        DateTime? den = dp_DenNgay.SelectedDate;

        try
        {
            Task<List<BaoCaoPnLNgayDto>> tPnL = ApiClient.Instance.GetDailyPnLAsync(tu, den);
            Task<List<LoiNhuanGopHoaDonDto>> tLaiHD = ApiClient.Instance.GetGrossProfitAsync(tu, den);
            Task<List<TopMatHangBanChayDto>> tTop = ApiClient.Instance.GetTopProductsReportAsync(tu, den, 25);
            Task<List<KiemToanSoDuDto>> tAudit = ApiClient.Instance.GetBalanceAuditAsync();

            await Task.WhenAll(tPnL, tLaiHD, tTop, tAudit);

            _dsPnL = tPnL.Result;
            _dsLaiHD = tLaiHD.Result;
            _dsTopSP = tTop.Result;

            CapNhatTabPnL();
            LocVaHienThiLaiHoaDon();
            CapNhatTabTopVaTonKho();
            CapNhatTabKiemToan(tAudit.Result);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể tải dữ liệu báo cáo", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CapNhatTabPnL()
    {
        decimal tongDT = _dsPnL.Sum(x => x.DoanhThuThuan);
        decimal tongGV = _dsPnL.Sum(x => x.GiaVonHangBan);
        decimal tongTHHoan = _dsPnL.Sum(x => x.ThietHaiHangHoan);
        decimal tongTHBe = _dsPnL.Sum(x => x.ThietHaiDieuChinhBe);
        decimal tongLN = _dsPnL.Sum(x => x.LoiNhuanGopThuan);
        decimal bienLai = tongDT > 0m ? Math.Round(tongLN / tongDT * 100m, 1) : 0m;

        lbl_KpiDoanhThu.Text = $"{tongDT:N0} đ";
        lbl_KpiSoHoaDon.Text = $"{_dsLaiHD.Count} hóa đơn hoàn tất trong kỳ";
        lbl_KpiGiaVon.Text = $"{tongGV:N0} đ";
        lbl_KpiThietHai.Text = $"{(tongTHHoan + tongTHBe):N0} đ";
        lbl_KpiChiTietThietHai.Text = $"Hoàn: {tongTHHoan:N0} đ • Bể: {tongTHBe:N0} đ";
        lbl_KpiLoiNhuan.Text = $"{tongLN:N0} đ";
        lbl_KpiBienLai.Text = $"Biên lợi nhuận gộp: {bienLai:0.0}%";

        dg_PnLNgay.ItemsSource = _dsPnL.Select(x => new PnLRowVM(x)).ToList();

        decimal maxVal = Math.Max(1m, _dsPnL.Select(x => Math.Max(x.DoanhThuThuan, Math.Abs(x.LoiNhuanGopThuan))).DefaultIfEmpty(1m).Max());
        const double maxBarWidth = 280d;

        ic_BieuDoPnL.ItemsSource = _dsPnL
            .Take(15)
            .Select(x => new PnLChartBarVM
            {
                NgayHienThi = x.Ngay.ToString("dd/MM/yyyy"),
                TomTatHienThi = $"DT: {x.DoanhThuThuan:N0} đ  |  Lãi: {x.LoiNhuanGopThuan:N0} đ",
                RongDoanhThu = x.DoanhThuThuan <= 0m ? 0d : Math.Max(8d, (double)(x.DoanhThuThuan / maxVal) * maxBarWidth),
                RongLoiNhuan = x.LoiNhuanGopThuan == 0m ? 0d : Math.Max(6d, (double)(Math.Abs(x.LoiNhuanGopThuan) / maxVal) * maxBarWidth),
                MauThanhLai = x.LoiNhuanGopThuan >= 0m ? "#10B981" : "#EF4444"
            })
            .ToList();
    }

    private void LocVaHienThiLaiHoaDon()
    {
        string kw = (txt_TimLaiHD.Text ?? string.Empty).Trim();
        string loai = (cbo_LocLoaiDonLai.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? string.Empty;

        IEnumerable<LoiNhuanGopHoaDonDto> q = _dsLaiHD;
        if (!string.IsNullOrEmpty(loai))
        {
            q = q.Where(x => string.Equals(x.LoaiDon, loai, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrEmpty(kw))
        {
            q = q.Where(x =>
                x.SoHoaDon.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || x.TenKH.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        List<LaiHoaDonRowVM> rows = q.Select(x => new LaiHoaDonRowVM(x)).ToList();
        dg_LaiHoaDon.ItemsSource = rows;
        lbl_TongLaiHoaDon.Text = $"Tổng lãi gộp ({rows.Count} đơn): {rows.Sum(x => x.LoiNhuanGopHoaDon):N0} đ";
    }

    private void CapNhatTabTopVaTonKho()
    {
        dg_TopSanPham.ItemsSource = _dsTopSP
            .Select((x, idx) => new TopSanPhamRowVM(idx + 1, x))
            .ToList();

        List<TonTheoNhomRowVM> tonNhom = KhoDuLieuChung.DsNhomHang
            .Select(nh =>
            {
                var items = KhoDuLieuChung.DsMatHang.Where(m => m.MaNhomId == nh.MaNhomId && m.DangKinhDoanh).ToList();
                return new TonTheoNhomRowVM
                {
                    TenNhom = nh.TenNhom,
                    SoSKU = items.Count,
                    TongKgTon = items.Sum(m => m.SoLuongTon),
                    GiaTriVon = items.Sum(m => Math.Round(m.SoLuongTon * m.GiaVonBinhQuan, 0)),
                    GiaTriBanSi = items.Sum(m => Math.Round(m.SoLuongTon * m.GiaBanSi, 0)),
                    SoSapHet = items.Count(m => m.NguongTonToiThieu > 0m && m.SoLuongTon <= m.NguongTonToiThieu)
                };
            })
            .OrderByDescending(x => x.GiaTriVon)
            .ToList();

        dg_TonTheoNhom.ItemsSource = tonNhom;
        decimal tongVonKho = tonNhom.Sum(x => x.GiaTriVon);
        decimal tongKgKho = tonNhom.Sum(x => x.TongKgTon);
        lbl_TongGiaTriTonKho.Text = $"Tổng tồn bể: {tongKgKho:N2} kg  •  Định giá vốn: {tongVonKho:N0} đ";
    }

    private void CapNhatTabKiemToan(List<KiemToanSoDuDto> ketQua)
    {
        dg_KiemToan.ItemsSource = ketQua;

        if (ketQua.Count == 0)
        {
            bd_KetQuaKiemToan.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F0FDF4"));
            bd_KetQuaKiemToan.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#86EFAC"));
            lbl_TieuDeKiemToan.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#15803D"));
            lbl_MoTaKiemToan.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#166534"));
            lbl_TieuDeKiemToan.Text = "✓ Toàn vẹn 100% — Không phát hiện sai lệch số dư hay đứt gãy sổ cái";
            lbl_MoTaKiemToan.Text = $"Đã đối chiếu tự động lúc {DateTime.Now:HH:mm:ss dd/MM/yyyy} giữa MatHang ↔ TheKho và KhachHang / NhaCungCap ↔ SoCongNo.";
        }
        else
        {
            bd_KetQuaKiemToan.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FEF2F2"));
            bd_KetQuaKiemToan.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FCA5A5"));
            lbl_TieuDeKiemToan.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#DC2626"));
            lbl_MoTaKiemToan.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#991B1B"));
            lbl_TieuDeKiemToan.Text = $"⚠ Phát hiện {ketQua.Count} điểm bất thường cần kiểm tra!";
            lbl_MoTaKiemToan.Text = "Chi tiết sai lệch giữa số dư bảng chính và sổ cái bất biến được liệt kê trong bảng bên dưới.";
        }
    }

    private async void btn_TaiBaoCao_Click(object sender, RoutedEventArgs e) => await TaiToanBoBaoCaoAsync();

    private async void btn_ChayKiemToan_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            List<KiemToanSoDuDto> audit = await ApiClient.Instance.GetBalanceAuditAsync();
            CapNhatTabKiemToan(audit);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Lỗi chạy kiểm toán", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void btn_KyHomNay_Click(object sender, RoutedEventArgs e)
    {
        dp_TuNgay.SelectedDate = DateTime.Today;
        dp_DenNgay.SelectedDate = DateTime.Today;
        await TaiToanBoBaoCaoAsync();
    }

    private async void btn_Ky7Ngay_Click(object sender, RoutedEventArgs e)
    {
        dp_TuNgay.SelectedDate = DateTime.Today.AddDays(-6);
        dp_DenNgay.SelectedDate = DateTime.Today;
        await TaiToanBoBaoCaoAsync();
    }

    private async void btn_KyThangNay_Click(object sender, RoutedEventArgs e)
    {
        dp_TuNgay.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        dp_DenNgay.SelectedDate = DateTime.Today;
        await TaiToanBoBaoCaoAsync();
    }

    private async void btn_KyTatCa_Click(object sender, RoutedEventArgs e)
    {
        dp_TuNgay.SelectedDate = null;
        dp_DenNgay.SelectedDate = null;
        await TaiToanBoBaoCaoAsync();
    }

    private void txt_TimLaiHD_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimLaiHD.Visibility = string.IsNullOrEmpty(txt_TimLaiHD.Text) ? Visibility.Visible : Visibility.Collapsed;
        LocVaHienThiLaiHoaDon();
    }

    private void cbo_LocLoaiDonLai_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) LocVaHienThiLaiHoaDon();
    }

    private void btn_XuatCsv_Click(object sender, RoutedEventArgs e)
    {
        int tabIdx = tab_BaoCao.SelectedIndex;
        string defaultName = tabIdx switch
        {
            0 => $"BaoCao_PnL_{DateTime.Now:yyyyMMdd_HHmm}.csv",
            1 => $"BaoCao_LoiNhuanHoaDon_{DateTime.Now:yyyyMMdd_HHmm}.csv",
            2 => $"BaoCao_TopSanPham_{DateTime.Now:yyyyMMdd_HHmm}.csv",
            _ => $"BaoCao_KiemToan_{DateTime.Now:yyyyMMdd_HHmm}.csv"
        };

        SaveFileDialog sfd = new()
        {
            Title = "Xuất báo cáo kinh doanh (CSV / Excel)",
            Filter = "CSV (Excel tiếng Việt)|*.csv",
            FileName = defaultName
        };

        if (sfd.ShowDialog() != true) return;

        try
        {
            StringBuilder sb = new();
            if (tabIdx == 0)
            {
                sb.AppendLine("Ngay,DoanhThuThuan,GiaVonHangBan,ThietHaiHangHoan,ThietHaiDieuChinhBe,LoiNhuanGopThuan");
                foreach (BaoCaoPnLNgayDto r in _dsPnL)
                {
                    sb.AppendLine($"{r.Ngay:dd/MM/yyyy},{r.DoanhThuThuan},{r.GiaVonHangBan},{r.ThietHaiHangHoan},{r.ThietHaiDieuChinhBe},{r.LoiNhuanGopThuan}");
                }
            }
            else if (tabIdx == 1)
            {
                sb.AppendLine("SoHoaDon,NgayHoanTat,KhachHang,LoaiDon,DoanhThuThuan,GiaVonHangBan,ThietHaiHangHoan,LoiNhuanGopHoaDon");
                foreach (LoiNhuanGopHoaDonDto r in _dsLaiHD)
                {
                    sb.AppendLine($"{Csv(r.SoHoaDon)},{r.NgayHoanTat:dd/MM/yyyy},{Csv(r.TenKH)},{Csv(r.LoaiDon)},{r.DoanhThuThuan},{r.GiaVonHangBan},{r.ThietHaiHangHoan},{r.LoiNhuanGopHoaDon}");
                }
            }
            else
            {
                sb.AppendLine("MaSKU,TenMatHang,NhomHang,TongKgBan,SoHoaDon,DoanhThu,GiaVon,LoiNhuanGop");
                foreach (TopMatHangBanChayDto r in _dsTopSP)
                {
                    sb.AppendLine($"{Csv(r.MaSKU)},{Csv(r.TenMH)},{Csv(r.TenNhom)},{r.TongKgBan.ToString(CultureInfo.InvariantCulture)},{r.SoHoaDon},{r.DoanhThu},{r.GiaVon},{r.LoiNhuanGop}");
                }
            }

            File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(true));
            MessageBox.Show($"Đã xuất báo cáo thành công tới:\n{sfd.FileName}", "Xuất báo cáo", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Lỗi xuất báo cáo", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string Csv(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";

    private sealed class PnLRowVM
    {
        public DateTime Ngay { get; }
        public decimal DoanhThuThuan { get; }
        public decimal GiaVonHangBan { get; }
        public decimal ThietHaiHangHoan { get; }
        public decimal ThietHaiDieuChinhBe { get; }
        public decimal LoiNhuanGopThuan { get; }
        public string MauLoiNhuan => LoiNhuanGopThuan >= 0m ? "#16A34A" : "#DC2626";
        public string BienLaiHienThi => DoanhThuThuan > 0m ? $"{(LoiNhuanGopThuan / DoanhThuThuan * 100m):0.0}%" : "—";

        public PnLRowVM(BaoCaoPnLNgayDto dto)
        {
            Ngay = dto.Ngay;
            DoanhThuThuan = dto.DoanhThuThuan;
            GiaVonHangBan = dto.GiaVonHangBan;
            ThietHaiHangHoan = dto.ThietHaiHangHoan;
            ThietHaiDieuChinhBe = dto.ThietHaiDieuChinhBe;
            LoiNhuanGopThuan = dto.LoiNhuanGopThuan;
        }
    }

    private sealed class PnLChartBarVM
    {
        public string NgayHienThi { get; set; } = string.Empty;
        public string TomTatHienThi { get; set; } = string.Empty;
        public double RongDoanhThu { get; set; }
        public double RongLoiNhuan { get; set; }
        public string MauThanhLai { get; set; } = "#10B981";
    }

    private sealed class LaiHoaDonRowVM
    {
        public string SoHoaDon { get; }
        public DateTime NgayHoanTat { get; }
        public string TenKH { get; }
        public string TenLoaiDon { get; }
        public string MauNenLoai { get; }
        public string MauChuLoai { get; }
        public decimal DoanhThuThuan { get; }
        public decimal GiaVonHangBan { get; }
        public decimal ThietHaiHangHoan { get; }
        public decimal LoiNhuanGopHoaDon { get; }
        public string MauLoiNhuan => LoiNhuanGopHoaDon >= 0m ? "#16A34A" : "#DC2626";
        public string BienLaiHienThi => DoanhThuThuan > 0m ? $"{(LoiNhuanGopHoaDon / DoanhThuThuan * 100m):0.0}%" : "—";

        public LaiHoaDonRowVM(LoiNhuanGopHoaDonDto dto)
        {
            SoHoaDon = dto.SoHoaDon;
            NgayHoanTat = dto.NgayHoanTat;
            TenKH = dto.TenKH;
            bool si = dto.LoaiDon == "BanSi";
            TenLoaiDon = si ? "Bán sỉ" : "Bán lẻ";
            MauNenLoai = si ? "#EFF6FF" : "#F0FDF4";
            MauChuLoai = si ? "#0070F4" : "#15803D";
            DoanhThuThuan = dto.DoanhThuThuan;
            GiaVonHangBan = dto.GiaVonHangBan;
            ThietHaiHangHoan = dto.ThietHaiHangHoan;
            LoiNhuanGopHoaDon = dto.LoiNhuanGopHoaDon;
        }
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

    private sealed class TopSanPhamRowVM
    {
        public int Hang { get; }
        public string MaSKU { get; }
        public string TenMH { get; }
        public string TenNhom { get; }
        public decimal TongKgBan { get; }
        public int SoHoaDon { get; }
        public decimal DoanhThu { get; }
        public decimal GiaVon { get; }
        public decimal LoiNhuanGop { get; }

        public TopSanPhamRowVM(int hang, TopMatHangBanChayDto dto)
        {
            Hang = hang;
            MaSKU = dto.MaSKU;
            TenMH = dto.TenMH;
            TenNhom = dto.TenNhom;
            TongKgBan = dto.TongKgBan;
            SoHoaDon = dto.SoHoaDon;
            DoanhThu = dto.DoanhThu;
            GiaVon = dto.GiaVon;
            LoiNhuanGop = dto.LoiNhuanGop;
        }
    }

    private sealed class TonTheoNhomRowVM
    {
        public string TenNhom { get; set; } = string.Empty;
        public int SoSKU { get; set; }
        public decimal TongKgTon { get; set; }
        public decimal GiaTriVon { get; set; }
        public decimal GiaTriBanSi { get; set; }
        public int SoSapHet { get; set; }
    }
}
