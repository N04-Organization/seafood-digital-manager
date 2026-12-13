using System.Collections.ObjectModel;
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

public partial class ucThuMua : UserControl
{
    private const int SoNgayNhapBuToiDa = 7;

    private static readonly Brush WarningBorderBrush = TaoBrushDongBang(217, 119, 6);
    private static readonly Brush WarningBgBrush = TaoBrushDongBang(255, 251, 235);
    private static readonly Brush QuyenChuBgBrush = TaoBrushDongBang(241, 245, 249);
    private static readonly Brush QuyenChuFgBrush = TaoBrushDongBang(51, 65, 85);
    private static readonly Brush QuyenNvBgBrush = TaoBrushDongBang(254, 249, 195);
    private static readonly Brush QuyenNvFgBrush = TaoBrushDongBang(146, 64, 14);

    private static Brush TaoBrushDongBang(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private readonly ObservableCollection<ChiTietThuMuaItem> _dsChiTiet = new();
    private List<MatHangThuMuaOption> _dsMatHangOptions = new();
    private List<PhieuThuMuaRowView> _dsLichSuPhieu = new();
    private decimal _tongTienPhieu;
    private bool _dangNapBoLoc;
    private bool _dangLuuPhieu;
    private bool _dangHuyPhieuCu;
    private int _phienBanDaNap = -1;

    public ucThuMua()
    {
        InitializeComponent();
        dg_Thumua.ItemsSource = _dsChiTiet;
        PreviewKeyDown += UcThuMua_PreviewKeyDown;
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        ApDungPhanQuyenHienThi();
        if (pnl_Lapphieu.IsEnabled)
        {
            chk_NhapBuNgayCu.IsChecked = false;
            CapNhatTrangThaiNhapBu();
        }
        else
        {
            dtp_NgayMua.DisplayDateStart = DateTime.Today.AddDays(-SoNgayNhapBuToiDa);
            dtp_NgayMua.DisplayDateEnd = DateTime.Today;
        }
        txt_Maphieu.Text = "(Tự động sinh PTM...)";

        if (cbo_HinhThucTT.ItemsSource is null)
        {
            cbo_HinhThucTT.ItemsSource = new List<KeyValuePair<string, string>>
            {
                new(PaymentMethods.TienMat, "Tiền mặt"),
                new(PaymentMethods.ChuyenKhoan, "Chuyển khoản"),
                new(PaymentMethods.GhiNo, "Ghi nợ NCC")
            };
            cbo_HinhThucTT.DisplayMemberPath = "Value";
            cbo_HinhThucTT.SelectedValuePath = "Key";
            cbo_HinhThucTT.SelectedIndex = 0;
        }

        if (_dsChiTiet.Count == 0 && pnl_Lapphieu.IsEnabled)
        {
            pnl_Chitiet.IsEnabled = false;
            pnl_ThanhToan.IsEnabled = false;
            btn_HuyPhieu.IsEnabled = false;
            btn_Hoanthanhphieu.IsEnabled = false;
            btn_Lap.IsDefault = true;
            btn_Them.IsDefault = false;
        }
        else
        {
            pnl_ThanhToan.IsEnabled = pnl_Chitiet.IsEnabled;
        }

        CapNhatTongKetPhieuHienTai();
        CapNhatPlaceholderDonGia();
        if (_phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
        {
            NapDanhSachNhaCungCap();
            NapDanhSachMatHang();
            await TaiLichSuPhieuTuApiAsync();
        }

        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (tab_ThuMua.SelectedItem == tab_LapPhieu)
                (pnl_Lapphieu.IsEnabled ? (Control)cbo_Thuonglai : cbo_MatHang).Focus();
            else
                tab_LichSuPhieu.Focus();
        });
    }

    private void ApDungPhanQuyenHienThi()
    {
        bool laChu = SessionContext.IsOwner;
        chk_NhapBuNgayCu.Visibility = laChu ? Visibility.Visible : Visibility.Collapsed;
        btn_HuyPhieuCu.Visibility = laChu ? Visibility.Visible : Visibility.Collapsed;

        bd_QuyenThuMua.Background = laChu ? QuyenChuBgBrush : QuyenNvBgBrush;
        lbl_QuyenThuMua.Foreground = laChu ? QuyenChuFgBrush : QuyenNvFgBrush;
        lbl_QuyenThuMua.Text = laChu ? "Quyền: Chủ sở hữu" : "Quyền: Nhân viên (Lập phiếu & In)";
        lbl_PhuDeThuMua.Text = laChu
            ? "Lập phiếu nhập từ thương lái / hộ nuôi, tự động cập nhật tồn kho bể, giá vốn bình quân & công nợ nhà cung cấp."
            : "Lập phiếu nhập từ thương lái / hộ nuôi, tự động cập nhật tồn kho bể & công nợ nhà cung cấp.";
    }

