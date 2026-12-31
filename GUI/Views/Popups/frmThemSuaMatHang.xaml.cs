using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GUI.BLL;
using GUI.DTO;

namespace GUI.Views.Popups;

public partial class frmThemSuaMatHang : Window
{
    private readonly List<MatHangDTO> _dsHienCo;
    private readonly List<MatHangDTO> _dsDanhMucMaHang;
    private readonly MatHangDTO? _matHangGoc;
    private readonly bool _laThemMoi;

    public MatHangDTO? MatHangKetQua { get; private set; }

    public frmThemSuaMatHang(
        List<NhomHangDTO> dsNhom,
        List<KhoBeDTO> dsKhoBe,
        List<MatHangDTO> dsHienCo,
        MatHangDTO? matHangSua = null)
    {
        InitializeComponent();

        _dsHienCo = dsHienCo;
        _dsDanhMucMaHang = HangHoaGiaBLL.TaoDanhMucGoiYSKU(dsHienCo);
        _matHangGoc = matHangSua;
        _laThemMoi = matHangSua is null;

        cbo_MaSKU.ItemsSource = _dsDanhMucMaHang;
        cbo_MaNhom.ItemsSource = dsNhom;

        List<KhoBeDTO> dsKhoTuyChon = new()
        {
            new KhoBeDTO { MaKhoBe = string.Empty, TenKhoBe = "(Chưa gán kho / bể)" }
        };
        dsKhoTuyChon.AddRange(dsKhoBe);
        cbo_MaKhoBe.ItemsSource = dsKhoTuyChon;

        cbo_PhanLoaiHang.ItemsSource = new List<string>
        {
            "Tươi sống",
            "Ướp đá",
            "Ngộp / Thanh lý"
        };

        if (_laThemMoi)
        {
            lbl_TieuDe.Text = "Thêm mặt hàng thủy hải sản mới";
            if (dsNhom.Count > 0) cbo_MaNhom.SelectedIndex = 0;
            cbo_MaKhoBe.SelectedIndex = 0;
            cbo_PhanLoaiHang.SelectedIndex = 0;
            txt_SoLuongTon.Text = "0";
            txt_NguongTonToiThieu.Text = "5";
            txt_GiaNhapGanNhat.Text = "0";
        }
        else
        {
            lbl_TieuDe.Text = $"Cập nhật mặt hàng: {matHangSua!.MaSKU}";
            cbo_MaSKU.Text = matHangSua.MaSKU;
            cbo_MaSKU.IsEnabled = false;

            txt_TenMH.Text = matHangSua.TenMH;
            cbo_MaNhom.SelectedValue = matHangSua.MaNhom;
            cbo_MaKhoBe.SelectedValue = string.IsNullOrWhiteSpace(matHangSua.MaKhoBe) ? string.Empty : matHangSua.MaKhoBe;
            cbo_PhanLoaiHang.SelectedItem = matHangSua.PhanLoaiHang;

            txt_GiaNhapGanNhat.Text = matHangSua.GiaNhapGanNhat.ToString("0", CultureInfo.InvariantCulture);
            txt_GiaBanLe.Text = matHangSua.GiaBanLe.ToString("0", CultureInfo.InvariantCulture);
            txt_GiaBanSi.Text = matHangSua.GiaBanSi.ToString("0", CultureInfo.InvariantCulture);
            txt_SoLuongTon.Text = matHangSua.SoLuongTon.ToString("0.###", CultureInfo.InvariantCulture);
            txt_SoLuongTon.IsReadOnly = true;
            txt_SoLuongTon.ToolTip = "Tồn kho chỉ được điều chỉnh qua Thu mua / Bán hàng / Kiểm kê để bảo toàn Sổ cái Thẻ kho.";
            txt_NguongTonToiThieu.Text = matHangSua.NguongTonToiThieu.ToString("0.###", CultureInfo.InvariantCulture);
        }

        CapNhatTrangThaiNguongSi();
        CapNhatBienLaiDuKien();

        Loaded += (_, _) =>
        {
            Control dau = _laThemMoi ? cbo_MaSKU : txt_TenMH;
            FocusControl(dau);
        };
        PreviewKeyDown += FrmThemSuaMatHang_PreviewKeyDown;
    }

    private Control[][] LayLuoiDieuHuong() =>
    [
        [cbo_MaSKU, txt_TenMH],
        [cbo_MaNhom, cbo_MaKhoBe, cbo_PhanLoaiHang],
        [txt_GiaNhapGanNhat, txt_GiaBanLe, txt_GiaBanSi],
        [txt_SoLuongTon, txt_NguongTonToiThieu],
        [btn_HuyBo, btn_LuuMatHang]
    ];

