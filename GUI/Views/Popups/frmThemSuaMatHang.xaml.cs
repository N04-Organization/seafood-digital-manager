using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using GUI.BLL;
using GUI.DTO;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views.Popups;

public partial class frmThemSuaMatHang : Window
{
    private readonly List<NhomHangDTO> _dsNhom;
    private readonly List<MatHangDTO> _dsHienCo;
    private readonly List<MatHangDTO> _dsDanhMucMaHang;
    private readonly MatHangDTO? _matHangGoc;
    private readonly bool _laThemMoi;
    private bool _dangDongBoPhanLoai;

    public MatHangDTO? MatHangKetQua { get; private set; }
    public bool DaYeuCauXoa { get; private set; }

    public frmThemSuaMatHang(
        List<NhomHangDTO> dsNhom,
        List<KhoBeDTO> dsKhoBe,
        List<MatHangDTO> dsHienCo,
        MatHangDTO? matHangSua = null)
    {
        InitializeComponent();

        _dsNhom = dsNhom;
        _dsHienCo = dsHienCo;
        _dsDanhMucMaHang = HangHoaGiaBLL.TaoDanhMucGoiYSKU(dsHienCo);
        _matHangGoc = matHangSua;
        _laThemMoi = matHangSua is null;

        cbo_MaSKU.ItemsSource = _dsDanhMucMaHang;
        cbo_MaNhom.ItemsSource = dsNhom;

        List<KhoBeDTO> dsKhoTuyChon = new()
        {
            new KhoBeDTO { MaKhoBe = string.Empty, TenKhoBe = "(Chưa chọn bể)" }
        };
        foreach (KhoBeDTO kb in dsKhoBe)
        {
            int dashIdx = kb.TenKhoBe.IndexOf(" - ", StringComparison.Ordinal);
            string tenNgan = dashIdx > 0 ? kb.TenKhoBe[..dashIdx].Trim() : kb.TenKhoBe;
            dsKhoTuyChon.Add(new KhoBeDTO
            {
                MaBeId = kb.MaBeId,
                MaKhoBe = kb.MaKhoBe,
                TenKhoBe = tenNgan,
                LoaiKhoBe = kb.LoaiKhoBe,
                SucChuaKg = kb.SucChuaKg,
                DangChuaKg = kb.DangChuaKg
            });
        }
        cbo_MaKhoBe.ItemsSource = dsKhoTuyChon;

        cbo_PhanLoaiHang.ItemsSource = new List<string>
        {
            "Tươi sống",
            "Ngộp / Thanh lý"
        };

        if (_laThemMoi)
        {
            lbl_TieuDe.Text = "Thêm mặt hàng mới";
            if (dsNhom.Count > 0) cbo_MaNhom.SelectedIndex = 0;
            cbo_MaKhoBe.SelectedIndex = 0;
            cbo_PhanLoaiHang.SelectedIndex = 0;
            txt_SoLuongTon.Text = "0";
            txt_NguongTonToiThieu.Text = "5";
            txt_GiaNhapGanNhat.Text = "0";
        }
        else
        {
            lbl_TieuDe.Text = $"Cập nhật: {matHangSua!.MaSKU}";
            cbo_MaSKU.Text = matHangSua.MaSKU;
            cbo_MaSKU.IsEnabled = false;

            txt_TenMH.Text = matHangSua.TenMH;
            cbo_MaNhom.SelectedValue = matHangSua.MaNhom;
            cbo_MaKhoBe.SelectedValue = string.IsNullOrWhiteSpace(matHangSua.MaKhoBe) ? string.Empty : matHangSua.MaKhoBe;
            cbo_PhanLoaiHang.SelectedItem = matHangSua.PhanLoaiHang;

            txt_GiaNhapGanNhat.Text = matHangSua.GiaNhapGanNhat.ToString("N0", CultureInfo.InvariantCulture);
            txt_GiaBanLe.Text = matHangSua.GiaBanLe.ToString("N0", CultureInfo.InvariantCulture);
            txt_GiaBanSi.Text = matHangSua.GiaBanSi.ToString("N0", CultureInfo.InvariantCulture);
            txt_SoLuongTon.Text = matHangSua.SoLuongTon.ToString("0.###", CultureInfo.InvariantCulture);
            txt_SoLuongTon.IsReadOnly = true;
            txt_SoLuongTon.ToolTip = "Tồn kho chỉ được điều chỉnh qua Thu mua / Bán hàng / Kiểm kê để bảo toàn Sổ cái Thẻ kho.";
            txt_NguongTonToiThieu.Text = matHangSua.NguongTonToiThieu.ToString("0.###", CultureInfo.InvariantCulture);
            btn_XoaVinhVien.Visibility = Visibility.Visible;
            btn_LichSuGia.Visibility = Visibility.Visible;
        }

        cbo_MaNhom.SelectionChanged += cbo_MaNhom_SelectionChanged;
        cbo_PhanLoaiHang.SelectionChanged += cbo_PhanLoaiHang_SelectionChanged;

        AttachNumericFilter(txt_GiaNhapGanNhat, allowDecimal: false);
        AttachNumericFilter(txt_GiaBanLe, allowDecimal: false);
        AttachNumericFilter(txt_GiaBanSi, allowDecimal: false);
        AttachNumericFilter(txt_SoLuongTon, allowDecimal: true);
        AttachNumericFilter(txt_NguongTonToiThieu, allowDecimal: true);

        Loaded += (_, _) =>
        {
            Control dau = _laThemMoi ? cbo_MaSKU : txt_TenMH;
            FocusControl(dau);
        };
        PreviewKeyDown += FrmThemSuaMatHang_PreviewKeyDown;
    }

