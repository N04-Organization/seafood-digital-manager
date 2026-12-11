using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using GUI.BLL;
using GUI.Services;
using GUI.Views.Popups;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class ucDoiTac : UserControl
{
    private List<KhachHangDto> _dsKhachHang = new();
    private List<NhaCungCapDto> _dsNhaCungCap = new();
    private int? _maKHDangSua;
    private bool _khDangSuaLaMacDinh;
    private int? _maNCCDangSua;
    private bool _dangTuCapNhat;

    /// <summary>Yêu cầu MainWindow chuyển sang màn hình Công nợ & Sổ quỹ: (tabIndex, maKH, maNCC).</summary>
    public event Action<int, int?, int?>? YeuCauMoCongNo;

    public ucDoiTac()
    {
        InitializeComponent();
        Unloaded += (_, _) => KhoDuLieuChung.DuLieuThayDoi -= OnKhoChungThayDoi;
        PreviewKeyDown += UcDoiTac_PreviewKeyDown;
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= OnKhoChungThayDoi;
        KhoDuLieuChung.DuLieuThayDoi += OnKhoChungThayDoi;

        ApDungPhanQuyenHienThi();
        await TaiDuLieuAsync();

        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (tab_DoiTac.SelectedItem is TabItem activeTab) activeTab.Focus();
        });
    }

    private void OnKhoChungThayDoi()
    {
        if (!IsLoaded || _dangTuCapNhat) return;
        _ = Dispatcher.InvokeAsync(async () =>
        {
            if (IsVisible && !_dangTuCapNhat)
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
        if (chk_ChiConNoKH.IsChecked == true)
        {
            q = q.Where(x => x.DuNoPhaiThu > 0m);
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

        KhachHangRowVM? match = _maKHDangSua.HasValue
            ? rows.FirstOrDefault(r => r.MaKH == _maKHDangSua.Value)
            : null;

        if (match is not null)
        {
            dg_KhachHang.SelectedItem = match;
        }
        else if (rows.Count > 0)
        {
            dg_KhachHang.SelectedItem = rows[0];
        }
        else
        {
            DatTrangThaiChuaChonKhachHang();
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
        if (chk_ChiConNoNCC.IsChecked == true)
        {
            q = q.Where(x => x.DuNoPhaiTra > 0m);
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

        NhaCungCapRowVM? match = _maNCCDangSua.HasValue
            ? rows.FirstOrDefault(r => r.MaNCC == _maNCCDangSua.Value)
            : null;

        if (match is not null)
        {
            dg_NhaCungCap.SelectedItem = match;
        }
        else if (rows.Count > 0)
        {
            dg_NhaCungCap.SelectedItem = rows[0];
        }
        else
        {
            DatTrangThaiChuaChonNhaCungCap();
        }
    }

    private void DatTrangThaiChuaChonKhachHang()
    {
        _maKHDangSua = null;
        _khDangSuaLaMacDinh = false;

        lbl_TieuDeFormKH.Text = "Thông tin Khách hàng";
        lbl_BadgeCheDoKH.Text = "Chưa chọn";
        txt_TenKH.Text = string.Empty;
        txt_SdtKH.Text = string.Empty;
        txt_DiaChiKH.Text = string.Empty;
        chk_TrangThaiKH.IsChecked = true;
        ChonComboBoxTag(cbo_LoaiKH, SessionContext.IsOwner ? CustomerTypes.DaiLy : CustomerTypes.KhachLe);

        txt_TenKH.IsEnabled = false;
        txt_SdtKH.IsEnabled = false;
        txt_DiaChiKH.IsEnabled = false;
        chk_TrangThaiKH.IsEnabled = false;
        cbo_LoaiKH.IsEnabled = false;
        btn_LuuKH.IsEnabled = false;

        lbl_DuNoKHChiTiet.Text = "0 đ";
        btn_ThuNoNhanhKH.IsEnabled = false;
        btn_XemSoNoKH.IsEnabled = false;
    }

    private void DatTrangThaiChuaChonNhaCungCap()
    {
        _maNCCDangSua = null;

        lbl_TieuDeFormNCC.Text = "Thông tin Nhà cung cấp";
        lbl_BadgeCheDoNCC.Text = "Chưa chọn";
        txt_TenNCC.Text = string.Empty;
        txt_SdtNCC.Text = string.Empty;
        txt_DiaChiNCC.Text = string.Empty;
        txt_NganHangNCC.Text = string.Empty;
        txt_SoTaiKhoanNCC.Text = string.Empty;
        chk_TrangThaiNCC.IsChecked = true;
        ChonComboBoxTag(cbo_LoaiNCC, "ThuongLai");

        txt_TenNCC.IsEnabled = false;
        cbo_LoaiNCC.IsEnabled = false;
        txt_SdtNCC.IsEnabled = false;
        txt_DiaChiNCC.IsEnabled = false;
        txt_NganHangNCC.IsEnabled = false;
        txt_SoTaiKhoanNCC.IsEnabled = false;
        chk_TrangThaiNCC.IsEnabled = false;
        btn_LuuNCC.IsEnabled = false;

        lbl_DuNoNCCChiTiet.Text = "0 đ";
        btn_ChiTraNoNhanhNCC.IsEnabled = false;
        btn_XemSoNoNCC.IsEnabled = false;
    }

    private void dg_KhachHang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_KhachHang.SelectedItem is not KhachHangRowVM row)
        {
            DatTrangThaiChuaChonKhachHang();
            return;
        }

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
        if (dg_NhaCungCap.SelectedItem is not NhaCungCapRowVM row)
        {
            DatTrangThaiChuaChonNhaCungCap();
            return;
        }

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

        txt_TenNCC.IsEnabled = true;
        cbo_LoaiNCC.IsEnabled = true;
        txt_SdtNCC.IsEnabled = true;
        txt_DiaChiNCC.IsEnabled = true;
        txt_NganHangNCC.IsEnabled = true;
        txt_SoTaiKhoanNCC.IsEnabled = true;
        chk_TrangThaiNCC.IsEnabled = true;
        btn_LuuNCC.IsEnabled = true;

        lbl_DuNoNCCChiTiet.Text = $"{ncc.DuNoPhaiTra:N0} đ";
        btn_ChiTraNoNhanhNCC.IsEnabled = ncc.DuNoPhaiTra > 0m;
        btn_XemSoNoNCC.IsEnabled = SessionContext.IsOwner;
    }

    private async void btn_LuuKH_Click(object sender, RoutedEventArgs e)
    {
        if (!_maKHDangSua.HasValue)
        {
            MessageBox.Show("Vui lòng chọn khách hàng cần sửa hoặc bấm '+ Thêm mới'.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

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
        if (sdt is not null && (sdt.Length < 9 || sdt.Length > 15 || !sdt.All(char.IsDigit)))
        {
            MessageBox.Show("Số điện thoại không hợp lệ (chỉ gồm 9–15 chữ số).", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_SdtKH.Focus();
            return;
        }
        string? diaChi = string.IsNullOrWhiteSpace(txt_DiaChiKH.Text) ? null : txt_DiaChiKH.Text.Trim();
        bool trangThai = chk_TrangThaiKH.IsChecked == true;

        btn_LuuKH.IsEnabled = false;
        _dangTuCapNhat = true;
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
            _dangTuCapNhat = false;
            btn_LuuKH.IsEnabled = _maKHDangSua.HasValue && !_khDangSuaLaMacDinh;
        }
    }

    private async void btn_LuuNCC_Click(object sender, RoutedEventArgs e)
    {
        if (!_maNCCDangSua.HasValue)
        {
            MessageBox.Show("Vui lòng chọn nhà cung cấp cần sửa hoặc bấm '+ Thêm mới'.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string ten = (txt_TenNCC.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(ten))
        {
            MessageBox.Show("Vui lòng nhập Tên nhà cung cấp.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_TenNCC.Focus();
            return;
        }

        string loai = (cbo_LoaiNCC.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ThuongLai";
        string? sdt = string.IsNullOrWhiteSpace(txt_SdtNCC.Text) ? null : txt_SdtNCC.Text.Trim();
        if (sdt is not null && (sdt.Length < 9 || sdt.Length > 15 || !sdt.All(char.IsDigit)))
        {
            MessageBox.Show("Số điện thoại không hợp lệ (chỉ gồm 9–15 chữ số).", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_SdtNCC.Focus();
            return;
        }
        string? diaChi = string.IsNullOrWhiteSpace(txt_DiaChiNCC.Text) ? null : txt_DiaChiNCC.Text.Trim();
        string? stk = string.IsNullOrWhiteSpace(txt_SoTaiKhoanNCC.Text) ? null : txt_SoTaiKhoanNCC.Text.Trim();
        string? nganHang = string.IsNullOrWhiteSpace(txt_NganHangNCC.Text) ? null : txt_NganHangNCC.Text.Trim();
        bool trangThai = chk_TrangThaiNCC.IsChecked == true;

        btn_LuuNCC.IsEnabled = false;
        _dangTuCapNhat = true;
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
            _dangTuCapNhat = false;
            btn_LuuNCC.IsEnabled = _maNCCDangSua.HasValue;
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

    private void ChiNhapSo_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!e.Text.All(char.IsDigit)) e.Handled = true;
    }

    private void chk_ChiConNoKH_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) LocVaHienThiKhachHang();
    }

    private async void chk_HienKHDaNgung_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) await TaiDuLieuAsync();
    }

    private async void btn_LamMoiKH_Click(object sender, RoutedEventArgs e)
    {
        txt_TimKhachHang.Text = string.Empty;
        cbo_LocLoaiKH.SelectedIndex = 0;
        chk_ChiConNoKH.IsChecked = false;
        chk_HienKHDaNgung.IsChecked = false;
        await TaiDuLieuAsync();
    }

    private async void btn_ThemMoiKH_Click(object sender, RoutedEventArgs e)
    {
        frmThemDoiTac popup = new(laNhaCungCap: false)
        {
            Owner = Window.GetWindow(this)
        };

        if (popup.ShowDialog() != true || !popup.MaDoiTacMoi.HasValue) return;

        _maKHDangSua = popup.MaDoiTacMoi.Value;
        _dangTuCapNhat = true;
        try
        {
            await TaiDuLieuAsync();
            await KhoDuLieuChung.NapTuApiAsync();
        }
        finally
        {
            _dangTuCapNhat = false;
        }
    }

    private void txt_TimNCC_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimNCC.Visibility = string.IsNullOrEmpty(txt_TimNCC.Text) ? Visibility.Visible : Visibility.Collapsed;
        LocVaHienThiNhaCungCap();
    }

    private void cbo_LocLoaiNCC_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) LocVaHienThiNhaCungCap();
    }

    private void chk_ChiConNoNCC_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) LocVaHienThiNhaCungCap();
    }

    private async void chk_HienNCCDaNgung_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) await TaiDuLieuAsync();
    }

    private async void btn_LamMoiNCC_Click(object sender, RoutedEventArgs e)
    {
        txt_TimNCC.Text = string.Empty;
        cbo_LocLoaiNCC.SelectedIndex = 0;
        chk_ChiConNoNCC.IsChecked = false;
        chk_HienNCCDaNgung.IsChecked = false;
        await TaiDuLieuAsync();
    }

    private async void btn_ThemMoiNCC_Click(object sender, RoutedEventArgs e)
    {
        frmThemDoiTac popup = new(laNhaCungCap: true)
        {
            Owner = Window.GetWindow(this)
        };

        if (popup.ShowDialog() != true || !popup.MaDoiTacMoi.HasValue) return;

        _maNCCDangSua = popup.MaDoiTacMoi.Value;
        _dangTuCapNhat = true;
        try
        {
            await TaiDuLieuAsync();
            await KhoDuLieuChung.NapTuApiAsync();
        }
        finally
        {
            _dangTuCapNhat = false;
        }
    }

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

    // --- ĐIỀU HƯỚNG BÀN PHÍM 4 CHIỀU (ĐỒNG BỘ TOÀN HỆ THỐNG) ---
    private static void FocusControl(Control ctrl)
    {
        ctrl.Focus();
        if (ctrl is TextBox tb) tb.CaretIndex = tb.Text.Length;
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
        grid.UpdateLayout();
        if (grid.ItemContainerGenerator.ContainerFromIndex(index) is DataGridRow row)
            row.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        else
            grid.Focus();
    }

    private void UcDoiTac_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // 1. ComboBox đang xổ danh sách: ↑/↓ xoay vòng đầu <-> cuối, Enter chốt, ←/→ đóng & chuyển ô
        ComboBox? openCombo = cbo_LocLoaiKH.IsDropDownOpen ? cbo_LocLoaiKH
                            : cbo_LoaiKH.IsDropDownOpen ? cbo_LoaiKH
                            : cbo_LocLoaiNCC.IsDropDownOpen ? cbo_LocLoaiNCC
                            : cbo_LoaiNCC.IsDropDownOpen ? cbo_LoaiNCC
                            : null;
        if (openCombo is not null)
        {
            if (e.Key is Key.Down or Key.Up && openCombo.Items.Count > 0)
            {
                int count = openCombo.Items.Count;
                int cur = Keyboard.FocusedElement is ComboBoxItem fi
                    ? openCombo.ItemContainerGenerator.IndexFromContainer(fi)
                    : Math.Max(0, openCombo.SelectedIndex);
                if (cur < 0) cur = Math.Max(0, openCombo.SelectedIndex);
                int next = e.Key == Key.Down ? (cur + 1) % count : (cur - 1 + count) % count;
                if (openCombo.ItemContainerGenerator.ContainerFromIndex(next) is ComboBoxItem ni)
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
                    int idx = openCombo.ItemContainerGenerator.IndexFromContainer(fi);
                    if (idx >= 0) openCombo.SelectedIndex = idx;
                }
                openCombo.IsDropDownOpen = false;
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                Control[] row = openCombo == cbo_LocLoaiKH
                    ? [txt_TimKhachHang, cbo_LocLoaiKH, chk_ChiConNoKH, chk_HienKHDaNgung, btn_LamMoiKH, btn_ThemMoiKH]
                    : openCombo == cbo_LoaiKH
                        ? [cbo_LoaiKH, txt_SdtKH]
                        : openCombo == cbo_LocLoaiNCC
                            ? [txt_TimNCC, cbo_LocLoaiNCC, chk_ChiConNoNCC, chk_HienNCCDaNgung, btn_LamMoiNCC, btn_ThemMoiNCC]
                            : [cbo_LoaiNCC, txt_SdtNCC];
                int idx = Array.IndexOf(row, openCombo);
                Control? target = TimControlHopLe(row, idx, e.Key == Key.Left ? -1 : 1);
                if (target is not null)
                {
                    openCombo.IsDropDownOpen = false;
                    _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () => FocusControl(target));
                    e.Handled = true;
                }
            }
            return;
        }

        if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter)) return;

        // 2. Di chuyển giữa 2 Tab
        TabItem[] tabs = [tab_KhachHang, tab_NhaCungCap];
        int tabIdx = Array.FindIndex(tabs, t => t.IsFocused);
        if (tabIdx >= 0)
        {
            if (e.Key == Key.Left && tabIdx > 0)
            {
                tab_DoiTac.SelectedIndex = tabIdx - 1;
                tabs[tabIdx - 1].Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Right && tabIdx < tabs.Length - 1)
            {
                tab_DoiTac.SelectedIndex = tabIdx + 1;
                tabs[tabIdx + 1].Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Down)
            {
                FocusControl(tab_DoiTac.SelectedItem == tab_KhachHang ? txt_TimKhachHang : txt_TimNCC);
                e.Handled = true;
            }
            return;
        }

        bool isTabKH = tab_DoiTac.SelectedItem == tab_KhachHang;
        TabItem activeTab = isTabKH ? tab_KhachHang : tab_NhaCungCap;
        DataGrid activeGrid = isTabKH ? dg_KhachHang : dg_NhaCungCap;
        Control[] filterRow = isTabKH
            ? [txt_TimKhachHang, cbo_LocLoaiKH, chk_ChiConNoKH, chk_HienKHDaNgung, btn_LamMoiKH, btn_ThemMoiKH]
            : [txt_TimNCC, cbo_LocLoaiNCC, chk_ChiConNoNCC, chk_HienNCCDaNgung, btn_LamMoiNCC, btn_ThemMoiNCC];

        Control[][] formRows = isTabKH
            ? [
                [txt_TenKH],
                [cbo_LoaiKH, txt_SdtKH],
                [txt_DiaChiKH],
                [chk_TrangThaiKH],
                [btn_ThuNoNhanhKH, btn_XemSoNoKH],
                [btn_LuuKH]
              ]
            : [
                [txt_TenNCC],
                [cbo_LoaiNCC, txt_SdtNCC],
                [txt_DiaChiNCC],
                [txt_NganHangNCC, txt_SoTaiKhoanNCC],
                [chk_TrangThaiNCC],
                [btn_ChiTraNoNhanhNCC, btn_XemSoNoNCC],
                [btn_LuuNCC]
              ];

        // 3. Thanh bộ lọc bên trái
        int fIdx = Array.FindIndex(filterRow, c => c.IsKeyboardFocusWithin);
        if (fIdx >= 0)
        {
            if (e.Key == Key.Up) { activeTab.Focus(); e.Handled = true; }
            else if (e.Key == Key.Down)
            {
                if (activeGrid.Items.Count > 0) FocusDataGridRow(activeGrid, Math.Max(0, activeGrid.SelectedIndex));
                else FocusFirstEnabled(formRows);
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                {
                    if (e.Key == Key.Left && tb.CaretIndex > 0) return;
                    if (e.Key == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                }
                Control? ke = TimControlHopLe(filterRow, fIdx, e.Key == Key.Left ? -1 : 1);
                if (ke is not null) { FocusControl(ke); e.Handled = true; }
                else if (e.Key == Key.Right) { FocusFirstEnabled(formRows); e.Handled = true; }
            }
            else if (e.Key == Key.Enter && filterRow[fIdx] is ComboBox combo) { combo.IsDropDownOpen = true; e.Handled = true; }
            else if (e.Key == Key.Enter && filterRow[fIdx] is CheckBox chk) { chk.IsChecked = !(chk.IsChecked == true); e.Handled = true; }
            return;
        }

        // 4. Bảng danh sách bên trái
        if (activeGrid.IsKeyboardFocusWithin)
        {
            int cur = activeGrid.SelectedIndex;
            if (e.Key == Key.Up)
            {
                if (cur > 0) FocusDataGridRow(activeGrid, cur - 1);
                else FocusControl(filterRow[0]);
                e.Handled = true;
            }
            else if (e.Key == Key.Down && cur < activeGrid.Items.Count - 1)
            {
                FocusDataGridRow(activeGrid, cur + 1);
                e.Handled = true;
            }
            else if (e.Key is Key.Right or Key.Enter)
            {
                FocusFirstEnabled(formRows);
                e.Handled = true;
            }
            return;
        }

        // 5. Form chi tiết bên phải (tự bỏ qua các ô bị khóa như Khách lẻ mặc định hoặc nút Công nợ khi dư nợ = 0)
        for (int r = 0; r < formRows.Length; r++)
        {
            int c = Array.FindIndex(formRows[r], ctrl => ctrl.IsKeyboardFocusWithin);
            if (c < 0) continue;

            Control current = formRows[r][c];
            if (e.Key == Key.Enter)
            {
                if (current is ComboBox cbo) { cbo.IsDropDownOpen = true; e.Handled = true; }
                else if (current is CheckBox chk) { chk.IsChecked = !(chk.IsChecked == true); e.Handled = true; }
                else if (current is TextBox)
                {
                    FocusNextRowEnabled(formRows, r, c, 1);
                    e.Handled = true;
                }
                return;
            }

            if (e.Key is Key.Left or Key.Right)
            {
                if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                {
                    if (e.Key == Key.Left && tb.CaretIndex > 0) return;
                    if (e.Key == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                }
                Control? ke = TimControlHopLe(formRows[r], c, e.Key == Key.Left ? -1 : 1);
                if (ke is not null) { FocusControl(ke); e.Handled = true; }
                else if (e.Key == Key.Left)
                {
                    if (activeGrid.Items.Count > 0) FocusDataGridRow(activeGrid, Math.Max(0, activeGrid.SelectedIndex));
                    else FocusControl(filterRow[0]);
                    e.Handled = true;
                }
                return;
            }

            if (e.Key is Key.Up or Key.Down)
            {
                int dir = e.Key == Key.Up ? -1 : 1;
                if (!FocusNextRowEnabled(formRows, r, c, dir) && dir == -1)
                    activeTab.Focus();
                e.Handled = true;
                return;
            }
        }

        // Dự phòng: mất focus -> quay về Tab đang chọn
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            activeTab.Focus();
            e.Handled = true;
        }
    }

    private static void FocusFirstEnabled(Control[][] rows)
    {
        foreach (Control[] row in rows)
            foreach (Control ctrl in row)
                if (ctrl.IsEnabled && ctrl.IsVisible)
                {
                    FocusControl(ctrl);
                    return;
                }
    }

    private static bool FocusNextRowEnabled(Control[][] rows, int curRow, int curCol, int dir)
    {
        for (int r = curRow + dir; r >= 0 && r < rows.Length; r += dir)
        {
            Control[] valid = rows[r].Where(x => x.IsEnabled && x.IsVisible).ToArray();
            if (valid.Length == 0) continue;
            FocusControl(valid[Math.Clamp(curCol, 0, valid.Length - 1)]);
            return true;
        }
        return false;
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