    private static void FocusControl(Control ctrl)
    {
        ctrl.Focus();
        if (ctrl is TextBox tb)
            tb.CaretIndex = tb.Text.Length;
    }

    private void FrmThemSuaMatHang_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // 1. Khi một ComboBox đang xổ danh sách:
        //    - ↑/↓ chọn dòng bên trong (xoay vòng đầu <-> cuối)
        //    - ←/→ tự đóng danh sách và nhảy sang ô trái / phải
        //    - Esc chỉ đóng danh sách, không đóng cửa sổ
        ComboBox? openCombo = cbo_MaSKU.IsDropDownOpen ? cbo_MaSKU
                            : cbo_MaNhom.IsDropDownOpen ? cbo_MaNhom
                            : cbo_MaKhoBe.IsDropDownOpen ? cbo_MaKhoBe
                            : cbo_PhanLoaiHang.IsDropDownOpen ? cbo_PhanLoaiHang
                            : null;
        if (openCombo is not null)
        {
            if (e.Key is Key.Down or Key.Up && openCombo.Items.Count > 0)
            {
                int count = openCombo.Items.Count;
                int curItemIdx = Keyboard.FocusedElement is ComboBoxItem focusedItem
                    ? openCombo.ItemContainerGenerator.IndexFromContainer(focusedItem)
                    : Math.Max(0, openCombo.SelectedIndex);
                if (curItemIdx < 0) curItemIdx = Math.Max(0, openCombo.SelectedIndex);

                int nextIdx = e.Key == Key.Down
                    ? (curItemIdx + 1) % count
                    : (curItemIdx - 1 + count) % count;

                if (openCombo.ItemContainerGenerator.ContainerFromIndex(nextIdx) is ComboBoxItem nextItem)
                {
                    nextItem.BringIntoView();
                    nextItem.Focus();
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Enter)
            {
                if (Keyboard.FocusedElement is ComboBoxItem focusedItem)
                {
                    int idx = openCombo.ItemContainerGenerator.IndexFromContainer(focusedItem);
                    if (idx >= 0) openCombo.SelectedIndex = idx;
                }
                openCombo.IsDropDownOpen = false;
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                Control[][] grid = LayLuoiDieuHuong();
                (int r, int c) = TimViTriControl(grid, openCombo);
                if (r >= 0)
                {
                    Control? ke = TimControlTrongHang(grid[r], c, e.Key == Key.Left ? -1 : 1);
                    if (ke is not null)
                    {
                        openCombo.IsDropDownOpen = false;
                        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => FocusControl(ke));
                        e.Handled = true;
                    }
                }
            }
            return;
        }