    private static bool LaNhomThanhLy(string? tenNhom) =>
        !string.IsNullOrWhiteSpace(tenNhom)
        && (tenNhom.Contains("Thanh lý", StringComparison.CurrentCultureIgnoreCase)
            || tenNhom.Contains("Ngộp", StringComparison.CurrentCultureIgnoreCase));

    private void cbo_MaNhom_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_dangDongBoPhanLoai || cbo_MaNhom.SelectedItem is not NhomHangDTO nhom) return;
        _dangDongBoPhanLoai = true;
        try
        {
            cbo_PhanLoaiHang.SelectedItem = LaNhomThanhLy(nhom.TenNhom) ? "Ngộp / Thanh lý" : "Tươi sống";
        }
        finally
        {
            _dangDongBoPhanLoai = false;
        }
    }

    private void cbo_PhanLoaiHang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_dangDongBoPhanLoai || cbo_PhanLoaiHang.SelectedItem is not string phanLoai) return;
        _dangDongBoPhanLoai = true;
        try
        {
            bool chonThanhLy = phanLoai == "Ngộp / Thanh lý";
            if (chonThanhLy)
            {
                NhomHangDTO? nhomTL = _dsNhom.FirstOrDefault(n => LaNhomThanhLy(n.TenNhom));
                if (nhomTL is not null)
                {
                    cbo_MaNhom.SelectedValue = nhomTL.MaNhom;
                }
                else
                {
                    cbo_PhanLoaiHang.SelectedItem = "Tươi sống";
                    MessageBox.Show(
                        "Chưa có nhóm hàng Thanh lý / Ngộp nào. Vui lòng tạo nhóm Thanh lý trước.",
                        "Chưa có nhóm thanh lý",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }
            else if (cbo_MaNhom.SelectedItem is NhomHangDTO nhomHienTai && LaNhomThanhLy(nhomHienTai.TenNhom))
            {
                NhomHangDTO? nhomTuoi = _dsNhom.FirstOrDefault(n => !LaNhomThanhLy(n.TenNhom));
                if (nhomTuoi is not null)
                    cbo_MaNhom.SelectedValue = nhomTuoi.MaNhom;
            }
        }
        finally
        {
            _dangDongBoPhanLoai = false;
        }
    }

    private Control[][] LayLuoiDieuHuong() =>
    [
        [cbo_MaSKU, txt_TenMH],
        [cbo_MaNhom, cbo_MaKhoBe, cbo_PhanLoaiHang],
        [txt_GiaNhapGanNhat, txt_GiaBanLe, txt_GiaBanSi],
        [txt_SoLuongTon, txt_NguongTonToiThieu],
        [btn_XoaVinhVien, btn_HuyBo, btn_LuuMatHang]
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

    private static void AttachNumericFilter(TextBox tb, bool allowDecimal)
    {
        InputMethod.SetIsInputMethodEnabled(tb, false);

        tb.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Space) e.Handled = true;
        };

        tb.PreviewTextInput += (_, e) =>
        {
            if (!allowDecimal)
            {
                if (!e.Text.All(char.IsAsciiDigit)) e.Handled = true;
                return;
            }
            string next = GetProposedText(tb, e.Text);
            if (!IsValidNumericText(next, allowDecimal: true)) e.Handled = true;
        };

        DataObject.AddPastingHandler(tb, (_, e) =>
        {
            if (!e.DataObject.GetDataPresent(DataFormats.UnicodeText))
            {
                e.CancelCommand();
                return;
            }
            string pasted = e.DataObject.GetData(DataFormats.UnicodeText) as string ?? string.Empty;
            if (!allowDecimal)
            {
                string cleaned = pasted.Replace(",", string.Empty).Replace(".", string.Empty).Replace(" ", string.Empty);
                if (cleaned.Length == 0 || !cleaned.All(char.IsAsciiDigit)) e.CancelCommand();
                return;
            }
            if (!IsValidNumericText(GetProposedText(tb, pasted), allowDecimal: true))
                e.CancelCommand();
        });

        if (!allowDecimal)
        {
            bool formatting = false;
            tb.TextChanged += (_, _) =>
            {
                if (formatting) return;
                string raw = tb.Text;
                int caret = tb.CaretIndex;
                int digitsBeforeCaret = 0;
                for (int i = 0; i < Math.Min(caret, raw.Length); i++)
                    if (char.IsAsciiDigit(raw[i])) digitsBeforeCaret++;

                string digits = new(raw.Where(char.IsAsciiDigit).ToArray());
                string formatted = digits.Length > 0 && decimal.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out decimal val)
                    ? val.ToString("N0", CultureInfo.InvariantCulture)
                    : string.Empty;

                if (formatted == raw) return;

                formatting = true;
                tb.Text = formatted;
                int newCaret = 0, seen = 0;
                while (newCaret < formatted.Length && seen < digitsBeforeCaret)
                {
                    if (char.IsAsciiDigit(formatted[newCaret])) seen++;
                    newCaret++;
                }
                tb.CaretIndex = newCaret;
                formatting = false;
            };
        }
    }

    private static string GetProposedText(TextBox tb, string inserted)
        => tb.Text.Remove(tb.SelectionStart, tb.SelectionLength).Insert(tb.SelectionStart, inserted);

    private static bool IsValidNumericText(string text, bool allowDecimal)
    {
        bool seenSep = false;
        foreach (char c in text)
        {
            if (char.IsAsciiDigit(c)) continue;
            if (allowDecimal && (c is '.' or ',') && !seenSep)
            {
                seenSep = true;
                continue;
            }
            return false;
        }
        return true;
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

        if (mhMoi.GiaBanSi > mhMoi.GiaBanLe)
        {
            MessageBoxResult confirmSiLe = MessageBox.Show(
                "Giá bán sỉ đang cao hơn Giá bán lẻ. Bạn có chắc chắn muốn lưu?",
                "Cảnh báo giá sỉ > giá lẻ",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirmSiLe != MessageBoxResult.Yes) return;
        }

        if (mhMoi.GiaNhapGanNhat > 0m && (mhMoi.GiaBanLe <= mhMoi.GiaNhapGanNhat || mhMoi.GiaBanSi <= mhMoi.GiaNhapGanNhat))
        {
            MessageBoxResult confirm = MessageBox.Show(
                $"Giá bán lẻ hoặc Giá bán sỉ đang ≤ giá thu mua ({mhMoi.GiaNhapGanNhat:N0} VNĐ/kg). Bạn có chắc chắn muốn lưu?",
                "Cảnh báo bán lỗ",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;
        }

        MatHangKetQua = mhMoi;
        DialogResult = true;
    }

    private async void btn_LichSuGia_Click(object sender, RoutedEventArgs e)
    {
        if (_matHangGoc is null) return;
        btn_LichSuGia.IsEnabled = false;
        try
        {
            List<LichSuBangGiaDto> apiRows = await ApiClient.Instance.GetPriceHistoryAsync(_matHangGoc.MaMH);
            List<LichSuGiaDTO> dsLichSu = HangHoaGiaBLL.ChuyenDoiLichSuGia(_matHangGoc.MaSKU, apiRows);
            frmLichSuGia popup = new(_matHangGoc, dsLichSu) { Owner = this };
            popup.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể tải lịch sử giá", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_LichSuGia.IsEnabled = true;
        }
    }

    private void btn_XoaVinhVien_Click(object sender, RoutedEventArgs e)
    {
        if (_matHangGoc is null) return;
        MessageBoxResult xacNhan = MessageBox.Show(
            $"Xóa mặt hàng \"{_matHangGoc.TenMH}\" ({_matHangGoc.MaSKU})?\n\n• Nếu tồn kho = 0 và chưa phát sinh giao dịch: xóa vĩnh viễn khỏi cơ sở dữ liệu.\n• Nếu đã có hóa đơn, phiếu nhập, kiểm kê hoặc còn tồn kho: hệ thống sẽ chặn xóa cứng và tự động chuyển sang Ngừng kinh doanh.",
            "Xác nhận xóa mặt hàng",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (xacNhan != MessageBoxResult.Yes) return;

        DaYeuCauXoa = true;
        DialogResult = true;
    }

    private void btn_HuyBo_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