    private void KpiThuMua_Click(object sender, MouseButtonEventArgs e)
    {
        tab_ThuMua.SelectedItem = tab_LichSuPhieu;
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () => FocusControl(txt_TimPhieu));
    }

    private void NapDanhSachNhaCungCap(int? chonMaNcc = null)
    {
        int? cu = chonMaNcc ?? (cbo_Thuonglai.SelectedValue as int?);
        List<NhaCungCapDto> dsNcc = KhoDuLieuChung.DsNhaCungCap.ToList();
        cbo_Thuonglai.ItemsSource = dsNcc;
        if (dsNcc.Count > 0)
        {
            if (cu.HasValue && dsNcc.Any(x => x.MaNCC == cu.Value))
                cbo_Thuonglai.SelectedValue = cu.Value;
            else
                cbo_Thuonglai.SelectedIndex = 0;
        }

        _dangNapBoLoc = true;
        string? locCu = cbo_LocThuongLai.SelectedItem as string;
        List<string> dsLoc = ["Tất cả thương lái", .. dsNcc.Select(x => x.TenNCC)];
        cbo_LocThuongLai.ItemsSource = dsLoc;
        cbo_LocThuongLai.SelectedItem = locCu is not null && dsLoc.Contains(locCu) ? locCu : dsLoc[0];
        _dangNapBoLoc = false;
    }

    private void NapDanhSachMatHang()
    {
        int? maDangChon = (cbo_MatHang.SelectedItem as MatHangThuMuaOption)?.MaMH;

        _dsMatHangOptions = KhoDuLieuChung.LayDanhSachSanPhamPOS()
            .Select(sp => new MatHangThuMuaOption
            {
                MaMH = sp.MaMH,
                MaSKU = sp.MaSKU,
                TenMH = sp.TenSKU,
                GiaThuMuaGoiY = sp.GiaThuMua > 0m ? sp.GiaThuMua : 0m
            })
            .ToList();

        cbo_MatHang.ItemsSource = _dsMatHangOptions;
        if (_dsMatHangOptions.Count > 0)
        {
            MatHangThuMuaOption? khop = _dsMatHangOptions.FirstOrDefault(x => x.MaMH == maDangChon);
            cbo_MatHang.SelectedItem = khop ?? _dsMatHangOptions[0];
        }
    }

    private async Task TaiLichSuPhieuTuApiAsync()
    {
        try
        {
            List<PhieuThuMuaSummaryDto> ds = await ApiClient.Instance.GetProcurementsAsync();
            _dsLichSuPhieu = ds.Select(p => new PhieuThuMuaRowView(p)).ToList();

            List<PhieuThuMuaRowView> hoanTat = _dsLichSuPhieu.Where(p => !p.DaHuy).ToList();
            lbl_KpiSoPhieu.Text = $"{hoanTat.Count} phiếu hoàn tất";
            lbl_KpiTongChi.Text = $"Tổng chi: {hoanTat.Sum(p => p.TongTien):N0} đ";
            lbl_KpiCongNo.Text = $"Còn nợ NCC: {hoanTat.Sum(p => p.ConNo):N0} đ";

            ApDungLocLichSu();
            _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
        }
        catch (Exception ex)
        {
            lbl_TieuDeChiTietLichSu.Text = $"Không tải được lịch sử phiếu: {ex.Message}";
        }
    }

    private void ApDungLocLichSu()
    {
        string tuKhoa = txt_TimPhieu.Text.Trim();
        string? thuongLai = cbo_LocThuongLai.SelectedItem as string;

        IEnumerable<PhieuThuMuaRowView> query = _dsLichSuPhieu;
        if (!string.IsNullOrWhiteSpace(thuongLai) && thuongLai != "Tất cả thương lái")
            query = query.Where(p => string.Equals(p.TenNCC, thuongLai, StringComparison.OrdinalIgnoreCase));

        if (chk_ChiNhapBu.IsChecked == true)
            query = query.Where(p => p.LaNhapBu);

        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            query = query.Where(p =>
                p.SoPhieu.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                p.TenNCC.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                p.NgayNhapHienThi.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase));
        }

        List<PhieuThuMuaRowView> ketQua = query.OrderByDescending(p => p.NgayNhap).ToList();
        dg_LichSuPhieu.ItemsSource = ketQua;
        bd_TrongLichSuPhieu.Visibility = ketQua.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        if (ketQua.Count > 0)
        {
            dg_LichSuPhieu.SelectedIndex = 0;
        }
        else
        {
            dg_ChiTietLichSu.ItemsSource = null;
            lbl_TieuDeChiTietLichSu.Text = "Chưa có phiếu thu mua phù hợp.";
        }
    }

    private void cbo_MatHang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (cbo_MatHang.SelectedItem is MatHangThuMuaOption opt)
        {
            txt_DonGiaNhap.Text = opt.GiaThuMuaGoiY > 0m
                ? opt.GiaThuMuaGoiY.ToString("0", CultureInfo.InvariantCulture)
                : string.Empty;
        }
        CapNhatPlaceholderDonGia();
    }

    private void txt_DonGiaNhap_TextChanged(object sender, TextChangedEventArgs e)
        => CapNhatPlaceholderDonGia();

    private void CapNhatPlaceholderDonGia()
    {
        if (lbl_PlaceholderDonGia is not null)
        {
            lbl_PlaceholderDonGia.Visibility = string.IsNullOrEmpty(txt_DonGiaNhap.Text)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }

    private void cbo_HinhThucTT_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        string? httt = cbo_HinhThucTT.SelectedValue as string;
        if (httt == PaymentMethods.GhiNo)
        {
            txt_DaThanhToan.Text = "0";
            txt_DaThanhToan.IsReadOnly = true;
        }
        else
        {
            txt_DaThanhToan.IsReadOnly = false;
            txt_DaThanhToan.Text = _tongTienPhieu.ToString("0", CultureInfo.InvariantCulture);
        }
    }

    private void SoThapPhan_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (sender is not TextBox tb) return;
        string next = tb.Text.Insert(tb.CaretIndex, e.Text);
        bool hopLe = e.Text.All(ch => char.IsDigit(ch) || ch == '.' || ch == ',');
        if (!hopLe || next.Count(ch => ch == '.' || ch == ',') > 1)
            e.Handled = true;
    }

    private void SoNguyen_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!e.Text.All(char.IsDigit))
            e.Handled = true;
    }

    private void CapNhatTrangThaiNhapBu(bool tuDongChonHomQua = false)
    {
        dtp_NgayMua.DisplayDateStart = DateTime.Today.AddDays(-SoNgayNhapBuToiDa);
        dtp_NgayMua.DisplayDateEnd = DateTime.Today;

        bool dangNhapBu = SessionContext.IsOwner && chk_NhapBuNgayCu.IsChecked == true;
        if (dangNhapBu)
        {
            dtp_NgayMua.IsEnabled = true;
            if (tuDongChonHomQua && (!dtp_NgayMua.SelectedDate.HasValue || dtp_NgayMua.SelectedDate.Value.Date == DateTime.Today))
            {
                DateTime homQua = DateTime.Today.AddDays(-1);
                dtp_NgayMua.SelectedDate = homQua;
                dtp_NgayMua.DisplayDate = homQua;
            }
            dtp_NgayMua.BorderBrush = WarningBorderBrush;
            dtp_NgayMua.BorderThickness = new Thickness(1.5);
            dtp_NgayMua.Background = WarningBgBrush;
        }
        else
        {
            dtp_NgayMua.IsEnabled = false;
            dtp_NgayMua.SelectedDate = DateTime.Today;
            dtp_NgayMua.DisplayDate = DateTime.Today;
            dtp_NgayMua.ClearValue(BorderBrushProperty);
            dtp_NgayMua.ClearValue(BorderThicknessProperty);
            dtp_NgayMua.ClearValue(BackgroundProperty);
        }
    }

    private void chk_NhapBuNgayCu_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;

        bool batNhapBu = chk_NhapBuNgayCu.IsChecked == true;
        CapNhatTrangThaiNhapBu(tuDongChonHomQua: batNhapBu);

        if (batNhapBu && SessionContext.IsOwner && pnl_Lapphieu.IsEnabled)
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () => FocusControl(dtp_NgayMua));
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

    private void dtp_NgayMua_SelectedDateChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (dtp_NgayMua.IsKeyboardFocusWithin)
            DatConTroCuoiDatePicker(dtp_NgayMua);
    }

    private void dtp_NgayMua_DateValidationError(object sender, DatePickerDateValidationErrorEventArgs e)
    {
        if (TryParseNgayNhanh(e.Text, out DateTime ngay))
        {
            bool trongGioiHan = (!dtp_NgayMua.DisplayDateStart.HasValue || ngay >= dtp_NgayMua.DisplayDateStart.Value.Date)
                             && (!dtp_NgayMua.DisplayDateEnd.HasValue || ngay <= dtp_NgayMua.DisplayDateEnd.Value.Date);
            if (trongGioiHan)
            {
                dtp_NgayMua.SelectedDate = ngay;
                dtp_NgayMua.DisplayDate = ngay;
                e.ThrowException = false;
                DatConTroCuoiDatePicker(dtp_NgayMua);
            }
        }
    }

    private static bool TryParseNgayNhanh(string? input, out DateTime result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(input)) return false;

        string s = input.Trim();
        string[] formats = ["ddMMyyyy", "dMyyyy", "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy", "dd.MM.yyyy", "d.M.yyyy"];
        return DateTime.TryParseExact(s, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
    }

    private static void ChuanHoaNgayDatePicker(DatePicker dp, bool datConTroCuoi = true)
    {
        TextBox? dpTb = dp.Template?.FindName("PART_TextBox", dp) as TextBox;
        string? raw = dpTb is not null ? dpTb.Text : dp.Text;

        if (TryParseNgayNhanh(raw, out DateTime ngay))
        {
            bool trongGioiHan = (!dp.DisplayDateStart.HasValue || ngay >= dp.DisplayDateStart.Value.Date)
                             && (!dp.DisplayDateEnd.HasValue || ngay <= dp.DisplayDateEnd.Value.Date);
            if (trongGioiHan)
            {
                if (dp.SelectedDate != ngay)
                {
                    dp.SelectedDate = ngay;
                    dp.DisplayDate = ngay;
                }
                else if (dpTb is not null)
                {
                    string formatted = ngay.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                    if (!string.Equals(dpTb.Text, formatted, StringComparison.Ordinal))
                        dpTb.Text = formatted;
                }
            }
        }

        if (datConTroCuoi)
            DatConTroCuoiDatePicker(dp);
    }

    // Thêm nhanh Thương lái / Hộ nuôi mới trực tiếp vào SQL Server
    private async void btn_ThemNhanhNCC_Click(object sender, RoutedEventArgs e)
    {
        Window dlg = new()
        {
            Title = "Thêm nhanh Thương lái / Hộ nuôi",
            Width = 420,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Owner = Window.GetWindow(this),
            Background = System.Windows.Media.Brushes.White
        };

        StackPanel sp = new() { Margin = new Thickness(20) };
        sp.Children.Add(new TextBlock { Text = "Tên thương lái / Hộ nuôi *", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        TextBox txtTen = new() { Height = 32, Padding = new Thickness(8, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) };
        sp.Children.Add(txtTen);

        sp.Children.Add(new TextBlock { Text = "Phân loại", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        ComboBox cboLoai = new()
        {
            Height = 32,
            Margin = new Thickness(0, 0, 0, 10),
            DisplayMemberPath = "Value",
            SelectedValuePath = "Key",
            ItemsSource = new List<KeyValuePair<string, string>>
            {
                new("ThuongLai", "Thương lái"),
                new("HoNuoi", "Hộ nuôi")
            },
            SelectedIndex = 0
        };
        sp.Children.Add(cboLoai);

        sp.Children.Add(new TextBlock { Text = "Số điện thoại", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        TextBox txtSdt = new() { Height = 32, Padding = new Thickness(8, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) };
        sp.Children.Add(txtSdt);

        sp.Children.Add(new TextBlock { Text = "Địa chỉ", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
        TextBox txtDiaChi = new() { Height = 32, Padding = new Thickness(8, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 16) };
        sp.Children.Add(txtDiaChi);

        StackPanel nutBar = new() { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        Button btnHuy = new() { Content = "Hủy", Width = 80, Height = 32, Margin = new Thickness(0, 0, 8, 0), IsCancel = true };
        Button btnLuu = new() { Content = "Lưu mới", Width = 96, Height = 32, IsDefault = true };
        btnLuu.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtTen.Text))
            {
                MessageBox.Show("Vui lòng nhập tên Thương lái / Hộ nuôi.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtTen.Focus();
                return;
            }
            dlg.DialogResult = true;
        };
        nutBar.Children.Add(btnHuy);
        nutBar.Children.Add(btnLuu);
        sp.Children.Add(nutBar);
        dlg.Content = sp;
        dlg.Loaded += (_, _) => txtTen.Focus();

        if (dlg.ShowDialog() != true) return;

        try
        {
            SaveNhaCungCapRequest req = new(
                MaNCC: null,
                TenNCC: txtTen.Text.Trim(),
                LoaiNCC: cboLoai.SelectedValue as string ?? "ThuongLai",
                SoDienThoai: string.IsNullOrWhiteSpace(txtSdt.Text) ? null : txtSdt.Text.Trim(),
                DiaChi: string.IsNullOrWhiteSpace(txtDiaChi.Text) ? null : txtDiaChi.Text.Trim(),
                SoTaiKhoan: null,
                NganHang: null,
                TrangThai: true);

            CreatedIdResponse res = await ApiClient.Instance.SaveSupplierAsync(req);
            await KhoDuLieuChung.NapTuApiAsync();
            NapDanhSachNhaCungCap(res.Id);
            _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
            MessageBox.Show($"Đã thêm mới \"{req.TenNCC}\" và chọn sẵn vào phiếu!", "Thành công", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể thêm thương lái", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void btn_Lap_Click(object sender, RoutedEventArgs e)
    {
        if (cbo_Thuonglai.SelectedItem is not NhaCungCapDto)
        {
            MessageBox.Show("Vui lòng chọn Nhà cung cấp / Thương lái trước khi lập phiếu!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            cbo_Thuonglai.Focus();
            return;
        }

        if (SessionContext.IsOwner && chk_NhapBuNgayCu.IsChecked == true)
        {
            string? rawNgay = dtp_NgayMua.Template?.FindName("PART_TextBox", dtp_NgayMua) is TextBox dpTb
                ? dpTb.Text
                : dtp_NgayMua.Text;

            if (!TryParseNgayNhanh(rawNgay, out DateTime ngayNhap)
                || ngayNhap.Date > DateTime.Today
                || ngayNhap.Date < DateTime.Today.AddDays(-SoNgayNhapBuToiDa))
            {
                MessageBox.Show(
                    $"Ngày nhập bù không hợp lệ!\nChỉ được chọn từ {DateTime.Today.AddDays(-SoNgayNhapBuToiDa):dd/MM/yyyy} đến {DateTime.Today:dd/MM/yyyy}.",
                    "Ngày nhập bù không hợp lệ",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                FocusControl(dtp_NgayMua);
                return;
            }

            ChuanHoaNgayDatePicker(dtp_NgayMua, datConTroCuoi: false);
        }

        pnl_Lapphieu.IsEnabled = false;
        pnl_Chitiet.IsEnabled = true;
        pnl_ThanhToan.IsEnabled = true;
        btn_HuyPhieu.IsEnabled = true;
        btn_Lap.IsDefault = false;
        btn_Them.IsDefault = true;
        cbo_MatHang.Focus();
    }

    private void btn_Them_Click(object sender, RoutedEventArgs e)
    {
        if (cbo_MatHang.SelectedItem is not MatHangThuMuaOption sp)
        {
            MessageBox.Show("Vui lòng chọn mặt hàng!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            cbo_MatHang.Focus();
            return;
        }

        if (!TinhGiaPOSBLL.TryParseSoLuongKg(txt_Soluong.Text, out decimal soLuong))
        {
            MessageBox.Show("Số lượng (kg) phải là số dương (tối đa 3 chữ số thập phân)!", "Lỗi nhập liệu", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_Soluong.Focus();
            return;
        }

        string cleanGia = new(txt_DonGiaNhap.Text.Where(char.IsDigit).ToArray());
        if (!decimal.TryParse(cleanGia, NumberStyles.Integer, CultureInfo.InvariantCulture, out decimal donGia) || donGia <= 0m)
        {
            MessageBox.Show("Đơn giá thu mua phải lớn hơn 0!", "Lỗi nhập liệu", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_DonGiaNhap.Focus();
            return;
        }

        // Tránh trùng MaMH trong cùng phiếu thu mua (SQL Server chặn 50022)
        ChiTietThuMuaItem? daCo = _dsChiTiet.FirstOrDefault(x => x.MaMHId == sp.MaMH);
        if (daCo is not null)
        {
            decimal slMoi = Math.Round(daCo.SoLuongDecimal + soLuong, 3);
            decimal thanhTienMoi = Math.Round(slMoi * donGia, 0, MidpointRounding.AwayFromZero);
            daCo.SoLuongDecimal = slMoi;
            daCo.DonGiaDecimal = donGia;
            daCo.ThanhTienDecimal = thanhTienMoi;
            daCo.Soluong = (double)slMoi;
            daCo.Giabanngay = donGia.ToString("N0");
            daCo.Thanhtien = thanhTienMoi.ToString("N0");
            dg_Thumua.Items.Refresh();
        }
        else
        {
            decimal thanhTien = Math.Round(soLuong * donGia, 0, MidpointRounding.AwayFromZero);
            _dsChiTiet.Add(new ChiTietThuMuaItem
            {
                STT = _dsChiTiet.Count + 1,
                MaMHId = sp.MaMH,
                MaMH = sp.MaSKU,
                TenMH = sp.TenMH,
                SoLuongDecimal = soLuong,
                DonGiaDecimal = donGia,
                ThanhTienDecimal = thanhTien,
                Soluong = (double)soLuong,
                Giabanngay = donGia.ToString("N0"),
                Thanhtien = thanhTien.ToString("N0")
            });
        }

        CapNhatTongKetPhieuHienTai();
        txt_Soluong.Clear();
        cbo_MatHang.Focus();
    }

    private void CapNhatTongKetPhieuHienTai()
    {
        for (int i = 0; i < _dsChiTiet.Count; i++)
            _dsChiTiet[i].STT = i + 1;

        _tongTienPhieu = _dsChiTiet.Sum(x => x.ThanhTienDecimal);
        decimal tongKg = _dsChiTiet.Sum(x => x.SoLuongDecimal);

        lbl_TongTrongLuong.Text = $"{tongKg:0.###} kg ({_dsChiTiet.Count} mặt hàng)";
        lbl_TongTienPhieu.Text = $"{_tongTienPhieu:N0} đ";
        lbl_TrongDanhSach.Visibility = _dsChiTiet.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        btn_Hoanthanhphieu.IsEnabled = _dsChiTiet.Count > 0;

        string? httt = cbo_HinhThucTT.SelectedValue as string;
        txt_DaThanhToan.Text = httt == PaymentMethods.GhiNo
            ? "0"
            : _tongTienPhieu.ToString("0", CultureInfo.InvariantCulture);
    }

    private void btn_XoaDong_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: ChiTietThuMuaItem item })
        {
            XoaDongChiTiet(item);
            e.Handled = true;
        }
    }

    private void XoaDongChiTiet(ChiTietThuMuaItem item)
    {
        int oldIdx = dg_Thumua.SelectedIndex;
        _dsChiTiet.Remove(item);
        CapNhatTongKetPhieuHienTai();
        dg_Thumua.Items.Refresh();

        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (dg_Thumua.Items.Count > 0 && oldIdx >= 0)
                FocusDataGridRow(dg_Thumua, Math.Clamp(oldIdx, 0, dg_Thumua.Items.Count - 1));
            else if (pnl_Chitiet.IsEnabled)
                FocusControl(cbo_MatHang);
            else if (pnl_Lapphieu.IsEnabled)
                FocusControl(cbo_Thuonglai);
        });
    }

    private void btn_HuyPhieu_Click(object sender, RoutedEventArgs e)
    {
        if (_dsChiTiet.Count > 0)
        {
            MessageBoxResult xn = MessageBox.Show(
                "Bạn có chắc muốn hủy phiếu đang lập?\nDữ liệu tạm sẽ bị xóa và không lưu vào hệ thống.",
                "Xác nhận hủy phiếu",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (xn != MessageBoxResult.Yes) return;
        }

        DatLaiFormLapPhieu();
        cbo_Thuonglai.Focus();
    }

    private void DatLaiFormLapPhieu()
    {
        txt_Maphieu.Text = "(Tự động sinh PTM...)";
        txt_GhiChuThuMua.Clear();
        txt_Soluong.Clear();
        _dsChiTiet.Clear();
        _tongTienPhieu = 0m;
        txt_DaThanhToan.Text = "0";

        pnl_Lapphieu.IsEnabled = true;
        pnl_Chitiet.IsEnabled = false;
        pnl_ThanhToan.IsEnabled = false;
        btn_HuyPhieu.IsEnabled = false;
        btn_Hoanthanhphieu.IsEnabled = false;
        btn_Them.IsDefault = false;
        btn_Lap.IsDefault = true;

        chk_NhapBuNgayCu.IsChecked = false;
        CapNhatTrangThaiNhapBu();

        CapNhatTongKetPhieuHienTai();
        CapNhatPlaceholderDonGia();
    }

    private static string TenHinhThucTT(string httt) => httt switch
    {
        PaymentMethods.TienMat => "Tiền mặt",
        PaymentMethods.ChuyenKhoan => "Chuyển khoản",
        PaymentMethods.GhiNo => "Ghi nợ NCC",
        _ => httt
    };

    private async void btn_Hoanthanhphieu_Click(object sender, RoutedEventArgs e)
    {
        if (_dangLuuPhieu) return;

        if (_dsChiTiet.Count == 0)
        {
            MessageBox.Show("Phiếu thu mua chưa có mặt hàng nào để lưu!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (cbo_Thuonglai.SelectedItem is not NhaCungCapDto ncc)
        {
            MessageBox.Show("Vui lòng chọn nhà cung cấp!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string httt = cbo_HinhThucTT.SelectedValue as string ?? PaymentMethods.TienMat;
        string cleanDaTT = new(txt_DaThanhToan.Text.Where(char.IsDigit).ToArray());
        decimal daThanhToan = 0m;
        if (httt == PaymentMethods.GhiNo)
        {
            daThanhToan = 0m;
        }
        else
        {
            if (!string.IsNullOrEmpty(cleanDaTT) && !decimal.TryParse(cleanDaTT, NumberStyles.Integer, CultureInfo.InvariantCulture, out daThanhToan))
            {
                MessageBox.Show("Số tiền trả ngay quá lớn hoặc không hợp lệ!", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
                txt_DaThanhToan.Focus();
                return;
            }

            if (daThanhToan <= 0m)
            {
                MessageBox.Show(
                    "Hình thức thanh toán \"Tiền mặt\" hoặc \"Chuyển khoản\" yêu cầu Số tiền trả ngay lớn hơn 0 đ.\nNếu chưa thanh toán ngay (0 đ), vui lòng chọn hình thức \"Ghi nợ NCC\".",
                    "Hình thức thanh toán chưa khớp",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                cbo_HinhThucTT.Focus();
                return;
            }
        }

        if (daThanhToan > _tongTienPhieu)
        {
            MessageBox.Show($"Số tiền trả ngay ({daThanhToan:N0} đ) không được vượt quá tổng tiền phiếu ({_tongTienPhieu:N0} đ)!",
                "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_DaThanhToan.Focus();
            return;
        }

        decimal conNo = _tongTienPhieu - daThanhToan;
        string tenHttt = TenHinhThucTT(httt);

        bool laNhapBu = SessionContext.IsOwner
                     && chk_NhapBuNgayCu.IsChecked == true
                     && dtp_NgayMua.SelectedDate.HasValue
                     && dtp_NgayMua.SelectedDate.Value.Date < DateTime.Today;

        DateTime? ngayChon = null;
        string? ghiChuGuiApi = string.IsNullOrWhiteSpace(txt_GhiChuThuMua.Text) ? null : txt_GhiChuThuMua.Text.Trim();

        if (laNhapBu)
        {
            DateTime ngayBu = dtp_NgayMua.SelectedDate!.Value.Date;
            if (ngayBu > DateTime.Today || ngayBu < DateTime.Today.AddDays(-SoNgayNhapBuToiDa))
            {
                MessageBox.Show(
                    $"Chỉ được nhập bù phiếu thu mua trong vòng {SoNgayNhapBuToiDa} ngày gần nhất ({DateTime.Today.AddDays(-SoNgayNhapBuToiDa):dd/MM/yyyy} – {DateTime.Today:dd/MM/yyyy})!",
                    "Ngày không hợp lệ",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                FocusControl(dtp_NgayMua);
                return;
            }

            if (string.IsNullOrWhiteSpace(ghiChuGuiApi))
            {
                MessageBox.Show(
                    $"Bạn đang nhập bù phiếu cho ngày {ngayBu:dd/MM/yyyy}.\nVui lòng nhập lý do ngắn vào ô \"Ghi chú phiếu thu mua\" để phục vụ kiểm toán.",
                    "Thiếu lý do nhập bù",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                FocusControl(txt_GhiChuThuMua);
                return;
            }

            if (MessageBox.Show(
                    $"XÁC NHẬN NHẬP BÙ NGÀY CŨ cho [{ncc.TenNCC}]?\n• Ngày ghi nhận phiếu: {ngayBu:dd/MM/yyyy} (lập thực tế lúc {DateTime.Now:dd/MM/yyyy HH:mm})\n• Tổng giá trị: {_tongTienPhieu:N0} đ\n• Thanh toán ngay: {daThanhToan:N0} đ ({tenHttt})\n• Còn nợ NCC: {conNo:N0} đ\n• Lý do: {ghiChuGuiApi}\n\nHệ thống sẽ lưu phiếu theo ngày {ngayBu:dd/MM/yyyy}, tự đóng dấu kiểm toán vào ghi chú & khóa lại về ngày hôm nay.",
                    "Xác nhận Lưu & In phiếu nhập bù",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            string dauVet = $"[Nhập bù {ngayBu:dd/MM/yyyy} - lập {DateTime.Now:dd/MM/yyyy HH:mm}] {ghiChuGuiApi}";
            ghiChuGuiApi = dauVet.Length > 300 ? dauVet[..300] : dauVet;
            ngayChon = ngayBu + DateTime.Now.TimeOfDay;
        }
        else
        {
            if (MessageBox.Show(
                    $"Xác nhận lưu phiếu thu mua của [{ncc.TenNCC}]?\n• Ngày lập phiếu: {DateTime.Today:dd/MM/yyyy}\n• Tổng giá trị: {_tongTienPhieu:N0} đ\n• Thanh toán ngay: {daThanhToan:N0} đ ({tenHttt})\n• Còn nợ NCC: {conNo:N0} đ\n\nHệ thống sẽ lưu phiếu, cập nhật tồn kho bể & mở bản xem trước in phiếu.",
                    "Xác nhận Lưu & In phiếu",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }
        }

        _dangLuuPhieu = true;
        btn_Hoanthanhphieu.IsEnabled = false;
        try
        {
            CreatePhieuThuMuaRequest req = new(
                MaNCC: ncc.MaNCC,
                DaThanhToan: daThanhToan,
                HinhThucTT: httt,
                GhiChu: ghiChuGuiApi,
                ChiTiet: _dsChiTiet.Select(x => new PhieuThuMuaItemRequest(x.MaMHId, x.SoLuongDecimal, x.DonGiaDecimal)).ToList(),
                NgayNhap: ngayChon);

            CreatedVoucherResponse res = await ApiClient.Instance.CreateProcurementAsync(req);
            await KhoDuLieuChung.NapTuApiAsync();
            await TaiLichSuPhieuTuApiAsync();

            try
            {
                PhieuThuMuaDetailDto detail = await ApiClient.Instance.GetProcurementDetailAsync(res.Id);
                MoXemTruocInPhieu(detail);
            }
            catch
            {
                string boSung = SessionContext.IsOwner
                    ? "Tồn kho, giá vốn bình quân & công nợ đã được cập nhật."
                    : "Tồn kho bể & công nợ nhà cung cấp đã được cập nhật.";
                MessageBox.Show(
                    $"Đã lưu phiếu thu mua thành công!\nSố phiếu: {res.SoChungTu}\n{boSung}",
                    "Thành công",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }

            DatLaiFormLapPhieu();
            NapDanhSachMatHang();
            cbo_Thuonglai.Focus();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lập phiếu thu mua", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangLuuPhieu = false;
            btn_Hoanthanhphieu.IsEnabled = _dsChiTiet.Count > 0;
        }
    }

    private void MoXemTruocInPhieu(PhieuThuMuaDetailDto detail)
    {
        frmXemTruocPhieuThuMua popup = new(detail)
        {
            Owner = Window.GetWindow(this)
        };
        popup.ShowDialog();
    }

    // --- TAB 2: LỊCH SỬ PHIẾU THU MUA ---
    private async void tab_ThuMua_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source == tab_ThuMua && tab_ThuMua.SelectedItem == tab_LichSuPhieu && _phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
            await TaiLichSuPhieuTuApiAsync();
    }

    private void BoLocLichSu_Changed(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimPhieu.Visibility = string.IsNullOrEmpty(txt_TimPhieu.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (!_dangNapBoLoc) ApDungLocLichSu();
    }

    private void cbo_LocThuongLai_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_dangNapBoLoc) ApDungLocLichSu();
    }

    private void chk_ChiNhapBu_Changed(object sender, RoutedEventArgs e)
    {
        if (!_dangNapBoLoc) ApDungLocLichSu();
    }

    private async void btn_DatLaiLocPhieu_Click(object sender, RoutedEventArgs e)
    {
        _dangNapBoLoc = true;
        txt_TimPhieu.Text = string.Empty;
        if (cbo_LocThuongLai.Items.Count > 0) cbo_LocThuongLai.SelectedIndex = 0;
        chk_ChiNhapBu.IsChecked = false;
        _dangNapBoLoc = false;
        await TaiLichSuPhieuTuApiAsync();
    }

    private async void dg_LichSuPhieu_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_LichSuPhieu.SelectedItem is not PhieuThuMuaRowView phieu)
        {
            dg_ChiTietLichSu.ItemsSource = null;
            lbl_TieuDeChiTietLichSu.Text = "Chi tiết mặt hàng của phiếu đang chọn";
            return;
        }

        string tagBu = phieu.LaNhapBu ? "  •  [PHIẾU NHẬP BÙ]" : string.Empty;
        string ghiChuPhu = !string.IsNullOrWhiteSpace(phieu.GhiChu) ? $" — {phieu.GhiChu}" : string.Empty;
        lbl_TieuDeChiTietLichSu.Text = $"Chi tiết phiếu {phieu.SoPhieu} — {phieu.TenNCC} ({phieu.TongTienHienThi}){tagBu}{ghiChuPhu}";
        try
        {
            PhieuThuMuaDetailDto detail = await ApiClient.Instance.GetProcurementDetailAsync(phieu.MaPTM);
            if (!ReferenceEquals(dg_LichSuPhieu.SelectedItem, phieu)) return;

            dg_ChiTietLichSu.ItemsSource = detail.ChiTiet.Select((c, idx) => new ChiTietThuMuaItem
            {
                STT = idx + 1,
                MaMHId = c.MaMH,
                MaMH = c.MaSKU,
                TenMH = c.TenMH,
                SoLuongDecimal = c.SoLuong,
                DonGiaDecimal = c.DonGiaNhap,
                ThanhTienDecimal = c.ThanhTien,
                Soluong = (double)c.SoLuong,
                Giabanngay = c.DonGiaNhap.ToString("N0"),
                Thanhtien = c.ThanhTien.ToString("N0")
            }).ToList();
        }
        catch (Exception ex)
        {
            dg_ChiTietLichSu.ItemsSource = null;
            lbl_TieuDeChiTietLichSu.Text = $"Không tải được chi tiết phiếu {phieu.SoPhieu}: {ex.Message}";
        }
    }

    private async void dg_LichSuPhieu_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        await MoInPhieuDangChonAsync();
    }

    private async void btn_InLaiPhieu_Click(object sender, RoutedEventArgs e)
    {
        await MoInPhieuDangChonAsync();
    }

    private async Task MoInPhieuDangChonAsync()
    {
        if (dg_LichSuPhieu.SelectedItem is not PhieuThuMuaRowView phieu)
        {
            MessageBox.Show("Vui lòng chọn một phiếu thu mua để xem và in lại.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            PhieuThuMuaDetailDto detail = await ApiClient.Instance.GetProcurementDetailAsync(phieu.MaPTM);
            MoXemTruocInPhieu(detail);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không tải được phiếu in", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void btn_HuyPhieuCu_Click(object sender, RoutedEventArgs e)
    {
        if (_dangHuyPhieuCu) return;

        if (!SessionContext.IsOwner)
        {
            MessageBox.Show("Chỉ Chủ sở hữu mới có quyền hủy phiếu thu mua.", "Phân quyền", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (dg_LichSuPhieu.SelectedItem is not PhieuThuMuaRowView phieu)
        {
            MessageBox.Show("Vui lòng chọn một phiếu thu mua cần hủy.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (phieu.DaHuy)
        {
            MessageBox.Show($"Phiếu {phieu.SoPhieu} đã ở trạng thái Đã hủy.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (MessageBox.Show(
                $"Bạn có chắc chắn muốn hủy phiếu {phieu.SoPhieu} ({phieu.TongTienHienThi})?\nHệ thống sẽ hoàn lại tồn kho bể và công nợ nhà cung cấp.",
                "Xác nhận hủy phiếu thu mua",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        _dangHuyPhieuCu = true;
        btn_HuyPhieuCu.IsEnabled = false;
        try
        {
            await ApiClient.Instance.CancelProcurementAsync(phieu.MaPTM, "Hủy phiếu thu mua do nhập nhầm");
            await KhoDuLieuChung.NapTuApiAsync();
            await TaiLichSuPhieuTuApiAsync();
            MessageBox.Show($"Đã hủy phiếu {phieu.SoPhieu} thành công!", "Hoàn tất", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể hủy phiếu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangHuyPhieuCu = false;
            btn_HuyPhieuCu.IsEnabled = true;
        }
    }

    public bool ThuXuLyPhimEsc()
    {
        if (cbo_Thuonglai.IsDropDownOpen || cbo_MatHang.IsDropDownOpen || cbo_HinhThucTT.IsDropDownOpen
            || cbo_LocThuongLai.IsDropDownOpen || dtp_NgayMua.IsDropDownOpen)
            return false;

        if (tab_ThuMua.SelectedItem == tab_LapPhieu && pnl_Chitiet.IsEnabled)
        {
            btn_HuyPhieu_Click(btn_HuyPhieu, new RoutedEventArgs());
            return true;
        }

        return false;
    }

    // --- ĐIỀU HƯỚNG BÀN PHÍM 4 CHIỀU ---
    private static void FocusControl(Control ctrl)
    {
        ctrl.Focus();
        if (ctrl is TextBox tb)
            tb.CaretIndex = tb.Text.Length;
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

    private void UcThuMua_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        Key phim = e.Key == Key.System
            ? e.SystemKey
            : e.Key == Key.ImeProcessed
                ? e.ImeProcessedKey
                : e.Key == Key.DeadCharProcessed
                    ? e.DeadCharProcessedKey
                    : e.Key;

        ComboBox? openCombo = cbo_Thuonglai.IsDropDownOpen ? cbo_Thuonglai
                            : cbo_MatHang.IsDropDownOpen ? cbo_MatHang
                            : cbo_HinhThucTT.IsDropDownOpen ? cbo_HinhThucTT
                            : cbo_LocThuongLai.IsDropDownOpen ? cbo_LocThuongLai
                            : null;
        if (openCombo is not null)
        {
            if (phim is Key.Down or Key.Up && openCombo.Items.Count > 0)
            {
                int count = openCombo.Items.Count;
                int curItemIdx = Keyboard.FocusedElement is ComboBoxItem focusedItem
                    ? openCombo.ItemContainerGenerator.IndexFromContainer(focusedItem)
                    : Math.Max(0, openCombo.SelectedIndex);
                if (curItemIdx < 0) curItemIdx = Math.Max(0, openCombo.SelectedIndex);

                int nextIdx = phim == Key.Down
                    ? (curItemIdx + 1) % count
                    : (curItemIdx - 1 + count) % count;

                if (openCombo.ItemContainerGenerator.ContainerFromIndex(nextIdx) is ComboBoxItem nextItem)
                {
                    nextItem.BringIntoView();
                    nextItem.Focus();
                    e.Handled = true;
                }
            }
            else if (phim == Key.Enter)
            {
                if (Keyboard.FocusedElement is ComboBoxItem focusedItem)
                {
                    int idx = openCombo.ItemContainerGenerator.IndexFromContainer(focusedItem);
                    if (idx >= 0) openCombo.SelectedIndex = idx;
                }
                openCombo.IsDropDownOpen = false;
                e.Handled = true;
            }
            else if (phim is Key.Left or Key.Right)
            {
                Control[] row = openCombo == cbo_LocThuongLai
                    ? [txt_TimPhieu, cbo_LocThuongLai, chk_ChiNhapBu, btn_DatLaiLocPhieu, btn_InLaiPhieu, btn_HuyPhieuCu]
                    : openCombo == cbo_MatHang
                        ? [cbo_MatHang, txt_Soluong, txt_DonGiaNhap, btn_Them]
                        : openCombo == cbo_HinhThucTT
                            ? [cbo_HinhThucTT, txt_DaThanhToan, txt_GhiChuThuMua]
                            : [cbo_Thuonglai, btn_ThemNhanhNCC, chk_NhapBuNgayCu, dtp_NgayMua, btn_Lap];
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

        if (dtp_NgayMua.IsDropDownOpen) return;

        // Phím Esc khi đang lập phiếu (đã bấm Lập phiếu): Hủy phiếu để quay lại chọn Thương lái / làm lại từ đầu
        if (phim == Key.Escape && tab_ThuMua.SelectedItem == tab_LapPhieu && pnl_Chitiet.IsEnabled)
        {
            btn_HuyPhieu_Click(btn_HuyPhieu, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        if (phim is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter or Key.Delete))
            return;

        TabItem[] tabs = [tab_LapPhieu, tab_LichSuPhieu];
        int tabIdx = Array.FindIndex(tabs, t => t.IsFocused);
        if (tabIdx >= 0)
        {
            if (phim == Key.Left && tabIdx > 0)
            {
                tab_ThuMua.SelectedIndex = tabIdx - 1;
                tabs[tabIdx - 1].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Right && tabIdx < tabs.Length - 1)
            {
                tab_ThuMua.SelectedIndex = tabIdx + 1;
                tabs[tabIdx + 1].Focus();
                e.Handled = true;
            }
            else if (phim == Key.Down)
            {
                if (tab_ThuMua.SelectedItem == tab_LapPhieu)
                    FocusControl(pnl_Lapphieu.IsEnabled ? cbo_Thuonglai : cbo_MatHang);
                else
                    FocusControl(txt_TimPhieu);
                e.Handled = true;
            }
            return;
        }

        if (tab_ThuMua.SelectedItem == tab_LapPhieu)
        {
            if (pnl_Lapphieu.IsEnabled)
            {
                Control[] lapRow = [cbo_Thuonglai, btn_ThemNhanhNCC, chk_NhapBuNgayCu, dtp_NgayMua, btn_Lap];
                int lapIdx = Array.FindIndex(lapRow, c => c.IsKeyboardFocusWithin);
                if (lapIdx >= 0)
                {
                    if (phim == Key.Up)
                    {
                        if (lapRow[lapIdx] == dtp_NgayMua) ChuanHoaNgayDatePicker(dtp_NgayMua, datConTroCuoi: false);
                        tab_LapPhieu.Focus();
                        e.Handled = true;
                    }
                    else if (phim == Key.Down)
                    {
                        if (lapRow[lapIdx] == dtp_NgayMua) ChuanHoaNgayDatePicker(dtp_NgayMua, datConTroCuoi: false);
                        if (pnl_ThanhToan.IsEnabled)
                            FocusControl(cbo_HinhThucTT);
                        else
                            btn_Lap.Focus();
                        e.Handled = true;
                    }
                    else if (phim is Key.Left or Key.Right)
                    {
                        if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                        {
                            if (phim == Key.Left && tb.CaretIndex > 0) return;
                            if (phim == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                        }
                        Control? ke = TimControlHopLe(lapRow, lapIdx, phim == Key.Left ? -1 : 1);
                        if (lapRow[lapIdx] == dtp_NgayMua) ChuanHoaNgayDatePicker(dtp_NgayMua, datConTroCuoi: ke is null);
                        if (ke is not null) { FocusControl(ke); e.Handled = true; }
                        else if (phim == Key.Right && pnl_ThanhToan.IsEnabled) { FocusControl(cbo_HinhThucTT); e.Handled = true; }
                    }
                    else if (phim == Key.Enter)
                    {
                        if (lapRow[lapIdx] == chk_NhapBuNgayCu)
                        {
                            chk_NhapBuNgayCu.IsChecked = !(chk_NhapBuNgayCu.IsChecked == true);
                            e.Handled = true;
                        }
                        else if (lapRow[lapIdx] == dtp_NgayMua)
                        {
                            ChuanHoaNgayDatePicker(dtp_NgayMua, datConTroCuoi: true);
                            e.Handled = true;
                        }
                        else if (lapRow[lapIdx] is ComboBox combo)
                        {
                            combo.IsDropDownOpen = true;
                            e.Handled = true;
                        }
                    }
                    return;
                }
            }

            if (pnl_Chitiet.IsEnabled)
            {
                Control[] ctRow = [cbo_MatHang, txt_Soluong, txt_DonGiaNhap, btn_Them];
                int ctIdx = Array.FindIndex(ctRow, c => c.IsKeyboardFocusWithin);
                if (ctIdx >= 0)
                {
                    if (phim == Key.Up) { tab_LapPhieu.Focus(); e.Handled = true; }
                    else if (phim == Key.Down)
                    {
                        if (dg_Thumua.Items.Count > 0) FocusDataGridRow(dg_Thumua, Math.Max(0, dg_Thumua.SelectedIndex));
                        else if (pnl_ThanhToan.IsEnabled) FocusControl(cbo_HinhThucTT);
                        e.Handled = true;
                    }
                    else if (phim is Key.Left or Key.Right)
                    {
                        if (Keyboard.FocusedElement is TextBox tb)
                        {
                            if (phim == Key.Left && tb.CaretIndex > 0) return;
                            if (phim == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                        }
                        Control? ke = TimControlHopLe(ctRow, ctIdx, phim == Key.Left ? -1 : 1);
                        if (ke is not null) { FocusControl(ke); e.Handled = true; }
                    }
                    else if (phim == Key.Enter)
                    {
                        if (ctRow[ctIdx] is ComboBox combo)
                        {
                            combo.IsDropDownOpen = true;
                            e.Handled = true;
                        }
                        else if (ctRow[ctIdx] == txt_Soluong && string.IsNullOrWhiteSpace(txt_DonGiaNhap.Text))
                        {
                            // Nhập nhanh cho Nhân viên: chưa có đơn giá gợi ý -> nhấn Enter ở Số lượng nhảy thẳng sang Đơn giá mua
                            FocusControl(txt_DonGiaNhap);
                            e.Handled = true;
                        }
                    }
                    return;
                }
            }

            if (dg_Thumua.IsKeyboardFocusWithin)
            {
                int cur = dg_Thumua.SelectedIndex;
                if (phim == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_Thumua, cur - 1);
                    else FocusControl(cbo_MatHang);
                    e.Handled = true;
                }
                else if (phim == Key.Down)
                {
                    if (cur < dg_Thumua.Items.Count - 1) FocusDataGridRow(dg_Thumua, cur + 1);
                    else if (pnl_ThanhToan.IsEnabled) FocusControl(cbo_HinhThucTT);
                    e.Handled = true;
                }
                else if (phim == Key.Delete && dg_Thumua.SelectedItem is ChiTietThuMuaItem item)
                {
                    XoaDongChiTiet(item);
                    e.Handled = true;
                }
                return;
            }

            if (pnl_ThanhToan.IsEnabled)
            {
                Control[] payRow = [cbo_HinhThucTT, txt_DaThanhToan, txt_GhiChuThuMua];
                int payIdx = Array.FindIndex(payRow, c => c.IsKeyboardFocusWithin);
                if (payIdx >= 0)
                {
                    if (phim == Key.Up)
                    {
                        if (dg_Thumua.Items.Count > 0) FocusDataGridRow(dg_Thumua, dg_Thumua.Items.Count - 1);
                        else if (pnl_Chitiet.IsEnabled) FocusControl(cbo_MatHang);
                        else if (pnl_Lapphieu.IsEnabled) btn_Lap.Focus();
                        e.Handled = true;
                    }
                    else if (phim == Key.Down)
                    {
                        if (btn_Hoanthanhphieu.IsEnabled) btn_Hoanthanhphieu.Focus();
                        else if (btn_HuyPhieu.IsEnabled) btn_HuyPhieu.Focus();
                        e.Handled = true;
                    }
                    else if (phim is Key.Left or Key.Right)
                    {
                        if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                        {
                            if (phim == Key.Left && tb.CaretIndex > 0) return;
                            if (phim == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                        }
                        Control? ke = TimControlHopLe(payRow, payIdx, phim == Key.Left ? -1 : 1);
                        if (ke is not null) { FocusControl(ke); e.Handled = true; }
                        else if (phim == Key.Left && pnl_Lapphieu.IsEnabled) { btn_Lap.Focus(); e.Handled = true; }
                    }
                    else if (phim == Key.Enter && payRow[payIdx] is ComboBox combo)
                    {
                        combo.IsDropDownOpen = true;
                        e.Handled = true;
                    }
                    return;
                }
            }

            Button[] footerBtns = [btn_HuyPhieu, btn_Hoanthanhphieu];
            int fIdx = Array.FindIndex(footerBtns, b => b.IsFocused);
            if (fIdx >= 0)
            {
                if (phim == Key.Up)
                {
                    if (pnl_ThanhToan.IsEnabled) FocusControl(cbo_HinhThucTT);
                    else if (pnl_Chitiet.IsEnabled) FocusControl(cbo_MatHang);
                    e.Handled = true;
                }
                else if (phim is Key.Left or Key.Right)
                {
                    Control? ke = TimControlHopLe(footerBtns, fIdx, phim == Key.Left ? -1 : 1);
                    if (ke is not null) { ke.Focus(); e.Handled = true; }
                }
                return;
            }
        }
        else if (tab_ThuMua.SelectedItem == tab_LichSuPhieu)
        {
            Control[] lsToolbar = [txt_TimPhieu, cbo_LocThuongLai, chk_ChiNhapBu, btn_DatLaiLocPhieu, btn_InLaiPhieu, btn_HuyPhieuCu];
            int lsIdx = Array.FindIndex(lsToolbar, c => c.IsKeyboardFocusWithin);
            if (lsIdx >= 0)
            {
                if (phim == Key.Up) { tab_LichSuPhieu.Focus(); e.Handled = true; }
                else if (phim == Key.Down && dg_LichSuPhieu.Items.Count > 0)
                {
                    FocusDataGridRow(dg_LichSuPhieu, Math.Max(0, dg_LichSuPhieu.SelectedIndex));
                    e.Handled = true;
                }
                else if (phim is Key.Left or Key.Right)
                {
                    if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                    {
                        if (phim == Key.Left && tb.CaretIndex > 0) return;
                        if (phim == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                    }
                    Control? ke = TimControlHopLe(lsToolbar, lsIdx, phim == Key.Left ? -1 : 1);
                    if (ke is not null) { FocusControl(ke); e.Handled = true; }
                }
                else if (phim == Key.Enter)
                {
                    if (lsToolbar[lsIdx] == chk_ChiNhapBu)
                    {
                        chk_ChiNhapBu.IsChecked = !(chk_ChiNhapBu.IsChecked == true);
                        e.Handled = true;
                    }
                    else if (lsToolbar[lsIdx] is ComboBox combo)
                    {
                        combo.IsDropDownOpen = true;
                        e.Handled = true;
                    }
                }
                return;
            }

            if (dg_LichSuPhieu.IsKeyboardFocusWithin)
            {
                int cur = dg_LichSuPhieu.SelectedIndex;
                if (phim == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_LichSuPhieu, cur - 1);
                    else FocusControl(txt_TimPhieu);
                    e.Handled = true;
                }
                else if (phim == Key.Down)
                {
                    if (cur < dg_LichSuPhieu.Items.Count - 1) FocusDataGridRow(dg_LichSuPhieu, cur + 1);
                    else if (dg_ChiTietLichSu.Items.Count > 0) FocusDataGridRow(dg_ChiTietLichSu, 0);
                    e.Handled = true;
                }
                else if (phim == Key.Enter)
                {
                    _ = MoInPhieuDangChonAsync();
                    e.Handled = true;
                }
                return;
            }

            if (dg_ChiTietLichSu.IsKeyboardFocusWithin)
            {
                int cur = dg_ChiTietLichSu.SelectedIndex;
                if (phim == Key.Up)
                {
                    if (cur > 0) FocusDataGridRow(dg_ChiTietLichSu, cur - 1);
                    else FocusDataGridRow(dg_LichSuPhieu, Math.Max(0, dg_LichSuPhieu.SelectedIndex));
                    e.Handled = true;
                }
                else if (phim == Key.Down && cur < dg_ChiTietLichSu.Items.Count - 1)
                {
                    FocusDataGridRow(dg_ChiTietLichSu, cur + 1);
                    e.Handled = true;
                }
                return;
            }
        }

        // Nếu bị mất focus đâu đó mà bấm phím mũi tên -> đưa con trỏ về ô đang thao tác chính
        if (phim is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            if (tab_ThuMua.SelectedItem == tab_LapPhieu)
                FocusControl(pnl_Chitiet.IsEnabled ? cbo_MatHang : cbo_Thuonglai);
            else
                FocusControl(txt_TimPhieu);
            e.Handled = true;
        }
    }
}

public class MatHangThuMuaOption
{
    public int MaMH { get; set; }
    public string MaSKU { get; set; } = string.Empty;
    public string TenMH { get; set; } = string.Empty;
    public decimal GiaThuMuaGoiY { get; set; }
    public string HienThi => $"{MaSKU} - {TenMH}";
}

public class ChiTietThuMuaItem
{
    public int STT { get; set; }
    public int MaMHId { get; set; }
    public string MaMH { get; set; } = string.Empty;
    public string TenMH { get; set; } = string.Empty;
    public decimal SoLuongDecimal { get; set; }
    public decimal DonGiaDecimal { get; set; }
    public decimal ThanhTienDecimal { get; set; }
    public double Soluong { get; set; }
    public string Giabanngay { get; set; } = string.Empty;
    public string Thanhtien { get; set; } = string.Empty;

    public string SoLuongHienThi => $"{SoLuongDecimal:0.###} kg";
    public string DonGiaHienThi => $"{DonGiaDecimal:N0} đ";
    public string ThanhTienHienThi => $"{ThanhTienDecimal:N0} đ";
}

public class PhieuThuMuaRowView
{
    public long MaPTM { get; }
    public string SoPhieu { get; }
    public string TenNCC { get; }
    public DateTime NgayNhap { get; }
    public decimal TongTien { get; }
    public decimal DaThanhToan { get; }
    public decimal ConNo { get; }
    public string HinhThucTT { get; }
    public string? GhiChu { get; }
    public bool DaHuy { get; }
    public bool LaNhapBu { get; }
    public string? NgayLapThucTeHienThi { get; }

    public string NgayNhapHienThi => NgayNhap.ToString("dd/MM/yyyy HH:mm");
    public string TongTienHienThi => $"{TongTien:N0} đ";
    public string DaTraHienThi => $"{DaThanhToan:N0} đ";
    public string ConNoHienThi => $"{ConNo:N0} đ";
    public string HinhThucTTHienThi => HinhThucTT switch
    {
        PaymentMethods.TienMat => "Tiền mặt",
        PaymentMethods.ChuyenKhoan => "Chuyển khoản",
        PaymentMethods.GhiNo => "Ghi nợ NCC",
        _ => HinhThucTT
    };
    public string TrangThaiHienThi => DaHuy ? "Đã hủy" : "Hoàn tất";
    public string ToolTipHienThi
    {
        get
        {
            if (LaNhapBu)
            {
                string ngayLap = NgayLapThucTeHienThi is not null ? $" (lập ngày {NgayLapThucTeHienThi})" : string.Empty;
                string gc = !string.IsNullOrWhiteSpace(GhiChu) ? $"\nGhi chú: {GhiChu}" : string.Empty;
                return $"Phiếu nhập bù cho ngày {NgayNhap:dd/MM/yyyy}{ngayLap}{gc}";
            }

            return string.IsNullOrWhiteSpace(GhiChu)
                ? $"Phiếu thu mua lập đúng ngày {NgayNhap:dd/MM/yyyy}"
                : $"Ghi chú: {GhiChu}";
        }
    }

    public PhieuThuMuaRowView(PhieuThuMuaSummaryDto dto)
    {
        MaPTM = dto.MaPTM;
        SoPhieu = dto.SoPhieu;
        TenNCC = dto.TenNCC;
        NgayNhap = dto.NgayNhap;
        TongTien = dto.TongTien;
        DaThanhToan = dto.DaThanhToan;
        ConNo = dto.ConNo;
        HinhThucTT = dto.HinhThucTT;
        GhiChu = dto.GhiChu;
        DaHuy = dto.TrangThai == 2;

        bool ghiChuCoNhapBu = !string.IsNullOrWhiteSpace(dto.GhiChu)
                           && dto.GhiChu.Contains("[Nhập bù", StringComparison.OrdinalIgnoreCase);

        bool lechNgaySoPhieu = false;
        if (!string.IsNullOrWhiteSpace(dto.SoPhieu)
            && dto.SoPhieu.Length >= 11
            && dto.SoPhieu.StartsWith("PTM", StringComparison.OrdinalIgnoreCase)
            && DateTime.TryParseExact(dto.SoPhieu.AsSpan(3, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime ngayTrenSoPhieu)
            && ngayTrenSoPhieu.Date > dto.NgayNhap.Date)
        {
            lechNgaySoPhieu = true;
            NgayLapThucTeHienThi = ngayTrenSoPhieu.ToString("dd/MM/yyyy");
        }

        LaNhapBu = ghiChuCoNhapBu || lechNgaySoPhieu;
    }
}
