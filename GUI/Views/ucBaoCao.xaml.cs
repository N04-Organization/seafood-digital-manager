using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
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
    private static readonly SolidColorBrush GreenBgBrush = Freeze(240, 253, 244);
    private static readonly SolidColorBrush GreenBorderBrush = Freeze(187, 247, 208);
    private static readonly SolidColorBrush GreenTitleBrush = Freeze(21, 128, 61);
    private static readonly SolidColorBrush GreenAccentBrush = Freeze(22, 163, 74);

    private static readonly SolidColorBrush RedBgBrush = Freeze(254, 242, 242);
    private static readonly SolidColorBrush RedBorderBrush = Freeze(254, 202, 202);
    private static readonly SolidColorBrush RedTitleBrush = Freeze(220, 38, 38);
    private static readonly SolidColorBrush RedDescBrush = Freeze(153, 27, 27);

    private static readonly SolidColorBrush DocAccentBrush = Freeze(0, 74, 173);
    private static readonly SolidColorBrush DocMutedBrush = Freeze(71, 85, 105);
    private static readonly SolidColorBrush DocHeaderBgBrush = Freeze(239, 246, 255);
    private static readonly SolidColorBrush DocBorderBrush = Freeze(203, 213, 225);

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public event EventHandler? YeuCauMoDoiSoat;

    private List<BaoCaoPnLNgayDto> _dsPnL = new();
    private List<LoiNhuanGopHoaDonDto> _dsLaiHD = new();
    private List<LoiNhuanGopHoaDonDto> _dsLaiHDHienThi = new();
    private List<TopSanPhamRowVM> _dsTopSP = new();
    private List<TopSanPhamRowVM> _dsTopSPHienThi = new();
    private List<TonTheoNhomRowVM> _dsTonTheoNhom = new();

    private DateTime? _ngayDangChon;
    private bool _xemTatCaHoaDonKy;
    private bool _dangCapNhatNgay;
    private bool _dangTaiBaoCao;
    private int _phienBanDaNap = -1;

    private readonly DispatcherTimer _dateFilterDebounce;

    public ucBaoCao()
    {
        InitializeComponent();

        _dateFilterDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _dateFilterDebounce.Tick += async (_, _) =>
        {
            _dateFilterDebounce.Stop();
            await TaiToanBoBaoCaoAsync();
        };

        _dangCapNhatNgay = true;
        dp_TuNgay.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        dp_DenNgay.SelectedDate = DateTime.Today;
        _dangCapNhatNgay = false;

        DanhDauNutKy(btn_KyThangNay);
        PreviewKeyDown += UcBaoCao_PreviewKeyDown;
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
        KhoDuLieuChung.DuLieuThayDoi += KhoDuLieuChung_DuLieuThayDoi;

        if (_phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
            await TaiToanBoBaoCaoAsync();
    }

    private void UserControl_Unloaded(object sender, RoutedEventArgs e)
    {
        _dateFilterDebounce.Stop();
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
    }

    private async void KhoDuLieuChung_DuLieuThayDoi()
    {
        if (!IsLoaded || _phienBanDaNap == KhoDuLieuChung.PhienBanDuLieu) return;
        await Dispatcher.InvokeAsync(async () =>
        {
            if (IsLoaded && _phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
                await TaiToanBoBaoCaoAsync();
        });
    }

    private void DanhDauNutKy(Button? nutChon)
    {
        Button[] dsNut = [btn_KyHomNay, btn_Ky7Ngay, btn_KyThangNay, btn_KyTatCa];
        foreach (Button btn in dsNut)
            btn.Tag = ReferenceEquals(btn, nutChon) ? "Active" : null;
    }

    private async Task TaiToanBoBaoCaoAsync()
    {
        if (!SessionContext.IsAuthenticated || !SessionContext.IsOwner || _dangTaiBaoCao) return;

        DateTime? tu = dp_TuNgay.SelectedDate;
        DateTime? den = dp_DenNgay.SelectedDate;

        if (tu.HasValue && den.HasValue && tu.Value.Date > den.Value.Date)
            return;

        _dangTaiBaoCao = true;
        try
        {
            Task<List<BaoCaoPnLNgayDto>> tPnL = ApiClient.Instance.GetDailyPnLAsync(tu, den);
            Task<List<LoiNhuanGopHoaDonDto>> tLaiHD = ApiClient.Instance.GetGrossProfitAsync(tu, den);
            Task<List<TopMatHangBanChayDto>> tTop = ApiClient.Instance.GetTopProductsReportAsync(tu, den, 25);
            Task<List<KiemToanSoDuDto>> tAudit = ApiClient.Instance.GetBalanceAuditAsync();

            await Task.WhenAll(tPnL, tLaiHD, tTop, tAudit);

            _dsPnL = tPnL.Result;
            _dsLaiHD = tLaiHD.Result;
            _dsTopSP = tTop.Result.Select((x, idx) => new TopSanPhamRowVM(idx + 1, x)).ToList();

            CapNhatTabPnL();
            CapNhatTabTopVaTonKho();
            CapNhatCanhBaoDoiSoatNgam(tAudit.Result);
            _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể tải dữ liệu báo cáo", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangTaiBaoCao = false;
        }
    }

    private void CapNhatCanhBaoDoiSoatNgam(List<KiemToanSoDuDto> ketQua)
    {
        if (ketQua.Count > 0)
        {
            bd_CanhBaoLechSoDu.Visibility = Visibility.Visible;
            lbl_CanhBaoLechSoDu.Text = $"Phát hiện {ketQua.Count} sai lệch số dư giữa bảng chính và sổ cái. Mở mục Kết nối để kiểm tra đối soát.";
        }
        else
        {
            bd_CanhBaoLechSoDu.Visibility = Visibility.Collapsed;
        }
    }

    private void btn_XemDoiSoat_Click(object sender, RoutedEventArgs e)
    {
        YeuCauMoDoiSoat?.Invoke(this, EventArgs.Empty);
    }

    // ==================== TAB 1: LÃI / LỖ & HÓA ĐƠN THEO NGÀY ====================

    private void CapNhatTabPnL()
    {
        decimal tongDT = _dsPnL.Sum(x => x.DoanhThuThuan);
        decimal tongGV = _dsPnL.Sum(x => x.GiaVonHangBan);
        decimal tongTH = _dsPnL.Sum(x => x.ThietHaiHangHoan + x.ThietHaiDieuChinhBe);
        decimal tongLN = _dsPnL.Sum(x => x.LoiNhuanGopThuan);
        decimal bienLai = tongDT > 0m ? Math.Round(tongLN / tongDT * 100m, 1) : 0m;

        lbl_KpiDoanhThu.Text = $"{tongDT:N0} VNĐ";
        lbl_KpiSoHoaDon.Text = $"{_dsLaiHD.Count} hóa đơn hoàn tất";
        lbl_KpiGiaVon.Text = $"{tongGV:N0} VNĐ";
        lbl_KpiThietHai.Text = $"{tongTH:N0} VNĐ";
        lbl_KpiLoiNhuan.Text = $"{tongLN:N0} VNĐ";
        lbl_KpiBienLai.Text = $"Biên lãi: {bienLai:0.0}%";

        bool coLai = tongLN >= 0m;
        bd_KpiLoiNhuan.Background = coLai ? GreenBgBrush : RedBgBrush;
        bd_KpiLoiNhuan.BorderBrush = coLai ? GreenBorderBrush : RedBorderBrush;
        lbl_KpiLoiNhuan.Foreground = coLai ? GreenAccentBrush : RedTitleBrush;
        lbl_KpiBienLai.Foreground = coLai ? GreenTitleBrush : RedDescBrush;

        List<PnLRowVM> rows = _dsPnL.Select(x => new PnLRowVM(x)).ToList();
        dg_PnLNgay.ItemsSource = rows;
        lbl_EmptyPnL.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (rows.Count > 0)
        {
            PnLRowVM? match = _ngayDangChon.HasValue
                ? rows.FirstOrDefault(r => r.Ngay.Date == _ngayDangChon.Value.Date)
                : null;
            dg_PnLNgay.SelectedItem = match ?? rows[0];
            _ngayDangChon = (dg_PnLNgay.SelectedItem as PnLRowVM)?.Ngay;
        }
        else
        {
            _ngayDangChon = null;
        }

        LocVaHienThiHoaDonTheoNgay();
    }

    private void dg_PnLNgay_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_PnLNgay.SelectedItem is PnLRowVM row)
        {
            _ngayDangChon = row.Ngay;
            _xemTatCaHoaDonKy = false;
            btn_XemTatCaHoaDonKy.Tag = null;
            LocVaHienThiHoaDonTheoNgay();
        }
    }

    private void btn_XemTatCaHoaDonKy_Click(object sender, RoutedEventArgs e)
    {
        _xemTatCaHoaDonKy = !_xemTatCaHoaDonKy;
        btn_XemTatCaHoaDonKy.Tag = _xemTatCaHoaDonKy ? "Active" : null;
        LocVaHienThiHoaDonTheoNgay();
    }

    private void LocVaHienThiHoaDonTheoNgay()
    {
        string kw = (txt_TimLaiHD.Text ?? string.Empty).Trim();
        IEnumerable<LoiNhuanGopHoaDonDto> q = _dsLaiHD;

        if (!_xemTatCaHoaDonKy && _ngayDangChon.HasValue)
        {
            DateTime ngay = _ngayDangChon.Value.Date;
            q = q.Where(x => x.NgayHoanTat.Date == ngay);
            lbl_TieuDeHoaDonNgay.Text = $"Hóa đơn ngày {ngay:dd/MM/yyyy}";
        }
        else
        {
            lbl_TieuDeHoaDonNgay.Text = "Tất cả hóa đơn trong kỳ";
        }

        if (!string.IsNullOrEmpty(kw))
        {
            q = q.Where(x =>
                x.SoHoaDon.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || x.TenKH.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        _dsLaiHDHienThi = q.ToList();
        List<LaiHoaDonRowVM> rows = _dsLaiHDHienThi.Select(x => new LaiHoaDonRowVM(x)).ToList();
        dg_LaiHoaDon.ItemsSource = rows;
        lbl_EmptyHoaDonNgay.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        decimal tongLai = rows.Sum(x => x.LoiNhuanGopHoaDon);
        lbl_TongLaiHoaDon.Text = $"{rows.Count} hóa đơn • Lợi nhuận gộp: {tongLai:N0} VNĐ";
    }

    // ==================== TAB 2: BÁN CHẠY & TỒN KHO ====================

    private void CapNhatTabTopVaTonKho()
    {
        LocVaHienThiTopSanPham();

        _dsTonTheoNhom = KhoDuLieuChung.DsNhomHang
            .Select(nh =>
            {
                var items = KhoDuLieuChung.DsMatHang.Where(m => m.MaNhomId == nh.MaNhomId && m.DangKinhDoanh).ToList();
                return new TonTheoNhomRowVM
                {
                    TenNhom = nh.TenNhom,
                    TongKgTon = items.Sum(m => m.SoLuongTon),
                    GiaTriVon = items.Sum(m => Math.Round(m.SoLuongTon * m.GiaVonBinhQuan, 0)),
                    SoSapHet = items.Count(m => m.NguongTonToiThieu > 0m && m.SoLuongTon <= m.NguongTonToiThieu)
                };
            })
            .OrderByDescending(x => x.GiaTriVon)
            .ToList();

        dg_TonTheoNhom.ItemsSource = _dsTonTheoNhom;
        decimal tongVonKho = _dsTonTheoNhom.Sum(x => x.GiaTriVon);
        decimal tongKgKho = _dsTonTheoNhom.Sum(x => x.TongKgTon);
        lbl_TongGiaTriTonKho.Text = $"Tổng tồn bể: {tongKgKho:N2} kg • Vốn tồn: {tongVonKho:N0} VNĐ";
    }

    private void LocVaHienThiTopSanPham()
    {
        string kw = (txt_TimTopSP.Text ?? string.Empty).Trim();
        IEnumerable<TopSanPhamRowVM> q = _dsTopSP;
        if (!string.IsNullOrEmpty(kw))
        {
            q = q.Where(x =>
                x.MaSKU.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || x.TenMH.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || x.TenNhom.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        _dsTopSPHienThi = q.ToList();
        dg_TopSanPham.ItemsSource = _dsTopSPHienThi;
    }

    // ==================== CHỌN KỲ & TỰ ĐỘNG LỌC ====================

    private async Task DatKhoangNgayVaTaiAsync(DateTime? tu, DateTime? den, Button nutChon)
    {
        _dateFilterDebounce.Stop();
        _dangCapNhatNgay = true;
        dp_TuNgay.SelectedDate = tu;
        dp_DenNgay.SelectedDate = den;
        _dangCapNhatNgay = false;
        DanhDauNutKy(nutChon);
        await TaiToanBoBaoCaoAsync();
    }

    private async void btn_KyHomNay_Click(object sender, RoutedEventArgs e)
        => await DatKhoangNgayVaTaiAsync(DateTime.Today, DateTime.Today, btn_KyHomNay);

    private async void btn_Ky7Ngay_Click(object sender, RoutedEventArgs e)
        => await DatKhoangNgayVaTaiAsync(DateTime.Today.AddDays(-6), DateTime.Today, btn_Ky7Ngay);

    private async void btn_KyThangNay_Click(object sender, RoutedEventArgs e)
        => await DatKhoangNgayVaTaiAsync(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1), DateTime.Today, btn_KyThangNay);

    private async void btn_KyTatCa_Click(object sender, RoutedEventArgs e)
        => await DatKhoangNgayVaTaiAsync(null, null, btn_KyTatCa);

    private void txt_TimLaiHD_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimLaiHD.Visibility = string.IsNullOrEmpty(txt_TimLaiHD.Text) ? Visibility.Visible : Visibility.Collapsed;
        LocVaHienThiHoaDonTheoNgay();
    }

    private void txt_TimTopSP_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimTopSP.Visibility = string.IsNullOrEmpty(txt_TimTopSP.Text) ? Visibility.Visible : Visibility.Collapsed;
        LocVaHienThiTopSanPham();
    }

    // ==================== IN & XUẤT CSV ====================

    private void btn_InBaoCao_Click(object sender, RoutedEventArgs e)
    {
        int tabIdx = tab_BaoCao.SelectedIndex;
        CauHinhHeThongDTO cfg = CauHinhHeThongBLL.HienTai;
        string kyText = dp_TuNgay.SelectedDate.HasValue || dp_DenNgay.SelectedDate.HasValue
            ? $"Kỳ báo cáo: {(dp_TuNgay.SelectedDate.HasValue ? dp_TuNgay.SelectedDate.Value.ToString("dd/MM/yyyy") : "Đầu kỳ")} – {(dp_DenNgay.SelectedDate.HasValue ? dp_DenNgay.SelectedDate.Value.ToString("dd/MM/yyyy") : "Hiện tại")}"
            : "Kỳ báo cáo: Toàn thời gian";

        FlowDocument doc = new()
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11.5,
            PagePadding = new Thickness(34),
            ColumnWidth = double.PositiveInfinity
        };

        doc.Blocks.Add(new Paragraph(new Run(cfg.TenCuaHang.ToUpperInvariant())) { FontSize = 14, FontWeight = FontWeights.Bold, Foreground = DocAccentBrush, Margin = new Thickness(0, 0, 0, 2) });
        doc.Blocks.Add(new Paragraph(new Run($"Địa chỉ: {cfg.DiaChi}  •  SĐT: {CauHinhHeThongBLL.DinhDangSoDienThoai(cfg.SoDienThoai)}")) { FontSize = 10.5, Foreground = DocMutedBrush, Margin = new Thickness(0, 0, 0, 12) });

        string tieuDe = tabIdx == 0 ? "BÁO CÁO LÃI / LỖ THEO NGÀY" : "BÁO CÁO MẶT HÀNG BÁN CHẠY & TỒN KHO";
        doc.Blocks.Add(new Paragraph(new Run(tieuDe)) { FontSize = 17, FontWeight = FontWeights.Bold, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 2, 0, 2) });
        doc.Blocks.Add(new Paragraph(new Run($"{kyText}  •  In lúc: {DateTime.Now:dd/MM/yyyy HH:mm}")) { FontSize = 10.5, Foreground = DocMutedBrush, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 14) });

        if (tabIdx == 0)
        {
            doc.Blocks.Add(new Paragraph(new Run(
                $"Doanh thu: {lbl_KpiDoanhThu.Text}  |  Giá vốn: {lbl_KpiGiaVon.Text}  |  Thiệt hại: {lbl_KpiThietHai.Text}  |  Lợi nhuận: {lbl_KpiLoiNhuan.Text} ({lbl_KpiBienLai.Text})"))
            {
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10)
            });

            Table tbl = TaoBangIn(["Ngày", "Doanh thu", "Giá vốn", "Thiệt hại", "Lợi nhuận"]);
            TableRowGroup rg = tbl.RowGroups[0];
            foreach (BaoCaoPnLNgayDto r in _dsPnL)
                ThemHangIn(rg, [r.Ngay.ToString("dd/MM/yyyy"), $"{r.DoanhThuThuan:N0}", $"{r.GiaVonHangBan:N0}", $"{(r.ThietHaiHangHoan + r.ThietHaiDieuChinhBe):N0}", $"{r.LoiNhuanGopThuan:N0} VNĐ"]);
            doc.Blocks.Add(tbl);
        }
        else
        {
            doc.Blocks.Add(new Paragraph(new Run(lbl_TongGiaTriTonKho.Text)) { FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 10) });

            Table tbl = TaoBangIn(["#", "Tên mặt hàng", "Nhóm hàng", "Sản lượng (kg)", "Đơn", "Doanh thu", "Lợi nhuận"]);
            TableRowGroup rg = tbl.RowGroups[0];
            foreach (TopSanPhamRowVM r in _dsTopSPHienThi)
                ThemHangIn(rg, [r.Hang.ToString(), r.TenMH, r.TenNhom, $"{r.TongKgBan:N2}", r.SoHoaDon.ToString(), $"{r.DoanhThu:N0}", $"{r.LoiNhuanGop:N0} VNĐ"]);
            doc.Blocks.Add(tbl);
        }

        PrintDialog dlg = new();
        if (dlg.ShowDialog() == true)
        {
            doc.PageWidth = dlg.PrintableAreaWidth;
            dlg.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, $"BaoCao_{DateTime.Now:yyyyMMdd_HHmm}");
        }
    }

    private static Table TaoBangIn(string[] headers)
    {
        Table tbl = new() { CellSpacing = 0, BorderBrush = DocBorderBrush, BorderThickness = new Thickness(0.5) };
        for (int i = 0; i < headers.Length; i++) tbl.Columns.Add(new TableColumn());

        TableRowGroup rg = new();
        TableRow hRow = new() { Background = DocHeaderBgBrush };
        foreach (string h in headers)
        {
            hRow.Cells.Add(new TableCell(new Paragraph(new Run(h)) { FontWeight = FontWeights.Bold, Margin = new Thickness(5, 4, 5, 4) })
            {
                BorderBrush = DocBorderBrush,
                BorderThickness = new Thickness(0, 0, 0, 1)
            });
        }
        rg.Rows.Add(hRow);
        tbl.RowGroups.Add(rg);
        return tbl;
    }

    private static void ThemHangIn(TableRowGroup rg, string[] values)
    {
        TableRow row = new();
        foreach (string v in values)
        {
            row.Cells.Add(new TableCell(new Paragraph(new Run(v)) { Margin = new Thickness(5, 3, 5, 3) })
            {
                BorderBrush = DocBorderBrush,
                BorderThickness = new Thickness(0, 0, 0, 0.5)
            });
        }
        rg.Rows.Add(row);
    }

    private void btn_XuatCsv_Click(object sender, RoutedEventArgs e)
    {
        int tabIdx = tab_BaoCao.SelectedIndex;
        if ((tabIdx == 0 && _dsPnL.Count == 0) || (tabIdx == 1 && _dsTopSPHienThi.Count == 0))
        {
            MessageBox.Show("Chưa có dữ liệu ở tab đang chọn để xuất CSV.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        SaveFileDialog sfd = new()
        {
            Title = "Xuất báo cáo kinh doanh (CSV / Excel)",
            Filter = "CSV (Excel tiếng Việt)|*.csv",
            FileName = tabIdx == 0
                ? $"BaoCao_LaiLo_{DateTime.Now:yyyyMMdd_HHmm}.csv"
                : $"BaoCao_BanChay_{DateTime.Now:yyyyMMdd_HHmm}.csv"
        };

        if (sfd.ShowDialog() != true) return;

        try
        {
            StringBuilder sb = new();
            if (tabIdx == 0)
            {
                sb.AppendLine("Ngay,DoanhThuThuan,GiaVonHangBan,ThietHai,LoiNhuanGop");
                foreach (BaoCaoPnLNgayDto r in _dsPnL)
                {
                    decimal th = r.ThietHaiHangHoan + r.ThietHaiDieuChinhBe;
                    sb.AppendLine($"{r.Ngay:dd/MM/yyyy},{r.DoanhThuThuan.ToString(CultureInfo.InvariantCulture)},{r.GiaVonHangBan.ToString(CultureInfo.InvariantCulture)},{th.ToString(CultureInfo.InvariantCulture)},{r.LoiNhuanGopThuan.ToString(CultureInfo.InvariantCulture)}");
                }
            }
            else
            {
                sb.AppendLine("Hang,TenMatHang,NhomHang,SanLuongKg,SoHoaDon,DoanhThu,LoiNhuanGop");
                foreach (TopSanPhamRowVM r in _dsTopSPHienThi)
                {
                    sb.AppendLine($"{r.Hang},{Csv(r.TenMH)},{Csv(r.TenNhom)},{r.TongKgBan.ToString(CultureInfo.InvariantCulture)},{r.SoHoaDon},{r.DoanhThu.ToString(CultureInfo.InvariantCulture)},{r.LoiNhuanGop.ToString(CultureInfo.InvariantCulture)}");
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

    // ==================== DATEPICKER GÕ NHANH & TỰ LỌC ====================

    private static void DatConTroCuoiDatePicker(DatePicker dp)
    {
        if (dp.Template?.FindName("PART_TextBox", dp) is TextBox dpTbNow)
        {
            dpTbNow.CaretIndex = dpTbNow.Text.Length;
            dpTbNow.SelectionLength = 0;
        }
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

        if (TryParseNgayNhanh(raw, out DateTime parsed) && dp.SelectedDate != parsed)
        {
            dp.SelectedDate = parsed;
            dp.DisplayDate = parsed;
        }

        if (datConTroCuoi) DatConTroCuoiDatePicker(dp);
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

        if (_dangCapNhatNgay || !IsLoaded) return;

        DanhDauNutKy(null);
        _dateFilterDebounce.Stop();
        _dateFilterDebounce.Start();
    }

    private void DatePicker_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is DatePicker dp && e.Key == Key.Enter)
        {
            ChuanHoaNgayDatePicker(dp, datConTroCuoi: true);
            e.Handled = true;
        }
    }
}
