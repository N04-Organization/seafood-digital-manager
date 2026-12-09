using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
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
        _dsDanhMucMaHang = HangHoaGiaBLL.TaoMockDanhMucMaHangChuan(dsHienCo);
        _matHangGoc = matHangSua;
        _laThemMoi = matHangSua is null;

        cbo_MaSKU.ItemsSource = _dsDanhMucMaHang;
        cbo_MaNhom.ItemsSource = dsNhom;

        List<KhoBeDTO> dsKhoTuyChon = new()
        {
            new KhoBeDTO { MaKhoBe = string.Empty, TenKhoBe = "(Chưa gán — mặc định null)" }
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
            txt_NguongTonToiThieu.Text = matHangSua.NguongTonToiThieu.ToString("0.###", CultureInfo.InvariantCulture);
        }

        CapNhatTrangThaiNguongSi();
        CapNhatBienLaiDuKien();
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
        if (cbo_MaNhom.SelectedItem is NhomHangDTO nhom && !nhom.NguongKgGiaSi.HasValue && sender == txt_GiaBanLe)
        {
            txt_GiaBanSi.Text = txt_GiaBanLe.Text;
        }

        CapNhatBienLaiDuKien();
    }

    private void CapNhatTrangThaiNguongSi()
    {
        if (cbo_MaNhom.SelectedItem is not NhomHangDTO nhom)
        {
            return;
        }

        if (nhom.NguongKgGiaSi.HasValue)
        {
            lbl_ThongTinNguongSi.Text = $"Quy tắc nhóm: Tự động áp Giá sỉ khi khách mua tổng ≥ {nhom.NguongKgGiaSi.Value:0.###} kg.";
            txt_GiaBanSi.IsEnabled = true;
        }
        else
        {
            lbl_ThongTinNguongSi.Text = "Quy tắc nhóm: Nhóm cao cấp chỉ bán lẻ (không áp dụng giá sỉ).";
            txt_GiaBanSi.IsEnabled = false;
            txt_GiaBanSi.Text = txt_GiaBanLe.Text;
        }
    }

    private void CapNhatBienLaiDuKien()
    {
        TryParseSo(txt_GiaNhapGanNhat.Text, out decimal giaNhap);
        TryParseSo(txt_GiaBanLe.Text, out decimal giaLe);
        TryParseSo(txt_GiaBanSi.Text, out decimal giaSi);

        decimal bienLe = HangHoaGiaBLL.TinhBienLaiPhanTram(giaLe, giaNhap);
        bool coGiaSi = cbo_MaNhom.SelectedItem is NhomHangDTO { NguongKgGiaSi: not null };

        if (coGiaSi)
        {
            decimal bienSi = HangHoaGiaBLL.TinhBienLaiPhanTram(giaSi, giaNhap);
            lbl_BienLaiDuKien.Text = $"Biên lãi dự kiến: Lẻ {bienLe:+0.0;-0.0;0.0}% | Sỉ {bienSi:+0.0;-0.0;0.0}%";
        }
        else
        {
            lbl_BienLaiDuKien.Text = $"Biên lãi dự kiến: Lẻ {bienLe:+0.0;-0.0;0.0}% (Không áp giá sỉ)";
        }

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

        decimal giaBanSi = giaBanLe;
        if (nhomChon?.NguongKgGiaSi.HasValue == true)
        {
            if (!TryParseSo(txt_GiaBanSi.Text, out giaBanSi))
            {
                MessageBox.Show("Vui lòng nhập Giá bán sỉ hợp lệ.", "Dữ liệu chưa hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        string maSku = (cbo_MaSKU.SelectedValue as string ?? cbo_MaSKU.Text).Trim().ToUpperInvariant();
        string? maKhoBe = string.IsNullOrWhiteSpace(khoChon?.MaKhoBe) ? null : khoChon.MaKhoBe;

        MatHangDTO mhMoi = new()
        {
            MaSKU = maSku,
            TenMH = txt_TenMH.Text.Trim(),
            MaNhom = nhomChon?.MaNhom ?? string.Empty,
            TenNhom = nhomChon?.TenNhom ?? string.Empty,
            NguongKgGiaSi = nhomChon?.NguongKgGiaSi,
            MaKhoBe = maKhoBe,
            TenKhoBe = maKhoBe is null ? "Chưa gán" : khoChon!.TenKhoBe,
            PhanLoaiHang = cbo_PhanLoaiHang.SelectedItem?.ToString() ?? "Tươi sống",
            GiaNhapGanNhat = giaNhap,
            GiaBanLe = giaBanLe,
            GiaBanSi = giaBanSi,
            SoLuongTon = soTon,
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
