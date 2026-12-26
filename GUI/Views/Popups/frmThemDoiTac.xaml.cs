using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views.Popups;

public partial class frmThemDoiTac : Window
{
    private static readonly Brush CheDoThemBgBrush = TaoBrushDongBang(219, 234, 254);
    private static readonly Brush CheDoThemFgBrush = TaoBrushDongBang(0, 112, 244);
    private static readonly Brush CheDoSuaBgBrush = TaoBrushDongBang(220, 252, 231);
    private static readonly Brush CheDoSuaFgBrush = TaoBrushDongBang(21, 128, 61);
    private static readonly Brush CheDoChiXemBgBrush = TaoBrushDongBang(254, 243, 199);
    private static readonly Brush CheDoChiXemFgBrush = TaoBrushDongBang(146, 64, 14);
    private static readonly Brush DuNoPhaiThuBrush = TaoBrushDongBang(249, 115, 22);
    private static readonly Brush DuNoPhaiTraBrush = TaoBrushDongBang(220, 38, 38);

    private static Brush TaoBrushDongBang(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private readonly bool _laNhaCungCap;
    private readonly int? _maDoiTacDangSua;
    private readonly bool _laMacDinh;
    private bool _coTheSua = true;
    private bool _dangLuu;

    public int? MaDoiTacKetQua { get; private set; }
    public (int TabIndex, int? MaKH, int? MaNCC)? YeuCauMoCongNo { get; private set; }

    public frmThemDoiTac(bool laNhaCungCap)
    {
        InitializeComponent();
        _laNhaCungCap = laNhaCungCap;
        _coTheSua = true;

        KhoiTaoKhungTheoLoai();
        ApDungCheDoThemMoi();
        Loaded += (_, _) => txt_TenDoiTac.Focus();
        PreviewKeyDown += FrmThemDoiTac_PreviewKeyDown;
    }

    public frmThemDoiTac(KhachHangDto kh)
    {
        InitializeComponent();
        _laNhaCungCap = false;
        _maDoiTacDangSua = kh.MaKH;
        _laMacDinh = kh.LaMacDinh;

        KhoiTaoKhungTheoLoai();
        NapChiTietKhachHang(kh);
        Loaded += (_, _) => (txt_TenDoiTac.IsEnabled ? (Control)txt_TenDoiTac : btn_HuyBo).Focus();
        PreviewKeyDown += FrmThemDoiTac_PreviewKeyDown;
    }

    public frmThemDoiTac(NhaCungCapDto ncc)
    {
        InitializeComponent();
        _laNhaCungCap = true;
        _maDoiTacDangSua = ncc.MaNCC;
        _coTheSua = true;

        KhoiTaoKhungTheoLoai();
        NapChiTietNhaCungCap(ncc);
        Loaded += (_, _) => txt_TenDoiTac.Focus();
        PreviewKeyDown += FrmThemDoiTac_PreviewKeyDown;
    }

    private void KhoiTaoKhungTheoLoai()
    {
        cbo_LoaiDoiTac.Items.Clear();
        btn_XemSoNo.Visibility = SessionContext.IsOwner ? Visibility.Visible : Visibility.Collapsed;

        if (_laNhaCungCap)
        {
            lbl_TenDoiTac.Text = "Tên nhà cung cấp / Chủ vựa / Hộ nuôi *";
            lbl_LoaiDoiTac.Text = "Loại nhà cung cấp *";
            lbl_DiaChi.Text = "Địa chỉ / Vùng nuôi / Bến cảng";
            chk_TrangThai.Content = "Đang hoạt động (cho phép lập phiếu thu mua)";
            lbl_TieuDeCongNo.Text = "CÔNG NỢ PHẢI TRẢ HIỆN TẠI";
            lbl_DuNoChiTiet.Foreground = DuNoPhaiTraBrush;
            btn_XuLyNoNhanh.Content = "Chi trả nợ ngay";
            btn_LuuDoiTac.Content = "Lưu nhà cung cấp";

            bd_GhiChuQuyen.Visibility = Visibility.Collapsed;
            pnl_NganHang.Visibility = Visibility.Visible;

            cbo_LoaiDoiTac.Items.Add(new ComboBoxItem { Content = "Thương lái", Tag = "ThuongLai", IsSelected = true });
            cbo_LoaiDoiTac.Items.Add(new ComboBoxItem { Content = "Hộ nuôi", Tag = "HoNuoi" });
            return;
        }

        lbl_TenDoiTac.Text = "Tên khách hàng *";
        lbl_LoaiDoiTac.Text = "Nhóm khách hàng *";
        lbl_DiaChi.Text = "Địa chỉ giao hàng / Liên hệ";
        chk_TrangThai.Content = "Đang hoạt động (cho phép lập hóa đơn / giao dịch)";
        lbl_TieuDeCongNo.Text = "CÔNG NỢ PHẢI THU HIỆN TẠI";
        lbl_DuNoChiTiet.Foreground = DuNoPhaiThuBrush;
        btn_XuLyNoNhanh.Content = "Thu nợ ngay";
        btn_LuuDoiTac.Content = "Lưu khách hàng";

        bd_GhiChuQuyen.Visibility = SessionContext.IsOwner ? Visibility.Collapsed : Visibility.Visible;
        pnl_NganHang.Visibility = Visibility.Collapsed;

        cbo_LoaiDoiTac.Items.Add(new ComboBoxItem { Content = "Đại lý", Tag = CustomerTypes.DaiLy });
        cbo_LoaiDoiTac.Items.Add(new ComboBoxItem { Content = "Nhà hàng", Tag = CustomerTypes.NhaHang });
        cbo_LoaiDoiTac.Items.Add(new ComboBoxItem { Content = "Khách lẻ", Tag = CustomerTypes.KhachLe });
    }

    private void ApDungCheDoThemMoi()
    {
        if (_laNhaCungCap)
        {
            Title = "Thêm Nhà cung cấp mới";
            lbl_TieuDe.Text = "Thêm Nhà cung cấp mới";
            ChonComboBoxTag("ThuongLai");
            cbo_LoaiDoiTac.IsEnabled = true;
        }
        else
        {
            Title = "Thêm Khách hàng mới";
            lbl_TieuDe.Text = "Thêm Khách hàng mới";
            bool isOwner = SessionContext.IsOwner;
            ChonComboBoxTag(isOwner ? CustomerTypes.DaiLy : CustomerTypes.KhachLe);
            cbo_LoaiDoiTac.IsEnabled = isOwner;
        }

        lbl_BadgeCheDo.Text = "Thêm mới";
        bd_BadgeCheDo.Background = CheDoThemBgBrush;
        lbl_BadgeCheDo.Foreground = CheDoThemFgBrush;

        lbl_DuNoChiTiet.Text = "0 VNĐ";
        btn_XuLyNoNhanh.IsEnabled = false;
        btn_XemSoNo.IsEnabled = false;
    }

    private void NapChiTietKhachHang(KhachHangDto kh)
    {
        Title = $"Chi tiết Khách hàng #{kh.MaKH}";
        lbl_TieuDe.Text = $"Chi tiết Khách hàng #{kh.MaKH}";

        _coTheSua = !kh.LaMacDinh && (SessionContext.IsOwner || kh.LoaiKhachHang == CustomerTypes.KhachLe);
        lbl_BadgeCheDo.Text = kh.LaMacDinh ? "Mặc định" : _coTheSua ? "Chỉnh sửa" : "Chỉ xem";
        bd_BadgeCheDo.Background = _coTheSua ? CheDoSuaBgBrush : CheDoChiXemBgBrush;
        lbl_BadgeCheDo.Foreground = _coTheSua ? CheDoSuaFgBrush : CheDoChiXemFgBrush;

        txt_TenDoiTac.Text = kh.TenKH;
        txt_SoDienThoai.Text = kh.SoDienThoai ?? string.Empty;
        txt_DiaChi.Text = kh.DiaChi ?? string.Empty;
        chk_TrangThai.IsChecked = kh.TrangThai;
        ChonComboBoxTag(kh.LoaiKhachHang);

        txt_TenDoiTac.IsEnabled = _coTheSua;
        txt_SoDienThoai.IsEnabled = _coTheSua;
        txt_DiaChi.IsEnabled = _coTheSua;
        chk_TrangThai.IsEnabled = _coTheSua;
        cbo_LoaiDoiTac.IsEnabled = !kh.LaMacDinh && SessionContext.IsOwner;
        btn_LuuDoiTac.IsEnabled = _coTheSua;

        lbl_DuNoChiTiet.Text = $"{kh.DuNoPhaiThu:N0} VNĐ";
        btn_XuLyNoNhanh.IsEnabled = kh.DuNoPhaiThu > 0m && kh.LoaiKhachHang != CustomerTypes.KhachLe;
        btn_XemSoNo.IsEnabled = SessionContext.IsOwner;
    }

    private void NapChiTietNhaCungCap(NhaCungCapDto ncc)
    {
        Title = $"Chi tiết Nhà cung cấp #{ncc.MaNCC}";
        lbl_TieuDe.Text = $"Chi tiết Nhà cung cấp #{ncc.MaNCC}";

        lbl_BadgeCheDo.Text = "Chỉnh sửa";
        bd_BadgeCheDo.Background = CheDoSuaBgBrush;
        lbl_BadgeCheDo.Foreground = CheDoSuaFgBrush;

        txt_TenDoiTac.Text = ncc.TenNCC;
        txt_SoDienThoai.Text = ncc.SoDienThoai ?? string.Empty;
        txt_DiaChi.Text = ncc.DiaChi ?? string.Empty;
        txt_NganHang.Text = ncc.NganHang ?? string.Empty;
        txt_SoTaiKhoan.Text = ncc.SoTaiKhoan ?? string.Empty;
        chk_TrangThai.IsChecked = ncc.TrangThai;
        ChonComboBoxTag(ncc.LoaiNCC);

        lbl_DuNoChiTiet.Text = $"{ncc.DuNoPhaiTra:N0} VNĐ";
        btn_XuLyNoNhanh.IsEnabled = ncc.DuNoPhaiTra > 0m;
        btn_XemSoNo.IsEnabled = SessionContext.IsOwner;
    }

    private void ChonComboBoxTag(string tag)
    {
        foreach (object item in cbo_LoaiDoiTac.Items)
        {
            if (item is ComboBoxItem cbi && string.Equals(cbi.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                cbo_LoaiDoiTac.SelectedItem = cbi;
                return;
            }
        }
    }

    private void FrmThemDoiTac_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && cbo_LoaiDoiTac.IsDropDownOpen)
        {
            cbo_LoaiDoiTac.IsDropDownOpen = false;
            e.Handled = true;
        }
    }

