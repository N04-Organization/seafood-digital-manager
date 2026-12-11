using System.Windows;
using System.Windows.Controls;
using GUI.BLL;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class ucDoiTac : UserControl
{
    private List<KhachHangDto> _dsKhachHang = new();
    private List<NhaCungCapDto> _dsNhaCungCap = new();
    private int? _maKHDangSua;
    private bool _khDangSuaLaMacDinh;
    private int? _maNCCDangSua;
    private bool _daNapLanDau;

    /// <summary>Yêu cầu MainWindow chuyển sang màn hình Công nợ & Sổ quỹ: (tabIndex, maKH, maNCC).</summary>
    public event Action<int, int?, int?>? YeuCauMoCongNo;

    public ucDoiTac()
    {
        InitializeComponent();
        KhoDuLieuChung.DuLieuThayDoi += OnKhoChungThayDoi;
        Unloaded += (_, _) => KhoDuLieuChung.DuLieuThayDoi -= OnKhoChungThayDoi;
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        ApDungPhanQuyenHienThi();
        if (!_daNapLanDau)
        {
            _daNapLanDau = true;
            await TaiDuLieuAsync();
        }
    }

    private void OnKhoChungThayDoi()
    {
        if (!IsLoaded) return;
        Dispatcher.InvokeAsync(async () =>
        {
            if (IsVisible)
            {
                await TaiDuLieuAsync();
            }
        });
    }

    private void ApDungPhanQuyenHienThi()
    {
        bool isOwner = SessionContext.IsOwner;
        lbl_QuyenDoiTac.Text = isOwner ? "Quyền: Chủ sở hữu" : "Quyền: Nhân viên";
        bd_GhiChuQuyenKH.Visibility = isOwner ? Visibility.Collapsed : Visibility.Visible;

        if (!isOwner)
        {
            ChonComboBoxTag(cbo_LoaiKH, CustomerTypes.KhachLe);
            cbo_LoaiKH.IsEnabled = false;
        }
        else
        {
            cbo_LoaiKH.IsEnabled = true;
        }
    }

    public async Task TaiDuLieuAsync()
    {
        if (!SessionContext.IsAuthenticated) return;

        try
        {
            bool onlyActiveKh = chk_HienKHDaNgung.IsChecked != true;
            bool onlyActiveNcc = chk_HienNCCDaNgung.IsChecked != true;

            Task<List<KhachHangDto>> tKh = ApiClient.Instance.GetCustomersAsync(loai: null, onlyActive: onlyActiveKh);
            Task<List<NhaCungCapDto>> tNcc = ApiClient.Instance.GetSuppliersAsync(onlyActive: onlyActiveNcc);
            await Task.WhenAll(tKh, tNcc);

            _dsKhachHang = tKh.Result;
            _dsNhaCungCap = tNcc.Result;

            LocVaHienThiKhachHang();
            LocVaHienThiNhaCungCap();
            CapNhatKpiHeader();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể tải danh sách đối tác", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CapNhatKpiHeader()
    {
        int khHoatDong = _dsKhachHang.Count(x => x.TrangThai);
        int nccHoatDong = _dsNhaCungCap.Count(x => x.TrangThai);
        decimal tongPhaiThu = _dsKhachHang.Sum(x => x.DuNoPhaiThu);
        decimal tongPhaiTra = _dsNhaCungCap.Sum(x => x.DuNoPhaiTra);

        lbl_KpiKhachHang.Text = $"{khHoatDong} khách hàng";
        lbl_KpiPhaiThu.Text = $"Phải thu: {tongPhaiThu:N0} đ";
        lbl_KpiNhaCungCap.Text = $"{nccHoatDong} nhà cung cấp";
        lbl_KpiPhaiTra.Text = $"Phải trả: {tongPhaiTra:N0} đ";
    }

    private void LocVaHienThiKhachHang()
    {
        string kw = (txt_TimKhachHang.Text ?? string.Empty).Trim();
        string loai = (cbo_LocLoaiKH.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? string.Empty;

        IEnumerable<KhachHangDto> q = _dsKhachHang;
        if (!string.IsNullOrEmpty(loai))
        {
            q = q.Where(x => string.Equals(x.LoaiKhachHang, loai, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrEmpty(kw))
        {
            q = q.Where(x =>
                x.TenKH.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(x.SoDienThoai) && x.SoDienThoai.Contains(kw, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrEmpty(x.DiaChi) && x.DiaChi.Contains(kw, StringComparison.OrdinalIgnoreCase)));
        }

        List<KhachHangRowVM> rows = q.Select(x => new KhachHangRowVM(x)).ToList();
        dg_KhachHang.ItemsSource = rows;

        if (_maKHDangSua.HasValue)
        {
            KhachHangRowVM? match = rows.FirstOrDefault(r => r.MaKH == _maKHDangSua.Value);
            if (match is not null)
            {
                dg_KhachHang.SelectedItem = match;
            }
        }
    }

    private void LocVaHienThiNhaCungCap()
    {
        string kw = (txt_TimNCC.Text ?? string.Empty).Trim();
        string loai = (cbo_LocLoaiNCC.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? string.Empty;

        IEnumerable<NhaCungCapDto> q = _dsNhaCungCap;
        if (!string.IsNullOrEmpty(loai))
        {
            q = q.Where(x => string.Equals(x.LoaiNCC, loai, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrEmpty(kw))
        {
            q = q.Where(x =>
                x.TenNCC.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrEmpty(x.SoDienThoai) && x.SoDienThoai.Contains(kw, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrEmpty(x.NganHang) && x.NganHang.Contains(kw, StringComparison.OrdinalIgnoreCase))
                || (!string.IsNullOrEmpty(x.SoTaiKhoan) && x.SoTaiKhoan.Contains(kw, StringComparison.OrdinalIgnoreCase)));
        }

        List<NhaCungCapRowVM> rows = q.Select(x => new NhaCungCapRowVM(x)).ToList();
        dg_NhaCungCap.ItemsSource = rows;

        if (_maNCCDangSua.HasValue)
        {
            NhaCungCapRowVM? match = rows.FirstOrDefault(r => r.MaNCC == _maNCCDangSua.Value);
            if (match is not null)
            {
                dg_NhaCungCap.SelectedItem = match;
            }
        }
    }

    private void DatLaiFormKhachHang()
    {
        _maKHDangSua = null;
        _khDangSuaLaMacDinh = false;
        dg_KhachHang.SelectedItem = null;

        lbl_TieuDeFormKH.Text = "Thêm Khách hàng mới";
        lbl_BadgeCheDoKH.Text = "Thêm mới";
        txt_TenKH.Text = string.Empty;
        txt_SdtKH.Text = string.Empty;
        txt_DiaChiKH.Text = string.Empty;
        chk_TrangThaiKH.IsChecked = true;

        bool isOwner = SessionContext.IsOwner;
        txt_TenKH.IsEnabled = true;
        txt_SdtKH.IsEnabled = true;
        txt_DiaChiKH.IsEnabled = true;
        chk_TrangThaiKH.IsEnabled = true;
        cbo_LoaiKH.IsEnabled = isOwner;
        ChonComboBoxTag(cbo_LoaiKH, isOwner ? CustomerTypes.DaiLy : CustomerTypes.KhachLe);
        btn_LuuKH.IsEnabled = true;

        lbl_DuNoKHChiTiet.Text = "0 đ";
        btn_ThuNoNhanhKH.IsEnabled = false;
        btn_XemSoNoKH.IsEnabled = false;
        txt_TenKH.Focus();
    }

    private void DatLaiFormNhaCungCap()
    {
        _maNCCDangSua = null;
        dg_NhaCungCap.SelectedItem = null;

        lbl_TieuDeFormNCC.Text = "Thêm Nhà cung cấp mới";
        lbl_BadgeCheDoNCC.Text = "Thêm mới";
        txt_TenNCC.Text = string.Empty;
        txt_SdtNCC.Text = string.Empty;
        txt_DiaChiNCC.Text = string.Empty;
        txt_NganHangNCC.Text = string.Empty;
        txt_SoTaiKhoanNCC.Text = string.Empty;
        chk_TrangThaiNCC.IsChecked = true;
        ChonComboBoxTag(cbo_LoaiNCC, "ThuongLai");

        lbl_DuNoNCCChiTiet.Text = "0 đ";
        btn_ChiTraNoNhanhNCC.IsEnabled = false;
        btn_XemSoNoNCC.IsEnabled = false;
        txt_TenNCC.Focus();
    }

    private void dg_KhachHang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_KhachHang.SelectedItem is not KhachHangRowVM row) return;

        KhachHangDto kh = row.Goc;
        _maKHDangSua = kh.MaKH;
        _khDangSuaLaMacDinh = kh.LaMacDinh;

        lbl_TieuDeFormKH.Text = $"Chi tiết Khách hàng #{kh.MaKH}";
        lbl_BadgeCheDoKH.Text = kh.LaMacDinh ? "Mặc định" : "Chỉnh sửa";
        txt_TenKH.Text = kh.TenKH;
        txt_SdtKH.Text = kh.SoDienThoai ?? string.Empty;
        txt_DiaChiKH.Text = kh.DiaChi ?? string.Empty;
        chk_TrangThaiKH.IsChecked = kh.TrangThai;
        ChonComboBoxTag(cbo_LoaiKH, kh.LoaiKhachHang);

        bool coTheSua = !kh.LaMacDinh && (SessionContext.IsOwner || kh.LoaiKhachHang == CustomerTypes.KhachLe);
        txt_TenKH.IsEnabled = coTheSua;
        txt_SdtKH.IsEnabled = coTheSua;
        txt_DiaChiKH.IsEnabled = coTheSua;
        chk_TrangThaiKH.IsEnabled = coTheSua;
        cbo_LoaiKH.IsEnabled = !kh.LaMacDinh && SessionContext.IsOwner;
        btn_LuuKH.IsEnabled = coTheSua;

        lbl_DuNoKHChiTiet.Text = $"{kh.DuNoPhaiThu:N0} đ";
        btn_ThuNoNhanhKH.IsEnabled = kh.DuNoPhaiThu > 0m && kh.LoaiKhachHang != CustomerTypes.KhachLe;
        btn_XemSoNoKH.IsEnabled = SessionContext.IsOwner;
    }

    private void dg_NhaCungCap_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_NhaCungCap.SelectedItem is not NhaCungCapRowVM row) return;

        NhaCungCapDto ncc = row.Goc;
        _maNCCDangSua = ncc.MaNCC;

        lbl_TieuDeFormNCC.Text = $"Chi tiết Nhà cung cấp #{ncc.MaNCC}";
        lbl_BadgeCheDoNCC.Text = "Chỉnh sửa";
        txt_TenNCC.Text = ncc.TenNCC;
        txt_SdtNCC.Text = ncc.SoDienThoai ?? string.Empty;
        txt_DiaChiNCC.Text = ncc.DiaChi ?? string.Empty;
        txt_NganHangNCC.Text = ncc.NganHang ?? string.Empty;
        txt_SoTaiKhoanNCC.Text = ncc.SoTaiKhoan ?? string.Empty;
        chk_TrangThaiNCC.IsChecked = ncc.TrangThai;
        ChonComboBoxTag(cbo_LoaiNCC, ncc.LoaiNCC);

        lbl_DuNoNCCChiTiet.Text = $"{ncc.DuNoPhaiTra:N0} đ";
        btn_ChiTraNoNhanhNCC.IsEnabled = ncc.DuNoPhaiTra > 0m;
        btn_XemSoNoNCC.IsEnabled = SessionContext.IsOwner;
    }

    private async void btn_LuuKH_Click(object sender, RoutedEventArgs e)
    {
        if (_khDangSuaLaMacDinh)
        {
            MessageBox.Show("Không thể chỉnh sửa bản ghi hệ thống Khách lẻ vãng lai.", "Cảnh báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string ten = (txt_TenKH.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(ten))
        {
            MessageBox.Show("Vui lòng nhập Tên khách hàng.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_TenKH.Focus();
            return;
        }

        string loai = SessionContext.IsOwner
            ? ((cbo_LoaiKH.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? CustomerTypes.KhachLe)
            : CustomerTypes.KhachLe;

        string? sdt = string.IsNullOrWhiteSpace(txt_SdtKH.Text) ? null : txt_SdtKH.Text.Trim();
        string? diaChi = string.IsNullOrWhiteSpace(txt_DiaChiKH.Text) ? null : txt_DiaChiKH.Text.Trim();
        bool trangThai = chk_TrangThaiKH.IsChecked == true;

        btn_LuuKH.IsEnabled = false;
        try
        {
            CreatedIdResponse res = await ApiClient.Instance.SaveCustomerAsync(new SaveKhachHangRequest(
                _maKHDangSua, ten, loai, sdt, diaChi, trangThai));
            _maKHDangSua = res.Id;

            await TaiDuLieuAsync();
            await KhoDuLieuChung.NapTuApiAsync();

            MessageBox.Show(
                $"Đã lưu thông tin khách hàng \"{ten}\" (Mã KH-{res.Id:D3}) vào SQL Server.",
                "Lưu thành công",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lưu khách hàng", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_LuuKH.IsEnabled = !_khDangSuaLaMacDinh;
        }
    }

    private async void btn_LuuNCC_Click(object sender, RoutedEventArgs e)
    {
        string ten = (txt_TenNCC.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(ten))
        {
            MessageBox.Show("Vui lòng nhập Tên nhà cung cấp.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_TenNCC.Focus();
            return;
        }

        string loai = (cbo_LoaiNCC.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ThuongLai";
        string? sdt = string.IsNullOrWhiteSpace(txt_SdtNCC.Text) ? null : txt_SdtNCC.Text.Trim();
        string? diaChi = string.IsNullOrWhiteSpace(txt_DiaChiNCC.Text) ? null : txt_DiaChiNCC.Text.Trim();
        string? stk = string.IsNullOrWhiteSpace(txt_SoTaiKhoanNCC.Text) ? null : txt_SoTaiKhoanNCC.Text.Trim();
        string? nganHang = string.IsNullOrWhiteSpace(txt_NganHangNCC.Text) ? null : txt_NganHangNCC.Text.Trim();
        bool trangThai = chk_TrangThaiNCC.IsChecked == true;

        btn_LuuNCC.IsEnabled = false;
        try
        {
            CreatedIdResponse res = await ApiClient.Instance.SaveSupplierAsync(new SaveNhaCungCapRequest(
                _maNCCDangSua, ten, loai, sdt, diaChi, stk, nganHang, trangThai));
            _maNCCDangSua = res.Id;

            await TaiDuLieuAsync();
            await KhoDuLieuChung.NapTuApiAsync();

            MessageBox.Show(
                $"Đã lưu thông tin nhà cung cấp \"{ten}\" (Mã NCC-{res.Id:D3}) vào SQL Server.",
                "Lưu thành công",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lưu nhà cung cấp", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_LuuNCC.IsEnabled = true;
        }
    }

    private void txt_TimKhachHang_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimKH.Visibility = string.IsNullOrEmpty(txt_TimKhachHang.Text) ? Visibility.Visible : Visibility.Collapsed;
        LocVaHienThiKhachHang();
    }

    private void cbo_LocLoaiKH_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) LocVaHienThiKhachHang();
    }

    private async void chk_HienKHDaNgung_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) await TaiDuLieuAsync();
    }

    private async void btn_LamMoiKH_Click(object sender, RoutedEventArgs e) => await TaiDuLieuAsync();
    private void btn_ThemMoiKH_Click(object sender, RoutedEventArgs e) => DatLaiFormKhachHang();

    private void txt_TimNCC_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimNCC.Visibility = string.IsNullOrEmpty(txt_TimNCC.Text) ? Visibility.Visible : Visibility.Collapsed;
        LocVaHienThiNhaCungCap();
    }

    private void cbo_LocLoaiNCC_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) LocVaHienThiNhaCungCap();
    }

    private async void chk_HienNCCDaNgung_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) await TaiDuLieuAsync();
    }

    private async void btn_LamMoiNCC_Click(object sender, RoutedEventArgs e) => await TaiDuLieuAsync();
    private void btn_ThemMoiNCC_Click(object sender, RoutedEventArgs e) => DatLaiFormNhaCungCap();

    private void btn_KpiKhachHang_Click(object sender, RoutedEventArgs e) => tab_DoiTac.SelectedIndex = 0;
    private void btn_KpiPhaiThu_Click(object sender, RoutedEventArgs e) => YeuCauMoCongNo?.Invoke(0, null, null);
    private void btn_KpiNhaCungCap_Click(object sender, RoutedEventArgs e) => tab_DoiTac.SelectedIndex = 1;
    private void btn_KpiPhaiTra_Click(object sender, RoutedEventArgs e) => YeuCauMoCongNo?.Invoke(0, null, null);

    private void btn_ThuNoNhanhKH_Click(object sender, RoutedEventArgs e)
    {
        if (_maKHDangSua.HasValue)
            YeuCauMoCongNo?.Invoke(0, _maKHDangSua.Value, null);
    }

    private void btn_XemSoNoKH_Click(object sender, RoutedEventArgs e)
    {
        if (_maKHDangSua.HasValue)
            YeuCauMoCongNo?.Invoke(3, _maKHDangSua.Value, null);
    }

    private void btn_ChiTraNoNhanhNCC_Click(object sender, RoutedEventArgs e)
    {
        if (_maNCCDangSua.HasValue)
            YeuCauMoCongNo?.Invoke(0, null, _maNCCDangSua.Value);
    }

    private void btn_XemSoNoNCC_Click(object sender, RoutedEventArgs e)
    {
        if (_maNCCDangSua.HasValue)
            YeuCauMoCongNo?.Invoke(3, null, _maNCCDangSua.Value);
    }

    private static void ChonComboBoxTag(ComboBox cbo, string tag)
    {
        foreach (object item in cbo.Items)
        {
            if (item is ComboBoxItem cbi && string.Equals(cbi.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                cbo.SelectedItem = cbi;
                return;
            }
        }
    }

    private sealed class KhachHangRowVM
    {
        public KhachHangDto Goc { get; }
        public int MaKH => Goc.MaKH;
        public string MaHienThi => $"KH-{Goc.MaKH:D3}";
        public string TenKH => Goc.TenKH;
        public decimal DuNoPhaiThu => Goc.DuNoPhaiThu;
        public string SoDienThoaiHienThi => string.IsNullOrWhiteSpace(Goc.SoDienThoai) ? "—" : Goc.SoDienThoai;
        public string DiaChiHienThi => string.IsNullOrWhiteSpace(Goc.DiaChi) ? "—" : Goc.DiaChi;
        public Visibility HienThiMacDinh => Goc.LaMacDinh ? Visibility.Visible : Visibility.Collapsed;

        public string TenLoaiHienThi => Goc.LoaiKhachHang switch
        {
            CustomerTypes.DaiLy => "Đại lý",
            CustomerTypes.NhaHang => "Nhà hàng",
            _ => "Khách lẻ"
        };

        public string MauNenLoai => Goc.LoaiKhachHang switch
        {
            CustomerTypes.DaiLy => "#EFF6FF",
            CustomerTypes.NhaHang => "#F5F3FF",
            _ => "#F1F5F9"
        };

        public string MauChuLoai => Goc.LoaiKhachHang switch
        {
            CustomerTypes.DaiLy => "#0070F4",
            CustomerTypes.NhaHang => "#7C3AED",
            _ => "#475569"
        };

        public string MauDuNo => Goc.DuNoPhaiThu > 0m ? "#D97706" : "#64748B";
        public string TenTrangThai => Goc.TrangThai ? "Hoạt động" : "Ngưng HĐ";
        public string MauNenTrangThai => Goc.TrangThai ? "#DCFCE7" : "#FEE2E2";
        public string MauChuTrangThai => Goc.TrangThai ? "#15803D" : "#DC2626";

        public KhachHangRowVM(KhachHangDto goc) => Goc = goc;
    }

    private sealed class NhaCungCapRowVM
    {
        public NhaCungCapDto Goc { get; }
        public int MaNCC => Goc.MaNCC;
        public string MaHienThi => $"NCC-{Goc.MaNCC:D3}";
        public string TenNCC => Goc.TenNCC;
        public decimal DuNoPhaiTra => Goc.DuNoPhaiTra;
        public string SoDienThoaiHienThi => string.IsNullOrWhiteSpace(Goc.SoDienThoai) ? "—" : Goc.SoDienThoai;
        public string TaiKhoanHienThi =>
            string.IsNullOrWhiteSpace(Goc.NganHang) && string.IsNullOrWhiteSpace(Goc.SoTaiKhoan)
                ? "—"
                : $"{Goc.NganHang} • {Goc.SoTaiKhoan}".Trim(' ', '•');

        public string TenLoaiHienThi => Goc.LoaiNCC == "HoNuoi" ? "Hộ nuôi" : "Thương lái";
        public string MauNenLoai => Goc.LoaiNCC == "HoNuoi" ? "#F0FDF4" : "#ECFEFF";
        public string MauChuLoai => Goc.LoaiNCC == "HoNuoi" ? "#15803D" : "#0E7490";

        public string MauDuNo => Goc.DuNoPhaiTra > 0m ? "#DC2626" : "#64748B";
        public string TenTrangThai => Goc.TrangThai ? "Hoạt động" : "Ngưng HĐ";
        public string MauNenTrangThai => Goc.TrangThai ? "#DCFCE7" : "#FEE2E2";
        public string MauChuTrangThai => Goc.TrangThai ? "#15803D" : "#DC2626";

        public NhaCungCapRowVM(NhaCungCapDto goc) => Goc = goc;
    }
}
