using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GUI.BLL;
using GUI.DTO;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views.Popups;

public partial class winKiemKeThanhLy : Window
{
    private List<MatHangDTO> _dsMatHang;
    private bool _daTaiTheKho;

    public bool DaThayDoi { get; private set; }

    public winKiemKeThanhLy(int? maMHMacDinh = null)
    {
        InitializeComponent();

        AttachDecimalFilter(txt_TonThucTe);
        AttachDecimalFilter(txt_SoLuongChuyen);

        _dsMatHang = KhoDuLieuChung.DsMatHang
            .Where(m => m.DangKinhDoanh)
            .OrderBy(m => m.TenMH)
            .ToList();

        NapDanhSachMatHang(maMHMacDinh);

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = DaThayDoi;
                e.Handled = true;
            }
        };
    }

    private void NapDanhSachMatHang(int? maMHMacDinh)
    {
        cbo_MatHangKiemKe.ItemsSource = _dsMatHang;

        List<MatHangDTO> dsGoc = _dsMatHang
            .Where(m => m.SoLuongTon > 0m && !m.LaHangThanhLy)
            .ToList();
        cbo_MatHangGoc.ItemsSource = dsGoc;

        List<MatHangDTO> dsLocTheKho = [new MatHangDTO { MaMH = 0, TenMH = "Tất cả mặt hàng" }, .. _dsMatHang];
        cbo_LocTheKhoMH.ItemsSource = dsLocTheKho;

        if (maMHMacDinh.HasValue && _dsMatHang.Any(m => m.MaMH == maMHMacDinh.Value))
        {
            cbo_MatHangKiemKe.SelectedValue = maMHMacDinh.Value;
            cbo_LocTheKhoMH.SelectedValue = maMHMacDinh.Value;
        }
        else if (_dsMatHang.Count > 0)
        {
            cbo_MatHangKiemKe.SelectedIndex = 0;
            cbo_LocTheKhoMH.SelectedIndex = 0;
        }

        if (maMHMacDinh.HasValue && dsGoc.Any(m => m.MaMH == maMHMacDinh.Value))
            cbo_MatHangGoc.SelectedValue = maMHMacDinh.Value;
        else if (dsGoc.Count > 0)
            cbo_MatHangGoc.SelectedIndex = 0;

        DongBoHienThiKiemKe();
        DongBoHienThiThanhLy();
    }

    private void cbo_MatHangKiemKe_SelectionChanged(object sender, SelectionChangedEventArgs e) => DongBoHienThiKiemKe();

    private void DongBoHienThiKiemKe()
    {
        if (cbo_MatHangKiemKe.SelectedItem is MatHangDTO mh)
        {
            txt_TonHeThong.Text = mh.SoLuongTon.ToString("0.###", CultureInfo.InvariantCulture);
            txt_TonThucTe.Text = mh.SoLuongTon.ToString("0.###", CultureInfo.InvariantCulture);
            CapNhatChenhLech();
        }
        else
        {
            btn_LuuKiemKe.IsEnabled = false;
        }
    }

    private void txt_TonThucTe_TextChanged(object sender, TextChangedEventArgs e) => CapNhatChenhLech();

    private void CapNhatChenhLech()
    {
        if (cbo_MatHangKiemKe.SelectedItem is not MatHangDTO mh)
        {
            btn_LuuKiemKe.IsEnabled = false;
            return;
        }

        string clean = (txt_TonThucTe.Text ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal thucTe) || thucTe < 0m)
        {
            lbl_ChenhLechKiemKe.Text = "Vui lòng nhập số kg thực tế hợp lệ (≥ 0).";
            lbl_ChenhLechKiemKe.Foreground = (Brush)FindResource("DangerStrongBrush");
            btn_LuuKiemKe.IsEnabled = false;
            return;
        }

        decimal chenhLech = Math.Round(thucTe - mh.SoLuongTon, 3);
        btn_LuuKiemKe.IsEnabled = chenhLech != 0m;
        if (chenhLech == 0m)
        {
            lbl_ChenhLechKiemKe.Text = "Chênh lệch tồn kho: 0 kg (Khớp hệ thống)";
            lbl_ChenhLechKiemKe.Foreground = (Brush)FindResource("TextSecondaryBrush");
        }
        else if (chenhLech < 0m)
        {
            decimal thietHai = Math.Round(Math.Abs(chenhLech) * mh.GiaVonBinhQuan, 0, MidpointRounding.AwayFromZero);
            lbl_ChenhLechKiemKe.Text = $"Hao hụt: {chenhLech:0.###} kg (Ước tính giá trị thiệt hại vốn: {thietHai:N0} VNĐ)";
            lbl_ChenhLechKiemKe.Foreground = (Brush)FindResource("DangerStrongBrush");
        }
        else
        {
            lbl_ChenhLechKiemKe.Text = $"Kiểm kê dư: +{chenhLech:0.###} kg (Tăng tồn kho)";
            lbl_ChenhLechKiemKe.Foreground = (Brush)FindResource("SuccessStrongBrush");
        }
    }

    private async void btn_LuuKiemKe_Click(object sender, RoutedEventArgs e)
    {
        if (cbo_MatHangKiemKe.SelectedItem is not MatHangDTO mh)
        {
            MessageBox.Show("Vui lòng chọn mặt hàng cần kiểm kê.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string clean = (txt_TonThucTe.Text ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal thucTe) || thucTe < 0m)
        {
            MessageBox.Show("Tồn thực tế phải là số không âm.", "Lỗi nhập liệu", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_TonThucTe.Focus();
            return;
        }

        decimal chenhLech = Math.Round(thucTe - mh.SoLuongTon, 3);
        if (chenhLech == 0m)
        {
            MessageBox.Show("Số lượng thực tế khớp với hệ thống (chênh lệch = 0), không cần tạo phiếu điều chỉnh.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string lyDo = txt_LyDoKiemKe.Text.Trim();
        if (string.IsNullOrWhiteSpace(lyDo))
        {
            MessageBox.Show("Vui lòng nhập lý do kiểm kê.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_LyDoKiemKe.Focus();
            return;
        }

        btn_LuuKiemKe.IsEnabled = false;
        try
        {
            VoucherNumberResponse res = await ApiClient.Instance.AdjustStockAsync(new DieuChinhTonRequest(
                "KiemKe",
                lyDo,
                [new DieuChinhTonItemRequest(mh.MaMH, chenhLech, null)]));

            await KhoDuLieuChung.NapTuApiAsync();
            DaThayDoi = true;
            _daTaiTheKho = false;
            CapNhatLaiTonSauThaoTac(mh.MaMH);
            txt_LyDoKiemKe.Clear();
            lbl_ThongBaoKho.Text = $"Đã lưu phiếu kiểm kê {res.SoPhieu} thành công!";
            MessageBox.Show($"Đã lưu phiếu kiểm kê {res.SoPhieu} và cập nhật Thẻ kho!", "Thành công", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lưu kiểm kê", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            CapNhatChenhLech();
        }
    }

    private void cbo_MatHangGoc_SelectionChanged(object sender, SelectionChangedEventArgs e) => DongBoHienThiThanhLy();

    private void DongBoHienThiThanhLy()
    {
        if (cbo_MatHangGoc.SelectedItem is not MatHangDTO mh)
        {
            lbl_TonGoc.Text = "Chưa có mặt hàng tươi sống còn tồn để chuyển thanh lý.";
            cbo_MatHangDich.ItemsSource = null;
            btn_LuuThanhLy.IsEnabled = false;
            return;
        }

        lbl_TonGoc.Text = $"Tồn khả dụng mặt hàng gốc: {mh.SoLuongTon:0.###} kg (Giá vốn bình quân: {mh.GiaVonBinhQuan:N0} VNĐ/kg)";

        int? dichDangChon = cbo_MatHangDich.SelectedValue as int?;
        List<MatHangDTO> dsDich = _dsMatHang
            .Where(m => m.LaHangThanhLy && m.MaMH != mh.MaMH && m.GiaNhapGanNhat > 0m)
            .OrderBy(m => m.TenMH)
            .ToList();
        cbo_MatHangDich.ItemsSource = dsDich;
        if (dichDangChon.HasValue && dsDich.Any(m => m.MaMH == dichDangChon.Value))
            cbo_MatHangDich.SelectedValue = dichDangChon.Value;
        else if (dsDich.Count > 0)
            cbo_MatHangDich.SelectedIndex = 0;

        btn_LuuThanhLy.IsEnabled = mh.SoLuongTon > 0m && dsDich.Count > 0;
    }

    private async void btn_LuuThanhLy_Click(object sender, RoutedEventArgs e)
    {
        if (cbo_MatHangGoc.SelectedItem is not MatHangDTO mhGoc || cbo_MatHangDich.SelectedItem is not MatHangDTO mhDich)
        {
            MessageBox.Show("Vui lòng chọn đủ mặt hàng gốc và mặt hàng thanh lý đích.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (mhGoc.MaMH == mhDich.MaMH)
        {
            MessageBox.Show("Mặt hàng thanh lý đích phải khác mặt hàng gốc.", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (mhGoc.LaHangThanhLy)
        {
            MessageBox.Show("Mặt hàng gốc phải là hàng tươi sống, không thể chuyển từ mã thanh lý.", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!mhDich.LaHangThanhLy)
        {
            MessageBox.Show("Mặt hàng đích bắt buộc phải thuộc nhóm thanh lý / cua ngộp.", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string clean = (txt_SoLuongChuyen.Text ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal soLuong) || soLuong <= 0m)
        {
            MessageBox.Show("Số lượng chuyển phải lớn hơn 0 kg.", "Lỗi nhập liệu", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_SoLuongChuyen.Focus();
            return;
        }

        if (soLuong > mhGoc.SoLuongTon)
        {
            MessageBox.Show($"Số lượng chuyển ({soLuong:0.###} kg) vượt quá tồn hiện tại ({mhGoc.SoLuongTon:0.###} kg).", "Không đủ tồn", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string lyDo = txt_LyDoThanhLy.Text.Trim();
        if (string.IsNullOrWhiteSpace(lyDo))
        {
            MessageBox.Show("Vui lòng nhập lý do chuyển mã thanh lý.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_LyDoThanhLy.Focus();
            return;
        }

        btn_LuuThanhLy.IsEnabled = false;
        try
        {
            VoucherNumberResponse res = await ApiClient.Instance.TransferLiquidationAsync(
                new ChuyenMaThanhLyRequest(mhGoc.MaMH, mhDich.MaMH, Math.Round(soLuong, 3), lyDo));

            await KhoDuLieuChung.NapTuApiAsync();
            DaThayDoi = true;
            _daTaiTheKho = false;
            CapNhatLaiTonSauThaoTac(mhGoc.MaMH);
            txt_SoLuongChuyen.Clear();
            txt_LyDoThanhLy.Clear();
            lbl_ThongBaoKho.Text = $"Đã chuyển mã thanh lý — Số phiếu: {res.SoPhieu}";
            MessageBox.Show($"Đã chuyển {soLuong:0.###} kg từ {mhGoc.TenMH} sang {mhDich.TenMH}!\nSố phiếu: {res.SoPhieu}", "Thành công", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể chuyển mã thanh lý", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            DongBoHienThiThanhLy();
        }
    }

    private void CapNhatLaiTonSauThaoTac(int maMHChon)
    {
        // New list instance forces WPF ComboBoxes to refresh displayed items and stock values
        _dsMatHang = KhoDuLieuChung.DsMatHang
            .Where(m => m.DangKinhDoanh)
            .OrderBy(m => m.TenMH)
            .ToList();
        NapDanhSachMatHang(maMHChon);
    }

    private async void tab_Kho_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source == tab_Kho && tab_Kho.SelectedItem == tab_TheKho && !_daTaiTheKho)
        {
            await TaiTheKhoAsync();
        }
    }

    private async void cbo_LocTheKhoMH_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded && tab_Kho.SelectedItem == tab_TheKho)
        {
            await TaiTheKhoAsync();
        }
    }

    private async void btn_TaiLaiTheKho_Click(object sender, RoutedEventArgs e) => await TaiTheKhoAsync();

    private async Task TaiTheKhoAsync()
    {
        int? maMH = cbo_LocTheKhoMH.SelectedValue is int id && id > 0 ? id : null;
        try
        {
            List<TheKhoDto> rows = await ApiClient.Instance.GetStockLedgerAsync(maMH, top: 150);
            foreach (TheKhoDto row in rows)
                row.LoaiGiaoDich = DichLoaiGiaoDich(row.LoaiGiaoDich);
            dg_TheKho.ItemsSource = rows;
            bd_TrongTheKho.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _daTaiTheKho = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể tải Thẻ kho", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string DichLoaiGiaoDich(string ma) => ma switch
    {
        "NHAP_MUA" => "Nhập thu mua",
        "HUY_NHAP_MUA" => "Hủy nhập mua",
        "XUAT_BAN" => "Xuất bán",
        "HOAN_NHAP_GOC" => "Hoàn nhập gốc",
        "HOAN_CHUYEN_MA" => "Hoàn chuyển mã",
        "HUY_BAN" => "Hủy hóa đơn",
        "TON_DAU_KY" => "Tồn đầu kỳ",
        "KIEM_KE" => "Kiểm kê",
        "CHUYEN_MA_XUAT" => "Chuyển mã (xuất)",
        "CHUYEN_MA_NHAP" => "Chuyển mã (nhập)",
        _ => ma
    };

    private static void AttachDecimalFilter(TextBox tb)
    {
        InputMethod.SetIsInputMethodEnabled(tb, false);
        tb.PreviewKeyDown += (_, e) => { if (e.Key == Key.Space) e.Handled = true; };
        tb.PreviewTextInput += (_, e) =>
        {
            string next = tb.Text.Remove(tb.SelectionStart, tb.SelectionLength).Insert(tb.SelectionStart, e.Text);
            if (!IsValidDecimalText(next)) e.Handled = true;
        };
        DataObject.AddPastingHandler(tb, (_, e) =>
        {
            if (!e.DataObject.GetDataPresent(DataFormats.UnicodeText)) { e.CancelCommand(); return; }
            string pasted = e.DataObject.GetData(DataFormats.UnicodeText) as string ?? string.Empty;
            string next = tb.Text.Remove(tb.SelectionStart, tb.SelectionLength).Insert(tb.SelectionStart, pasted);
            if (!IsValidDecimalText(next)) e.CancelCommand();
        });
    }

    private static bool IsValidDecimalText(string text)
    {
        bool seenSep = false;
        foreach (char c in text)
        {
            if (char.IsAsciiDigit(c)) continue;
            if ((c is '.' or ',') && !seenSep) { seenSep = true; continue; }
            return false;
        }
        return true;
    }

    private void dg_TheKho_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        DependencyObject? dep = e.OriginalSource as DependencyObject;
        while (dep is not null and not DataGridRow)
            dep = VisualTreeHelper.GetParent(dep);

        if (dep is DataGridRow { Item: TheKhoDto row })
            HienChiTietTheKho(row);
    }

    private void HienChiTietTheKho(TheKhoDto row)
    {
        Window dialog = new()
        {
            Title = $"Chi tiết thẻ kho — {row.SoChungTu}",
            Width = 480,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Background = (Brush)FindResource("SurfaceWhiteBrush"),
            FontFamily = (FontFamily)FindResource("AppFontFamily"),
            FontSize = 12.5,
            Owner = this
        };

        StackPanel root = new() { Margin = new Thickness(20) };
        root.Children.Add(new TextBlock
        {
            Text = $"{row.LoaiGiaoDich} • {row.SoChungTu}",
            FontSize = 15.5,
            FontWeight = FontWeights.Bold,
            Foreground = (Brush)FindResource("TextPrimaryBrush"),
            Margin = new Thickness(0, 0, 0, 12)
        });

        Grid info = new();
        info.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(135) });
        info.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Brush bienDongBrush = row.SoLuongBienDong < 0m
            ? (Brush)FindResource("DangerStrongBrush")
            : (row.SoLuongBienDong > 0m ? (Brush)FindResource("SuccessStrongBrush") : (Brush)FindResource("TextPrimaryBrush"));

        (string Label, string Value, Brush? Color, bool Bold)[] fields =
        [
            ("Thời gian", row.NgayGhiNhan.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), null, false),
            ("Mặt hàng", string.IsNullOrWhiteSpace(row.MaSKU) ? (row.TenMH ?? "—") : $"{row.TenMH} ({row.MaSKU})", null, true),
            ("Loại giao dịch", row.LoaiGiaoDich, null, false),
            ("Số chứng từ", row.SoChungTu, null, true),
            ("Tồn trước", $"{row.TonTruoc:0.###} kg", null, false),
            ("Biến động", $"{row.SoLuongBienDong:+0.###;-0.###;0} kg", bienDongBrush, true),
            ("Tồn sau", $"{row.TonSau:0.###} kg", null, true),
            ("Giá vốn trước", $"{row.GiaVonTruoc:N0} VNĐ/kg", null, false),
            ("Giá vốn sau", $"{row.GiaVonSau:N0} VNĐ/kg", null, false),
            ("Người thực hiện", string.IsNullOrWhiteSpace(row.TenNguoiThucHien) ? $"NV #{row.NguoiThucHien}" : row.TenNguoiThucHien, null, false),
            ("Ghi chú", string.IsNullOrWhiteSpace(row.GhiChu) ? "(Không có ghi chú)" : row.GhiChu, null, false)
        ];

        for (int i = 0; i < fields.Length; i++)
        {
            info.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            TextBlock lbl = new()
            {
                Text = fields[i].Label,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                Margin = new Thickness(0, 4, 10, 4)
            };
            TextBlock val = new()
            {
                Text = fields[i].Value,
                Foreground = fields[i].Color ?? (Brush)FindResource("TextPrimaryBrush"),
                FontWeight = fields[i].Bold ? FontWeights.SemiBold : FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 4, 0, 4)
            };
            Grid.SetRow(lbl, i); Grid.SetColumn(lbl, 0);
            Grid.SetRow(val, i); Grid.SetColumn(val, 1);
            info.Children.Add(lbl);
            info.Children.Add(val);
        }

        Border card = new()
        {
            Background = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
            BorderBrush = (Brush)FindResource("BorderLightBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(14, 10, 14, 10),
            Margin = new Thickness(0, 0, 0, 14),
            Child = info
        };
        root.Children.Add(card);

        Button btnDong = new()
        {
            Content = "Đóng",
            Style = (Style)FindResource("SecondaryButtonStyle"),
            HorizontalAlignment = HorizontalAlignment.Right,
            IsCancel = true
        };
        btnDong.Click += (_, _) => dialog.Close();
        root.Children.Add(btnDong);

        dialog.Content = root;
        dialog.ShowDialog();
    }

    private void btn_Dong_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = DaThayDoi;
    }
}
