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
    private static readonly SolidColorBrush GreenBgBrush = TaoBrushDongBang(240, 253, 244);
    private static readonly SolidColorBrush GreenBorderBrush = TaoBrushDongBang(187, 247, 208);
    private static readonly SolidColorBrush GreenAuditBorderBrush = TaoBrushDongBang(134, 239, 172);
    private static readonly SolidColorBrush GreenTitleBrush = TaoBrushDongBang(21, 128, 61);
    private static readonly SolidColorBrush GreenAccentBrush = TaoBrushDongBang(22, 163, 74);
    private static readonly SolidColorBrush GreenDescBrush = TaoBrushDongBang(22, 101, 52);

    private static readonly SolidColorBrush RedBgBrush = TaoBrushDongBang(254, 242, 242);
    private static readonly SolidColorBrush RedBorderBrush = TaoBrushDongBang(254, 202, 202);
    private static readonly SolidColorBrush RedAuditBorderBrush = TaoBrushDongBang(252, 165, 165);
    private static readonly SolidColorBrush RedTitleBrush = TaoBrushDongBang(220, 38, 38);
    private static readonly SolidColorBrush RedDescBrush = TaoBrushDongBang(153, 27, 27);

    private static readonly SolidColorBrush ActivePeriodBgBrush = TaoBrushDongBang(239, 246, 255);
    private static readonly SolidColorBrush ActivePeriodBorderBrush = TaoBrushDongBang(0, 112, 244);

    private static readonly SolidColorBrush DocAccentBrush = TaoBrushDongBang(0, 74, 173);
    private static readonly SolidColorBrush DocMutedBrush = TaoBrushDongBang(71, 85, 105);

    private static SolidColorBrush TaoBrushDongBang(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private List<BaoCaoPnLNgayDto> _dsPnL = new();
    private List<LoiNhuanGopHoaDonDto> _dsLaiHD = new();
    private List<LoiNhuanGopHoaDonDto> _dsLaiHDHienThi = new();
    private List<TopSanPhamRowVM> _dsTopSP = new();
    private List<TopSanPhamRowVM> _dsTopSPHienThi = new();
    private List<TonTheoNhomRowVM> _dsTonTheoNhom = new();
    private List<KiemToanSoDuDto> _dsKiemToan = new();

    private bool _dangTaiBaoCao;
    private bool _dangKiemToan;
    private int _phienBanDaNap = -1;

    public ucBaoCao()
    {
        InitializeComponent();
        dp_TuNgay.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        dp_DenNgay.SelectedDate = DateTime.Today;
        DanhDauNutKy(btn_KyThangNay);
        PreviewKeyDown += UcBaoCao_PreviewKeyDown;
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
        KhoDuLieuChung.DuLieuThayDoi += KhoDuLieuChung_DuLieuThayDoi;

        if (_phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
            await TaiToanBoBaoCaoAsync();

        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (tab_BaoCao.SelectedItem is TabItem active)
                active.Focus();
            else
                tab_PnL.Focus();
        });
    }

    private void UserControl_Unloaded(object sender, RoutedEventArgs e)
    {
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
        {
            if (ReferenceEquals(btn, nutChon))
            {
                btn.Background = ActivePeriodBgBrush;
                btn.BorderBrush = ActivePeriodBorderBrush;
                btn.Foreground = ActivePeriodBorderBrush;
                btn.FontWeight = FontWeights.Bold;
            }
            else
            {
                btn.ClearValue(BackgroundProperty);
                btn.ClearValue(BorderBrushProperty);
                btn.ClearValue(ForegroundProperty);
                btn.ClearValue(FontWeightProperty);
            }
        }
    }

    private async Task TaiToanBoBaoCaoAsync()
    {
        if (!SessionContext.IsAuthenticated || !SessionContext.IsOwner || _dangTaiBaoCao) return;

        DateTime? tu = dp_TuNgay.SelectedDate;
        DateTime? den = dp_DenNgay.SelectedDate;

        if (tu.HasValue && den.HasValue && tu.Value.Date > den.Value.Date)
        {
            MessageBox.Show("Từ ngày không được lớn hơn Đến ngày!", "Khoảng ngày không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(dp_TuNgay);
            return;
        }

        _dangTaiBaoCao = true;
        btn_TaiBaoCao.IsEnabled = false;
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
            LocVaHienThiLaiHoaDon();
            CapNhatTabTopVaTonKho();
            CapNhatTabKiemToan(tAudit.Result);
            _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể tải dữ liệu báo cáo", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_TaiBaoCao.IsEnabled = true;
            _dangTaiBaoCao = false;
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

        bool coLai = tongLN >= 0m;
        bd_KpiLoiNhuan.Background = coLai ? GreenBgBrush : RedBgBrush;
        bd_KpiLoiNhuan.BorderBrush = coLai ? GreenBorderBrush : RedBorderBrush;
        lbl_KpiLoiNhuan.Foreground = coLai ? GreenAccentBrush : RedTitleBrush;
        lbl_KpiBienLai.Foreground = coLai ? GreenTitleBrush : RedDescBrush;

        List<PnLRowVM> rows = _dsPnL.Select(x => new PnLRowVM(x)).ToList();
        dg_PnLNgay.ItemsSource = rows;
        if (rows.Count > 0) dg_PnLNgay.SelectedIndex = 0;

        decimal maxVal = Math.Max(1m, _dsPnL.Select(x => Math.Max(x.DoanhThuThuan, Math.Abs(x.LoiNhuanGopThuan))).DefaultIfEmpty(1m).Max());

        ic_BieuDoPnL.ItemsSource = _dsPnL
            .Take(15)
            .Select(x =>
            {
                double rDt = x.DoanhThuThuan <= 0m ? 0d : Math.Clamp((double)(x.DoanhThuThuan / maxVal), 0.03d, 1.0d);
                double rLn = x.LoiNhuanGopThuan == 0m ? 0d : Math.Clamp((double)(Math.Abs(x.LoiNhuanGopThuan) / maxVal), 0.03d, 1.0d);
                bool lai = x.LoiNhuanGopThuan >= 0m;
                decimal bien = x.DoanhThuThuan > 0m ? Math.Round(x.LoiNhuanGopThuan / x.DoanhThuThuan * 100m, 1) : 0m;

                return new PnLChartBarVM
                {
                    NgayHienThi = x.Ngay.ToString("dd/MM/yyyy"),
                    TomTatHienThi = $"DT: {x.DoanhThuThuan:N0} đ  |  {(lai ? "Lãi" : "Lỗ")}: {x.LoiNhuanGopThuan:N0} đ",
                    MauChuTomTat = lai ? "#0F172A" : "#DC2626",
                    TyLeDoanhThu = new GridLength(rDt, GridUnitType.Star),
                    PhanConLaiDoanhThu = new GridLength(Math.Max(0d, 1.0d - rDt), GridUnitType.Star),
                    TyLeLoiNhuan = new GridLength(rLn, GridUnitType.Star),
                    PhanConLaiLoiNhuan = new GridLength(Math.Max(0d, 1.0d - rLn), GridUnitType.Star),
                    MauThanhLai = lai ? "#10B981" : "#EF4444",
                    ToolTipChiTiet = $"Ngày {x.Ngay:dd/MM/yyyy}\n" +
                                     $"• Doanh thu thuần: {x.DoanhThuThuan:N0} đ\n" +
                                     $"• Giá vốn hàng bán: {x.GiaVonHangBan:N0} đ\n" +
                                     $"• Thiệt hại hoàn: {x.ThietHaiHangHoan:N0} đ\n" +
                                     $"• Thiệt hại bể: {x.ThietHaiDieuChinhBe:N0} đ\n" +
                                     $"• Lợi nhuận thuần: {x.LoiNhuanGopThuan:N0} đ ({bien:0.0}%)"
                };
            })
            .ToList();
    }

    private void LocVaHienThiLaiHoaDon()
    {
        string kw = (txt_TimLaiHD.Text ?? string.Empty).Trim();
        string loai = (cbo_LocLoaiDonLai.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? string.Empty;

        IEnumerable<LoiNhuanGopHoaDonDto> q = _dsLaiHD;
        if (!string.IsNullOrEmpty(loai))
            q = q.Where(x => string.Equals(x.LoaiDon, loai, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrEmpty(kw))
        {
            q = q.Where(x =>
                x.SoHoaDon.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || x.TenKH.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        _dsLaiHDHienThi = q.ToList();
        List<LaiHoaDonRowVM> rows = _dsLaiHDHienThi.Select(x => new LaiHoaDonRowVM(x)).ToList();
        dg_LaiHoaDon.ItemsSource = rows;
        if (rows.Count > 0) dg_LaiHoaDon.SelectedIndex = 0;

        decimal tongLai = rows.Sum(x => x.LoiNhuanGopHoaDon);
        lbl_TongLaiHoaDon.Text = $"Tổng lãi gộp ({rows.Count} đơn): {tongLai:N0} đ";
        bd_TongLaiHoaDon.Background = tongLai >= 0m ? GreenBgBrush : RedBgBrush;
        lbl_TongLaiHoaDon.Foreground = tongLai >= 0m ? GreenAccentBrush : RedTitleBrush;
    }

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
                    SoSKU = items.Count,
                    TongKgTon = items.Sum(m => m.SoLuongTon),
                    GiaTriVon = items.Sum(m => Math.Round(m.SoLuongTon * m.GiaVonBinhQuan, 0)),
                    GiaTriBanSi = items.Sum(m => Math.Round(m.SoLuongTon * m.GiaBanSi, 0)),
                    SoSapHet = items.Count(m => m.NguongTonToiThieu > 0m && m.SoLuongTon <= m.NguongTonToiThieu)
                };
            })
            .OrderByDescending(x => x.GiaTriVon)
            .ToList();

        dg_TonTheoNhom.ItemsSource = _dsTonTheoNhom;
        if (_dsTonTheoNhom.Count > 0) dg_TonTheoNhom.SelectedIndex = 0;

        decimal tongVonKho = _dsTonTheoNhom.Sum(x => x.GiaTriVon);
        decimal tongKgKho = _dsTonTheoNhom.Sum(x => x.TongKgTon);
        lbl_TongGiaTriTonKho.Text = $"Tổng tồn bể: {tongKgKho:N2} kg  •  Định giá vốn: {tongVonKho:N0} đ";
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
        if (_dsTopSPHienThi.Count > 0) dg_TopSanPham.SelectedIndex = 0;
    }

    private void CapNhatTabKiemToan(List<KiemToanSoDuDto> ketQua)
    {
        _dsKiemToan = ketQua;
        dg_KiemToan.ItemsSource = ketQua;
        if (ketQua.Count > 0) dg_KiemToan.SelectedIndex = 0;

        if (ketQua.Count == 0)
        {
            bd_KetQuaKiemToan.Background = GreenBgBrush;
            bd_KetQuaKiemToan.BorderBrush = GreenAuditBorderBrush;
            lbl_TieuDeKiemToan.Foreground = GreenTitleBrush;
            lbl_MoTaKiemToan.Foreground = GreenDescBrush;
            lbl_TieuDeKiemToan.Text = "✓ Toàn vẹn 100% — Không phát hiện sai lệch số dư hay đứt gãy sổ cái";
            lbl_MoTaKiemToan.Text = $"Đã đối chiếu tự động lúc {DateTime.Now:HH:mm:ss dd/MM/yyyy} giữa MatHang ↔ TheKho và KhachHang / NhaCungCap ↔ SoCongNo.";
        }
        else
        {
            bd_KetQuaKiemToan.Background = RedBgBrush;
            bd_KetQuaKiemToan.BorderBrush = RedAuditBorderBrush;
            lbl_TieuDeKiemToan.Foreground = RedTitleBrush;
            lbl_MoTaKiemToan.Foreground = RedDescBrush;
            lbl_TieuDeKiemToan.Text = $"⚠ Phát hiện {ketQua.Count} điểm bất thường cần kiểm tra!";
            lbl_MoTaKiemToan.Text = "Chi tiết sai lệch giữa số dư bảng chính và sổ cái bất biến được liệt kê trong bảng bên dưới.";
        }
    }

    private async void btn_TaiBaoCao_Click(object sender, RoutedEventArgs e)
    {
        DanhDauNutKy(null);
        await TaiToanBoBaoCaoAsync();
    }

    private async void btn_ChayKiemToan_Click(object sender, RoutedEventArgs e)
    {
        if (_dangKiemToan) return;
        _dangKiemToan = true;
        btn_ChayKiemToan.IsEnabled = false;
        try
        {
            List<KiemToanSoDuDto> audit = await ApiClient.Instance.GetBalanceAuditAsync();
            CapNhatTabKiemToan(audit);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Lỗi chạy kiểm toán", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_ChayKiemToan.IsEnabled = true;
            _dangKiemToan = false;
        }
    }

    private async void btn_KyHomNay_Click(object sender, RoutedEventArgs e)
    {
        dp_TuNgay.SelectedDate = DateTime.Today;
        dp_DenNgay.SelectedDate = DateTime.Today;
        DanhDauNutKy(btn_KyHomNay);
        await TaiToanBoBaoCaoAsync();
    }

    private async void btn_Ky7Ngay_Click(object sender, RoutedEventArgs e)
    {
        dp_TuNgay.SelectedDate = DateTime.Today.AddDays(-6);
        dp_DenNgay.SelectedDate = DateTime.Today;
        DanhDauNutKy(btn_Ky7Ngay);
        await TaiToanBoBaoCaoAsync();
    }

    private async void btn_KyThangNay_Click(object sender, RoutedEventArgs e)
    {
        dp_TuNgay.SelectedDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        dp_DenNgay.SelectedDate = DateTime.Today;
        DanhDauNutKy(btn_KyThangNay);
        await TaiToanBoBaoCaoAsync();
    }

    private async void btn_KyTatCa_Click(object sender, RoutedEventArgs e)
    {
        dp_TuNgay.SelectedDate = null;
        dp_DenNgay.SelectedDate = null;
        DanhDauNutKy(btn_KyTatCa);
        await TaiToanBoBaoCaoAsync();
    }

    private void txt_TimLaiHD_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimLaiHD.Visibility = string.IsNullOrEmpty(txt_TimLaiHD.Text) ? Visibility.Visible : Visibility.Collapsed;
        LocVaHienThiLaiHoaDon();
    }

    private void txt_TimTopSP_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimTopSP.Visibility = string.IsNullOrEmpty(txt_TimTopSP.Text) ? Visibility.Visible : Visibility.Collapsed;
        LocVaHienThiTopSanPham();
    }

    private void cbo_LocLoaiDonLai_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) LocVaHienThiLaiHoaDon();
    }

    private void btn_InBaoCao_Click(object sender, RoutedEventArgs e)
    {
        int tabIdx = tab_BaoCao.SelectedIndex;
        CauHinhHeThongDTO cfg = CauHinhHeThongBLL.HienTai;
        string kyText = dp_TuNgay.SelectedDate.HasValue || dp_DenNgay.SelectedDate.HasValue
            ? $"Kỳ báo cáo: {(dp_TuNgay.SelectedDate.HasValue ? dp_TuNgay.SelectedDate.Value.ToString("dd/MM/yyyy") : "Đầu kỳ")}  –  {(dp_DenNgay.SelectedDate.HasValue ? dp_DenNgay.SelectedDate.Value.ToString("dd/MM/yyyy") : "Hiện tại")}"
            : "Kỳ báo cáo: Toàn thời gian";

        FlowDocument doc = new()
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 11.5,
            PagePadding = new Thickness(34),
            ColumnWidth = double.PositiveInfinity
        };

        doc.Blocks.Add(new Paragraph(new Run(cfg.TenCuaHang.ToUpperInvariant()))
        {
            FontSize = 14,
            FontWeight = FontWeights.Bold,
            Foreground = DocAccentBrush,
            Margin = new Thickness(0, 0, 0, 2)
        });
        doc.Blocks.Add(new Paragraph(new Run($"Địa chỉ: {cfg.DiaChi}  •  SĐT: {cfg.SoDienThoai}"))
        {
            FontSize = 10.5,
            Foreground = DocMutedBrush,
            Margin = new Thickness(0, 0, 0, 12)
        });

        string tieuDe = tabIdx switch
        {
            0 => "BÁO CÁO LÃI / LỖ (P&L) THEO NGÀY",
            1 => "BÁO CÁO LỢI NHUẬN GỘP THEO HÓA ĐƠN",
            2 => "BÁO CÁO TOP SẢN PHẨM & ĐỊNH GIÁ TỒN KHO",
            _ => "BIÊN BẢN TỰ KIỂM TOÁN SỐ DƯ HỆ THỐNG"
        };
        doc.Blocks.Add(new Paragraph(new Run(tieuDe))
        {
            FontSize = 17,
            FontWeight = FontWeights.Bold,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 2, 0, 2)
        });
        doc.Blocks.Add(new Paragraph(new Run($"{kyText}  •  In lúc: {DateTime.Now:dd/MM/yyyy HH:mm}  •  Người in: {SessionContext.HoTen}"))
        {
            FontSize = 10.5,
            Foreground = DocMutedBrush,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 0, 0, 14)
        });

        if (tabIdx == 0)
        {
            doc.Blocks.Add(new Paragraph(new Run(
                $"Tổng doanh thu: {lbl_KpiDoanhThu.Text}  |  Giá vốn: {lbl_KpiGiaVon.Text}  |  Thiệt hại: {lbl_KpiThietHai.Text}  |  Lợi nhuận thuần: {lbl_KpiLoiNhuan.Text} ({lbl_KpiBienLai.Text})"))
            {
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10)
            });

            Table tbl = TaoBangIn(["Ngày", "Doanh thu", "Giá vốn", "TH Hoàn", "TH Bể", "Lợi nhuận thuần"]);
            TableRowGroup rg = tbl.RowGroups[0];
            foreach (BaoCaoPnLNgayDto r in _dsPnL)
                ThemHangIn(rg, [r.Ngay.ToString("dd/MM/yyyy"), $"{r.DoanhThuThuan:N0}", $"{r.GiaVonHangBan:N0}", $"{r.ThietHaiHangHoan:N0}", $"{r.ThietHaiDieuChinhBe:N0}", $"{r.LoiNhuanGopThuan:N0} đ"]);
            doc.Blocks.Add(tbl);
        }
        else if (tabIdx == 1)
        {
            doc.Blocks.Add(new Paragraph(new Run(lbl_TongLaiHoaDon.Text))
            {
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10)
            });

            Table tbl = TaoBangIn(["Số HĐ", "Ngày", "Khách hàng", "Loại", "Doanh thu", "Giá vốn", "Lợi nhuận"]);
            TableRowGroup rg = tbl.RowGroups[0];
            foreach (LoiNhuanGopHoaDonDto r in _dsLaiHDHienThi)
                ThemHangIn(rg, [r.SoHoaDon, r.NgayHoanTat.ToString("dd/MM/yyyy"), r.TenKH, r.LoaiDon == "BanSi" ? "Bán sỉ" : "Bán lẻ", $"{r.DoanhThuThuan:N0}", $"{r.GiaVonHangBan:N0}", $"{r.LoiNhuanGopHoaDon:N0} đ"]);
            doc.Blocks.Add(tbl);
        }
        else if (tabIdx == 2)
        {
            doc.Blocks.Add(new Paragraph(new Run(lbl_TongGiaTriTonKho.Text))
            {
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10)
            });

            Table tbl = TaoBangIn(["#", "SKU", "Tên mặt hàng", "SL bán (kg)", "Đơn", "Doanh thu", "Lợi nhuận"]);
            TableRowGroup rg = tbl.RowGroups[0];
            foreach (TopSanPhamRowVM r in _dsTopSPHienThi)
                ThemHangIn(rg, [r.Hang.ToString(), r.MaSKU, r.TenMH, $"{r.TongKgBan:N2}", r.SoHoaDon.ToString(), $"{r.DoanhThu:N0}", $"{r.LoiNhuanGop:N0} đ"]);
            doc.Blocks.Add(tbl);
        }
        else
        {
            doc.Blocks.Add(new Paragraph(new Run($"{lbl_TieuDeKiemToan.Text}\n{lbl_MoTaKiemToan.Text}"))
            {
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10)
            });

            if (_dsKiemToan.Count > 0)
            {
                Table tbl = TaoBangIn(["Loại bất thường", "Mã ĐT", "Mô tả", "Bảng chính", "Sổ cái"]);
                TableRowGroup rg = tbl.RowGroups[0];
                foreach (KiemToanSoDuDto r in _dsKiemToan)
                    ThemHangIn(rg, [r.LoaiBatThuong, r.MaDoiTuong.ToString(), r.MoTa, $"{r.GiaTriBangChinh:N3}", $"{r.GiaTriSoCai:N3}"]);
                doc.Blocks.Add(tbl);
            }
        }

        PrintDialog dlg = new();
        if (dlg.ShowDialog() == true)
        {
            doc.PageWidth = dlg.PrintableAreaWidth;
            dlg.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, $"BaoCao_Tab{tabIdx + 1}_{DateTime.Now:yyyyMMdd_HHmm}");
        }
    }

    private static Table TaoBangIn(string[] headers)
    {
        Table tbl = new() { CellSpacing = 0, BorderBrush = GreenAuditBorderBrush, BorderThickness = new Thickness(0.5) };
        for (int i = 0; i < headers.Length; i++)
            tbl.Columns.Add(new TableColumn());

        TableRowGroup rg = new();
        TableRow hRow = new() { Background = ActivePeriodBgBrush };
        foreach (string h in headers)
        {
            hRow.Cells.Add(new TableCell(new Paragraph(new Run(h)) { FontWeight = FontWeights.Bold, Margin = new Thickness(5, 4, 5, 4) })
            {
                BorderBrush = GreenBorderBrush,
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
                BorderBrush = GreenBorderBrush,
                BorderThickness = new Thickness(0, 0, 0, 0.5)
            });
        }
        rg.Rows.Add(row);
    }

    private void btn_XuatCsv_Click(object sender, RoutedEventArgs e)
    {
        int tabIdx = tab_BaoCao.SelectedIndex;
        if ((tabIdx == 0 && _dsPnL.Count == 0)
            || (tabIdx == 1 && _dsLaiHDHienThi.Count == 0)
            || (tabIdx == 2 && _dsTopSPHienThi.Count == 0))
        {
            MessageBox.Show("Chưa có dữ liệu ở tab đang chọn để xuất CSV.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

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
                    sb.AppendLine($"{r.Ngay:dd/MM/yyyy},{r.DoanhThuThuan.ToString(CultureInfo.InvariantCulture)},{r.GiaVonHangBan.ToString(CultureInfo.InvariantCulture)},{r.ThietHaiHangHoan.ToString(CultureInfo.InvariantCulture)},{r.ThietHaiDieuChinhBe.ToString(CultureInfo.InvariantCulture)},{r.LoiNhuanGopThuan.ToString(CultureInfo.InvariantCulture)}");
                }
            }
            else if (tabIdx == 1)
            {
                sb.AppendLine("SoHoaDon,NgayHoanTat,KhachHang,LoaiDon,DoanhThuThuan,GiaVonHangBan,ThietHaiHangHoan,LoiNhuanGopHoaDon");
                foreach (LoiNhuanGopHoaDonDto r in _dsLaiHDHienThi)
                {
                    sb.AppendLine($"{Csv(r.SoHoaDon)},{r.NgayHoanTat:dd/MM/yyyy},{Csv(r.TenKH)},{Csv(r.LoaiDon)},{r.DoanhThuThuan.ToString(CultureInfo.InvariantCulture)},{r.GiaVonHangBan.ToString(CultureInfo.InvariantCulture)},{r.ThietHaiHangHoan.ToString(CultureInfo.InvariantCulture)},{r.LoiNhuanGopHoaDon.ToString(CultureInfo.InvariantCulture)}");
                }
            }
            else if (tabIdx == 2)
            {
                sb.AppendLine("Hang,MaSKU,TenMatHang,NhomHang,TongKgBan,SoHoaDon,DoanhThu,GiaVon,LoiNhuanGop");
                foreach (TopSanPhamRowVM r in _dsTopSPHienThi)
                {
                    sb.AppendLine($"{r.Hang},{Csv(r.MaSKU)},{Csv(r.TenMH)},{Csv(r.TenNhom)},{r.TongKgBan.ToString(CultureInfo.InvariantCulture)},{r.SoHoaDon},{r.DoanhThu.ToString(CultureInfo.InvariantCulture)},{r.GiaVon.ToString(CultureInfo.InvariantCulture)},{r.LoiNhuanGop.ToString(CultureInfo.InvariantCulture)}");
                }
            }
            else
            {
                sb.AppendLine("LoaiBatThuong,MaDoiTuong,MoTa,GiaTriBangChinh,GiaTriSoCai");
                if (_dsKiemToan.Count == 0)
                {
                    sb.AppendLine("KHONG_CO_BAT_THUONG,0,\"Toan ven 100% khong phat hien sai lech so du\",0,0");
                }
                else
                {
                    foreach (KiemToanSoDuDto r in _dsKiemToan)
                    {
                        sb.AppendLine($"{Csv(r.LoaiBatThuong)},{r.MaDoiTuong},{Csv(r.MoTa)},{r.GiaTriBangChinh.ToString(CultureInfo.InvariantCulture)},{r.GiaTriSoCai.ToString(CultureInfo.InvariantCulture)}");
                    }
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

    private void DatePicker_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is DatePicker dp && e.Key == Key.Enter)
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

    private void FocusNoiDungDauTabHienTai()
    {
        if (tab_BaoCao.SelectedItem == tab_PnL)
        {
            if (dg_PnLNgay.Items.Count > 0) FocusDataGridRow(dg_PnLNgay, Math.Max(0, dg_PnLNgay.SelectedIndex));
            else tab_PnL.Focus();
        }
        else if (tab_BaoCao.SelectedItem == tab_LaiHoaDon)
        {
            FocusControl(txt_TimLaiHD);
        }
        else if (tab_BaoCao.SelectedItem == tab_TopVaTonKho)
        {
            FocusControl(txt_TimTopSP);
        }
        else if (tab_BaoCao.SelectedItem == tab_KiemToan)
        {
            btn_ChayKiemToan.Focus();
        }
    }

    private void UcBaoCao_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (cbo_LocLoaiDonLai.IsDropDownOpen)
        {
            if (e.Key is Key.Down or Key.Up && cbo_LocLoaiDonLai.Items.Count > 0)
            {
                int count = cbo_LocLoaiDonLai.Items.Count;
                int cur = Keyboard.FocusedElement is ComboBoxItem fi
                    ? cbo_LocLoaiDonLai.ItemContainerGenerator.IndexFromContainer(fi)
                    : Math.Max(0, cbo_LocLoaiDonLai.SelectedIndex);
                if (cur < 0) cur = Math.Max(0, cbo_LocLoaiDonLai.SelectedIndex);
                int next = e.Key == Key.Down ? (cur + 1) % count : (cur - 1 + count) % count;
                if (cbo_LocLoaiDonLai.ItemContainerGenerator.ContainerFromIndex(next) is ComboBoxItem ni)
                {
                    ni.BringIntoView();
                    ni.Focus();
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Enter)
            {
                if (Keyboard.FocusedElement is ComboBoxItem fi)
                {
                    int idx = cbo_LocLoaiDonLai.ItemContainerGenerator.IndexFromContainer(fi);
                    if (idx >= 0) cbo_LocLoaiDonLai.SelectedIndex = idx;
                }
                cbo_LocLoaiDonLai.IsDropDownOpen = false;
                e.Handled = true;
            }
            else if (e.Key == Key.Left)
            {
                cbo_LocLoaiDonLai.IsDropDownOpen = false;
                _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () => FocusControl(txt_TimLaiHD));
                e.Handled = true;
            }
            return;
        }

        if (dp_TuNgay.IsDropDownOpen || dp_DenNgay.IsDropDownOpen) return;

        if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter)) return;

        // 1. Thanh lọc kỳ trên Header
        Control[] headerBar = [btn_KyHomNay, btn_Ky7Ngay, btn_KyThangNay, btn_KyTatCa, dp_TuNgay, dp_DenNgay, btn_TaiBaoCao, btn_InBaoCao, btn_XuatCsv];
        int hIdx = Array.FindIndex(headerBar, c => c.IsKeyboardFocusWithin);
        if (hIdx >= 0)
        {
            if (e.Key == Key.Down)
            {
                if (headerBar[hIdx] is DatePicker activeDp) ChuanHoaNgayDatePicker(activeDp, datConTroCuoi: false);
                if (tab_BaoCao.SelectedItem is TabItem active) active.Focus();
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                {
                    if (e.Key == Key.Left && tb.CaretIndex > 0) return;
                    if (e.Key == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                }
                Control? ke = TimControlHopLe(headerBar, hIdx, e.Key == Key.Left ? -1 : 1);
                if (headerBar[hIdx] is DatePicker activeDp) ChuanHoaNgayDatePicker(activeDp, datConTroCuoi: ke is null);
                if (ke is not null) { FocusControl(ke); e.Handled = true; }
            }
            else if (e.Key == Key.Enter && headerBar[hIdx] is DatePicker dp)
            {
                ChuanHoaNgayDatePicker(dp, datConTroCuoi: true);
                e.Handled = true;
            }
            return;
        }

        // 2. Thanh TabHeader
        TabItem[] tabs = [tab_PnL, tab_LaiHoaDon, tab_TopVaTonKho, tab_KiemToan];
        int tabIdx = Array.FindIndex(tabs, t => t.IsFocused);
        if (tabIdx >= 0)
        {
            if (e.Key == Key.Up)
            {
                btn_KyHomNay.Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Left && tabIdx > 0)
            {
                tab_BaoCao.SelectedIndex = tabIdx - 1;
                tabs[tabIdx - 1].Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Right && tabIdx < tabs.Length - 1)
            {
                tab_BaoCao.SelectedIndex = tabIdx + 1;
                tabs[tabIdx + 1].Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Down)
            {
                FocusNoiDungDauTabHienTai();
                e.Handled = true;
            }
            return;
        }

        // 3. Từng Tab cụ thể
        if (tab_BaoCao.SelectedItem == tab_PnL)
        {
            if (dg_PnLNgay.IsKeyboardFocusWithin)
            {
                int cur = dg_PnLNgay.SelectedIndex;
                if (e.Key == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_PnLNgay, cur - 1);
                    else tab_PnL.Focus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Down && cur < dg_PnLNgay.Items.Count - 1)
                {
                    FocusDataGridRow(dg_PnLNgay, cur + 1);
                    e.Handled = true;
                }
                return;
            }
        }
        else if (tab_BaoCao.SelectedItem == tab_LaiHoaDon)
        {
            Control[] bar = [txt_TimLaiHD, cbo_LocLoaiDonLai];
            int idx = Array.FindIndex(bar, c => c.IsKeyboardFocusWithin);
            if (idx >= 0)
            {
                if (e.Key == Key.Up) { tab_LaiHoaDon.Focus(); e.Handled = true; }
                else if (e.Key == Key.Down && dg_LaiHoaDon.Items.Count > 0)
                {
                    FocusDataGridRow(dg_LaiHoaDon, Math.Max(0, dg_LaiHoaDon.SelectedIndex));
                    e.Handled = true;
                }
                else if (e.Key is Key.Left or Key.Right)
                {
                    if (FocusControlNgang(bar, idx, e.Key)) e.Handled = true;
                }
                else if (e.Key == Key.Enter && bar[idx] is ComboBox combo)
                {
                    combo.IsDropDownOpen = true;
                    e.Handled = true;
                }
                return;
            }

            if (dg_LaiHoaDon.IsKeyboardFocusWithin)
            {
                int cur = dg_LaiHoaDon.SelectedIndex;
                if (e.Key == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_LaiHoaDon, cur - 1);
                    else FocusControl(txt_TimLaiHD);
                    e.Handled = true;
                }
                else if (e.Key == Key.Down && cur < dg_LaiHoaDon.Items.Count - 1)
                {
                    FocusDataGridRow(dg_LaiHoaDon, cur + 1);
                    e.Handled = true;
                }
                return;
            }
        }
        else if (tab_BaoCao.SelectedItem == tab_TopVaTonKho)
        {
            if (txt_TimTopSP.IsKeyboardFocusWithin)
            {
                if (e.Key == Key.Up) { tab_TopVaTonKho.Focus(); e.Handled = true; }
                else if (e.Key == Key.Down)
                {
                    if (dg_TopSanPham.Items.Count > 0) FocusDataGridRow(dg_TopSanPham, Math.Max(0, dg_TopSanPham.SelectedIndex));
                    else if (dg_TonTheoNhom.Items.Count > 0) FocusDataGridRow(dg_TonTheoNhom, Math.Max(0, dg_TonTheoNhom.SelectedIndex));
                    e.Handled = true;
                }
                return;
            }

            if (dg_TopSanPham.IsKeyboardFocusWithin)
            {
                int cur = dg_TopSanPham.SelectedIndex;
                if (e.Key == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_TopSanPham, cur - 1);
                    else FocusControl(txt_TimTopSP);
                    e.Handled = true;
                }
                else if (e.Key == Key.Down)
                {
                    if (cur < dg_TopSanPham.Items.Count - 1) FocusDataGridRow(dg_TopSanPham, cur + 1);
                    else if (dg_TonTheoNhom.Items.Count > 0) FocusDataGridRow(dg_TonTheoNhom, Math.Max(0, dg_TonTheoNhom.SelectedIndex));
                    e.Handled = true;
                }
                return;
            }

            if (dg_TonTheoNhom.IsKeyboardFocusWithin)
            {
                int cur = dg_TonTheoNhom.SelectedIndex;
                if (e.Key == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_TonTheoNhom, cur - 1);
                    else if (dg_TopSanPham.Items.Count > 0) FocusDataGridRow(dg_TopSanPham, dg_TopSanPham.Items.Count - 1);
                    else FocusControl(txt_TimTopSP);
                    e.Handled = true;
                }
                else if (e.Key == Key.Down && cur < dg_TonTheoNhom.Items.Count - 1)
                {
                    FocusDataGridRow(dg_TonTheoNhom, cur + 1);
                    e.Handled = true;
                }
                return;
            }
        }
        else if (tab_BaoCao.SelectedItem == tab_KiemToan)
        {
            if (btn_ChayKiemToan.IsFocused)
            {
                if (e.Key == Key.Up) { tab_KiemToan.Focus(); e.Handled = true; }
                else if (e.Key == Key.Down && dg_KiemToan.Items.Count > 0)
                {
                    FocusDataGridRow(dg_KiemToan, Math.Max(0, dg_KiemToan.SelectedIndex));
                    e.Handled = true;
                }
                return;
            }

            if (dg_KiemToan.IsKeyboardFocusWithin)
            {
                int cur = dg_KiemToan.SelectedIndex;
                if (e.Key == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_KiemToan, cur - 1);
                    else btn_ChayKiemToan.Focus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Down && cur < dg_KiemToan.Items.Count - 1)
                {
                    FocusDataGridRow(dg_KiemToan, cur + 1);
                    e.Handled = true;
                }
                return;
            }
        }

        // 4. Fallback khi mất focus trong tab
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down && Keyboard.FocusedElement is not TextBox)
        {
            FocusNoiDungDauTabHienTai();
            e.Handled = true;
        }
    }

    // ==================== VIEW MODELS ====================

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
        public string MauChuTomTat { get; set; } = "#0F172A";
        public GridLength TyLeDoanhThu { get; set; } = new(0, GridUnitType.Star);
        public GridLength PhanConLaiDoanhThu { get; set; } = new(1, GridUnitType.Star);
        public GridLength TyLeLoiNhuan { get; set; } = new(0, GridUnitType.Star);
        public GridLength PhanConLaiLoiNhuan { get; set; } = new(1, GridUnitType.Star);
        public string MauThanhLai { get; set; } = "#10B981";
        public string ToolTipChiTiet { get; set; } = string.Empty;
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
        public string MauLoiNhuan => LoiNhuanGop >= 0m ? "#16A34A" : "#DC2626";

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