        // 2. Esc: đóng popup quay lại danh sách mặt hàng
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            e.Handled = true;
            return;
        }

        if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter))
            return;

        Control[][] rows = LayLuoiDieuHuong();
        (int rowIdx, int colIdx) = TimViTriDangFocus(rows);
        if (rowIdx < 0)
            return;

        Control current = rows[rowIdx][colIdx];

        // 3. Phím Enter
        if (e.Key == Key.Enter)
        {
            if (current is ComboBox cbo && !cbo.IsEditable)
            {
                cbo.IsDropDownOpen = true;
                e.Handled = true;
            }
            else if (current is TextBox || (current is ComboBox { IsEditable: true }))
            {
                Control? tiepTheo = TimControlKeTiepTheoThuTu(rows, rowIdx, colIdx);
                if (tiepTheo is not null)
                {
                    FocusControl(tiepTheo);
                    e.Handled = true;
                }
            }
            return;
        }

        // 4. Phím ← / → trong cùng hàng
        if (e.Key is Key.Left or Key.Right)
        {
            // Nếu đang ở ô nhập chữ (TextBox hoặc phần nhập của ComboBox IsEditable):
            // chỉ nhảy sang ô khác khi con trỏ đã ở đầu (←) hoặc cuối (→) chuỗi
            if (Keyboard.FocusedElement is TextBox activeTb)
            {
                if (e.Key == Key.Left && activeTb.CaretIndex > 0)
                    return;
                if (e.Key == Key.Right && activeTb.CaretIndex < activeTb.Text.Length)
                    return;
            }

            Control? ke = TimControlTrongHang(rows[rowIdx], colIdx, e.Key == Key.Left ? -1 : 1);
            if (ke is not null)
            {
                FocusControl(ke);
                e.Handled = true;
            }
            return;
        }

        // 5. Phím ↑ / ↓ giữa các hàng
        int dir = e.Key == Key.Up ? -1 : 1;
        for (int r = rowIdx + dir; r >= 0 && r < rows.Length; r += dir)
        {
            Control[] targetRow = rows[r].Where(x => x.IsEnabled && x.IsVisible).ToArray();
            if (targetRow.Length == 0) continue;

            int targetCol = Math.Clamp(colIdx, 0, targetRow.Length - 1);
            FocusControl(targetRow[targetCol]);
            e.Handled = true;
            return;
        }
    }

    private static (int Row, int Col) TimViTriControl(Control[][] rows, Control target)
    {
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
                if (rows[r][c] == target)
                    return (r, c);
        return (-1, -1);
    }

    private static (int Row, int Col) TimViTriDangFocus(Control[][] rows)
    {
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
                if (rows[r][c].IsKeyboardFocusWithin)
                    return (r, c);
        return (-1, -1);
    }

    private static Control? TimControlTrongHang(Control[] row, int curCol, int step)
    {
        for (int c = curCol + step; c >= 0 && c < row.Length; c += step)
            if (row[c].IsEnabled && row[c].IsVisible)
                return row[c];
        return null;
    }

    private static Control? TimControlKeTiepTheoThuTu(Control[][] rows, int curRow, int curCol)
    {
        Control? cungHang = TimControlTrongHang(rows[curRow], curCol, 1);
        if (cungHang is not null) return cungHang;

        for (int r = curRow + 1; r < rows.Length; r++)
            foreach (Control ctrl in rows[r])
                if (ctrl.IsEnabled && ctrl.IsVisible)
                    return ctrl;
        return null;
    }

    private void cbo_MaSKU_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (cbo_MaSKU.SelectedItem is MatHangDTO mau)
        {
            TuDongDienTheoMaHang(mau);
        }
    }

    private void cbo_MaSKU_LostFocus(object sender, RoutedEventArgs e)
    {
        string maNhap = cbo_MaSKU.Text.Trim();
        if (string.IsNullOrEmpty(maNhap))
        {
            return;
        }

        MatHangDTO? mau = _dsDanhMucMaHang.FirstOrDefault(x =>
            string.Equals(x.MaSKU, maNhap, StringComparison.OrdinalIgnoreCase));
        if (mau is not null)
        {
            TuDongDienTheoMaHang(mau);
        }
    }

    private void TuDongDienTheoMaHang(MatHangDTO mau)
    {
        txt_TenMH.Text = mau.TenMH;
        if (!string.IsNullOrWhiteSpace(mau.MaNhom))
        {
            cbo_MaNhom.SelectedValue = mau.MaNhom;
        }
    }

    private void cbo_MaNhom_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        CapNhatTrangThaiNguongSi();
        CapNhatBienLaiDuKien();
    }

    private void Gia_TextChanged(object sender, TextChangedEventArgs e)
    {
        CapNhatBienLaiDuKien();
    }

    private void CapNhatTrangThaiNguongSi()
    {
        if (cbo_MaNhom.SelectedItem is not NhomHangDTO nhom)
        {
            return;
        }

        txt_GiaBanSi.IsEnabled = true;
        if (nhom.NguongKgGiaSi.HasValue && nhom.PhanTramGiamGia > 0m)
        {
            lbl_ThongTinNguongSi.Text = $"Quy tắc nhóm: Khách lẻ mua tổng ≥ {nhom.NguongKgGiaSi.Value:0.###} kg giữ nguyên Giá lẻ và tự động giảm {nhom.PhanTramGiamGia:0.##}% trên thành tiền; Đại lý/Nhà hàng áp Giá sỉ.";
        }
        else if (nhom.NguongKgGiaSi.HasValue)
        {
            lbl_ThongTinNguongSi.Text = $"Quy tắc nhóm: Ngưỡng giảm ≥ {nhom.NguongKgGiaSi.Value:0.###} kg (hiện để 0% — chỉnh tại tab Nhóm hàng); Đại lý/Nhà hàng áp Giá sỉ.";
        }
        else
        {
            lbl_ThongTinNguongSi.Text = "Quy tắc nhóm: Khách lẻ không tự giảm theo ngưỡng kg; Đại lý/Nhà hàng vẫn áp dụng Giá bán sỉ.";
        }
    }

    private void CapNhatBienLaiDuKien()
    {
        TryParseSo(txt_GiaNhapGanNhat.Text, out decimal giaNhap);
        TryParseSo(txt_GiaBanLe.Text, out decimal giaLe);
        TryParseSo(txt_GiaBanSi.Text, out decimal giaSi);

        decimal bienLe = HangHoaGiaBLL.TinhBienLaiPhanTram(giaLe, giaNhap);
        decimal bienSi = HangHoaGiaBLL.TinhBienLaiPhanTram(giaSi, giaNhap);
        lbl_BienLaiDuKien.Text = $"Biên lãi dự kiến: Lẻ {bienLe:+0.0;-0.0;0.0}% | Sỉ {bienSi:+0.0;-0.0;0.0}%";

        lbl_BienLaiDuKien.Foreground = bienLe <= 0m
            ? (Brush)FindResource("DangerStrongBrush")
            : (bienLe < 10m ? (Brush)FindResource("WarningOrangeBrush") : (Brush)FindResource("SuccessStrongBrush"));
    }

    private static bool TryParseSo(string? input, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        string clean = input.Trim().Replace(",", string.Empty).Replace(" ", string.Empty);
        return decimal.TryParse(clean, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryParseTrongLuong(string? input, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        string clean = input.Trim().Replace(',', '.');
        return decimal.TryParse(clean, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    private void btn_LuuMatHang_Click(object sender, RoutedEventArgs e)
    {
        if (!TryParseSo(txt_GiaNhapGanNhat.Text, out decimal giaNhap) ||
            !TryParseSo(txt_GiaBanLe.Text, out decimal giaBanLe) ||
            !TryParseTrongLuong(txt_SoLuongTon.Text, out decimal soTon) ||
            !TryParseTrongLuong(txt_NguongTonToiThieu.Text, out decimal nguongTon))
        {
            MessageBox.Show("Vui lòng nhập đúng định dạng số cho giá tiền và trọng lượng (kg).", "Dữ liệu chưa hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        NhomHangDTO? nhomChon = cbo_MaNhom.SelectedItem as NhomHangDTO;
        KhoBeDTO? khoChon = cbo_MaKhoBe.SelectedItem as KhoBeDTO;

        if (!TryParseSo(txt_GiaBanSi.Text, out decimal giaBanSi))
        {
            MessageBox.Show("Vui lòng nhập Giá bán sỉ hợp lệ (> 0).", "Dữ liệu chưa hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string maSku = (cbo_MaSKU.SelectedValue as string ?? cbo_MaSKU.Text).Trim().ToUpperInvariant();
        string? maKhoBe = string.IsNullOrWhiteSpace(khoChon?.MaKhoBe) ? null : khoChon.MaKhoBe;
        int? maBeId = khoChon is not null && khoChon.MaBeId > 0 ? khoChon.MaBeId : null;

        MatHangDTO mhMoi = new()
        {
            MaMH = _matHangGoc?.MaMH ?? 0,
            MaSKU = maSku,
            TenMH = txt_TenMH.Text.Trim(),
            MaNhomId = nhomChon?.MaNhomId ?? 0,
            MaNhom = nhomChon?.MaNhom ?? string.Empty,
            TenNhom = nhomChon?.TenNhom ?? string.Empty,
            NguongKgGiaSi = nhomChon?.NguongKgGiaSi,
            PhanTramGiamGiaNhom = nhomChon?.PhanTramGiamGia ?? 0m,
            MaBeId = maBeId,
            MaKhoBe = maKhoBe,
            TenKhoBe = maKhoBe is null ? "Chưa gán" : khoChon!.TenKhoBe,
            PhanLoaiHang = cbo_PhanLoaiHang.SelectedItem?.ToString() ?? "Tươi sống",
            GiaNhapGanNhat = giaNhap,
            GiaBanLe = giaBanLe,
            GiaBanSi = giaBanSi,
            SoLuongTon = _laThemMoi ? soTon : _matHangGoc!.SoLuongTon,
            NguongTonToiThieu = nguongTon,
            DangKinhDoanh = _matHangGoc?.DangKinhDoanh ?? true,
            NgayCapNhatGia = DateTime.Now
        };

        string? loi = HangHoaGiaBLL.KiemTraHopLeMatHang(mhMoi, _dsHienCo, _laThemMoi);
        if (loi is not null)
        {
            MessageBox.Show(loi, "Kiểm tra mặt hàng", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (mhMoi.GiaBanLe < mhMoi.GiaNhapGanNhat)
        {
            MessageBoxResult confirm = MessageBox.Show(
                "Giá bán lẻ đang thấp hơn Giá nhập gần nhất (biên lãi âm). Bạn có chắc chắn muốn lưu?",
                "Cảnh báo bán lỗ",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }
        }

        MatHangKetQua = mhMoi;
        DialogResult = true;
    }

    private void btn_HuyBo_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