    private void ChiNhapSo_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!e.Text.All(char.IsDigit))
        {
            e.Handled = true;
        }
    }

    private void btn_XuLyNoNhanh_Click(object sender, RoutedEventArgs e)
    {
        if (!_maDoiTacDangSua.HasValue) return;
        YeuCauMoCongNo = _laNhaCungCap ? (0, null, _maDoiTacDangSua.Value) : (0, _maDoiTacDangSua.Value, null);
        DialogResult = false;
    }

    private void btn_XemSoNo_Click(object sender, RoutedEventArgs e)
    {
        if (!_maDoiTacDangSua.HasValue) return;
        YeuCauMoCongNo = _laNhaCungCap ? (3, null, _maDoiTacDangSua.Value) : (3, _maDoiTacDangSua.Value, null);
        DialogResult = false;
    }

    private static string? ChuanHoaChuoiSo(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        string cleaned = input.Replace(" ", string.Empty)
            .Replace("-", string.Empty)
            .Replace(".", string.Empty)
            .Trim();
        return string.IsNullOrEmpty(cleaned) ? null : cleaned;
    }

    private async void btn_LuuDoiTac_Click(object sender, RoutedEventArgs e)
    {
        if (_dangLuu || !_coTheSua) return;

        if (!_laNhaCungCap && _laMacDinh)
        {
            MessageBox.Show("Không thể chỉnh sửa bản ghi hệ thống Khách lẻ vãng lai.", "Cảnh báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string ten = (txt_TenDoiTac.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(ten))
        {
            MessageBox.Show(
                _laNhaCungCap ? "Vui lòng nhập Tên nhà cung cấp." : "Vui lòng nhập Tên khách hàng.",
                "Thiếu thông tin",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            txt_TenDoiTac.Focus();
            return;
        }

        string? sdt = ChuanHoaChuoiSo(txt_SoDienThoai.Text);
        if (sdt is not null && (sdt.Length < 9 || sdt.Length > 15 || !sdt.All(char.IsDigit)))
        {
            MessageBox.Show(
                "Số điện thoại không hợp lệ (chỉ gồm 9–15 chữ số).",
                "Dữ liệu không hợp lệ",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            txt_SoDienThoai.Focus();
            return;
        }

        string? diaChi = string.IsNullOrWhiteSpace(txt_DiaChi.Text) ? null : txt_DiaChi.Text.Trim();
        bool trangThai = chk_TrangThai.IsChecked == true;

        string? stk = null;
        string? nganHang = null;
        if (_laNhaCungCap)
        {
            stk = ChuanHoaChuoiSo(txt_SoTaiKhoan.Text);
            if (stk is not null && (stk.Length < 6 || stk.Length > 25 || !stk.All(char.IsDigit)))
            {
                MessageBox.Show(
                    "Số tài khoản ngân hàng không hợp lệ (chỉ gồm 6–25 chữ số).",
                    "Dữ liệu không hợp lệ",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                txt_SoTaiKhoan.Focus();
                return;
            }
            nganHang = string.IsNullOrWhiteSpace(txt_NganHang.Text) ? null : txt_NganHang.Text.Trim();
        }

        _dangLuu = true;
        btn_LuuDoiTac.IsEnabled = false;
        try
        {
            if (_laNhaCungCap)
            {
                string loaiNcc = (cbo_LoaiDoiTac.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ThuongLai";
                CreatedIdResponse res = await ApiClient.Instance.SaveSupplierAsync(
                    new SaveNhaCungCapRequest(_maDoiTacDangSua, ten, loaiNcc, sdt, diaChi, stk, nganHang, trangThai));

                MaDoiTacKetQua = res.Id;
                MessageBox.Show(
                    $"Đã lưu thông tin nhà cung cấp \"{ten}\" (Mã NCC-{res.Id:D3}) thành công.",
                    "Lưu thành công",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                string loaiKh = SessionContext.IsOwner
                    ? ((cbo_LoaiDoiTac.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? CustomerTypes.KhachLe)
                    : CustomerTypes.KhachLe;

                CreatedIdResponse res = await ApiClient.Instance.SaveCustomerAsync(
                    new SaveKhachHangRequest(_maDoiTacDangSua, ten, loaiKh, sdt, diaChi, trangThai));

                MaDoiTacKetQua = res.Id;
                MessageBox.Show(
                    $"Đã lưu thông tin khách hàng \"{ten}\" (Mã KH-{res.Id:D3}) thành công.",
                    "Lưu thành công",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }

            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                _laNhaCungCap ? "Không thể lưu nhà cung cấp" : "Không thể lưu khách hàng",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            _dangLuu = false;
            btn_LuuDoiTac.IsEnabled = _coTheSua;
        }
    }

    private void btn_HuyBo_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
