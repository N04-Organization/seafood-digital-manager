using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GUI.BLL;
using GUI.DTO;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class ucBanHangPOS : UserControl
{
    private const string PtTienMat = "Tiền mặt";
    private const string PtVietQR = "Chuyển khoản (VietQR)";
    private const string PtXuatGiaoSi = "Xuất đi giao (Nghiệm thu sau)";
    private const string PtGhiNo = "Ghi nợ (Giao ngay tại quầy)";

    public event EventHandler? QuayLaiQuanLyRequested;

    private List<SanPhamPOSDTO> _dsSanPham;
    private readonly List<HoaDonTamDTO> _dsHoaDon = new();
    private HoaDonTamDTO _hoaDonHienTai = null!;
    private ChungTuGanNhatDTO? _chungTuGanNhat;
    private int _demHoaDon = 1;
    private bool _cheDoBanSi;
    private bool _dangDongBoUI;
    private bool _dangTuCapNhat;
    private int _phienBanDaNap = -1;

    public ucBanHangPOS()
    {
        InitializeComponent();

        _dsSanPham = KhoDuLieuChung.LayDanhSachSanPhamPOS();
        _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
        KhoiTaoBoLoc();
        TaoHoaDonMoi(chonNgay: true);
        CapNhatTrangThaiCheDo();
        LocDanhSachSanPham();

        Loaded += ucBanHangPOS_Loaded;
        Unloaded += ucBanHangPOS_Unloaded;
    }

    private void ucBanHangPOS_Loaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
        KhoDuLieuChung.DuLieuThayDoi += KhoDuLieuChung_DuLieuThayDoi;

        if (_phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
        {
            DongBoTuKhoChung();
        }
    }

    private void ucBanHangPOS_Unloaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
    }

    private void KhoDuLieuChung_DuLieuThayDoi()
    {
        if (_dangTuCapNhat) return;
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.Invoke(DongBoTuKhoChung);
            return;
        }
        DongBoTuKhoChung();
    }

    private void DongBoTuKhoChung()
    {
        _dsSanPham = KhoDuLieuChung.LayDanhSachSanPhamPOS();
        _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;

        _dangDongBoUI = true;
        string? nhomHienTai = cbo_NhomHang.SelectedItem as string;
        List<string> dsNhom = new() { "Tất cả nhóm hàng" };
        dsNhom.AddRange(_dsSanPham.Select(x => x.TenNhom).Distinct());
        cbo_NhomHang.ItemsSource = dsNhom;
        cbo_NhomHang.SelectedItem = nhomHienTai is not null && dsNhom.Contains(nhomHienTai)
            ? nhomHienTai
            : "Tất cả nhóm hàng";
        NapDanhSachKhachHangTheoCheDo();
        _dangDongBoUI = false;

        Dictionary<int, SanPhamPOSDTO> mapSp = _dsSanPham.ToDictionary(x => x.MaMH);
        foreach (HoaDonTamDTO hd in _dsHoaDon)
        {
            foreach (DongGioHangDTO dong in hd.GioHang)
            {
                if (mapSp.TryGetValue(dong.MaMH, out SanPhamPOSDTO? sp))
                {
                    dong.TenSKU = sp.TenSKU;
                    dong.MaNhom = sp.MaNhom;
                    dong.TenNhom = sp.TenNhom;
                    dong.NguongKgGiaSi = sp.NguongKgGiaSi;
                    dong.GiaBanLe = sp.GiaBanLe;
                    dong.GiaBanSi = sp.GiaBanSi;
                }
            }

            TinhGiaPOSBLL.TinhLaiGiaTheoNhom(hd.GioHang, _cheDoBanSi);
        }

        LocDanhSachSanPham();
        CapNhatTongKet();
    }

    private void KhoiTaoBoLoc()
    {
        _dangDongBoUI = true;

        List<string> dsNhom = new() { "Tất cả nhóm hàng" };
        dsNhom.AddRange(_dsSanPham.Select(x => x.TenNhom).Distinct());
        cbo_NhomHang.ItemsSource = dsNhom;
        cbo_NhomHang.SelectedIndex = 0;

        NapDanhSachKhachHangTheoCheDo();
        NapPhuongThucThanhToanTheoCheDo();

        _dangDongBoUI = false;
    }

    private void NapDanhSachKhachHangTheoCheDo()
    {
        List<KhachHangDto> dsKh = _cheDoBanSi
            ? KhoDuLieuChung.DsKhachHang
                .Where(k => k.TrangThai && (k.LoaiKhachHang == CustomerTypes.DaiLy || k.LoaiKhachHang == CustomerTypes.NhaHang))
                .ToList()
            : KhoDuLieuChung.DsKhachHang
                .Where(k => k.TrangThai && k.LoaiKhachHang == CustomerTypes.KhachLe)
                .OrderByDescending(k => k.LaMacDinh)
                .ToList();

        int? maKhCu = _hoaDonHienTai?.MaKH;
        cbo_KhachHang.ItemsSource = dsKh;

        KhachHangDto? chon = maKhCu.HasValue
            ? dsKh.FirstOrDefault(x => x.MaKH == maKhCu.Value)
            : null;
        chon ??= dsKh.FirstOrDefault(x => x.LaMacDinh) ?? dsKh.FirstOrDefault();

        cbo_KhachHang.SelectedItem = chon;
        if (_hoaDonHienTai is not null && chon is not null)
        {
            _hoaDonHienTai.MaKH = chon.MaKH;
            _hoaDonHienTai.KhachHang = chon.TenKH;
        }
    }

    private void NapPhuongThucThanhToanTheoCheDo()
    {
        List<string> dsPt = _cheDoBanSi
            ? [PtXuatGiaoSi, PtGhiNo, PtTienMat, PtVietQR]
            : [PtTienMat, PtVietQR];

        cbo_PhuongThucTT.ItemsSource = dsPt;
        string? ptCu = _hoaDonHienTai?.PhuongThucTT;
        cbo_PhuongThucTT.SelectedItem = ptCu is not null && dsPt.Contains(ptCu) ? ptCu : dsPt[0];
        if (_hoaDonHienTai is not null && cbo_PhuongThucTT.SelectedItem is string ptChon)
        {
            _hoaDonHienTai.PhuongThucTT = ptChon;
        }
    }

    private void TaoHoaDonMoi(bool chonNgay)
    {
        KhachHangDto? khMacDinh = _cheDoBanSi
            ? KhoDuLieuChung.DsKhachHang.FirstOrDefault(k => k.TrangThai && k.LoaiKhachHang != CustomerTypes.KhachLe)
            : KhoDuLieuChung.DsKhachHang.FirstOrDefault(k => k.LaMacDinh)
              ?? KhoDuLieuChung.DsKhachHang.FirstOrDefault(k => k.LoaiKhachHang == CustomerTypes.KhachLe);

        HoaDonTamDTO hd = new()
        {
            Id = _demHoaDon,
            TieuDe = $"Hóa đơn {_demHoaDon}",
            MaKH = khMacDinh?.MaKH,
            KhachHang = khMacDinh?.TenKH ?? "Khách lẻ vãng lai",
            PhuongThucTT = _cheDoBanSi ? PtXuatGiaoSi : PtTienMat
        };
        _demHoaDon++;
        _dsHoaDon.Add(hd);

        if (chonNgay || _hoaDonHienTai is null)
            ChonHoaDon(hd);
        else
            VeLaiTabHoaDon();
    }

    private void ChonHoaDon(HoaDonTamDTO hd)
    {
        _hoaDonHienTai = hd;
        _dangDongBoUI = true;

        ic_GioHang.ItemsSource = _hoaDonHienTai.GioHang;
        txt_GhiChuDonHang.Text = _hoaDonHienTai.GhiChu;
        txt_NguoiGiaoHang.Text = _hoaDonHienTai.NguoiGiaoHang;
        lbl_PlaceholderGhiChu.Visibility = string.IsNullOrEmpty(_hoaDonHienTai.GhiChu)
            ? Visibility.Visible
            : Visibility.Collapsed;

        NapDanhSachKhachHangTheoCheDo();
        NapPhuongThucThanhToanTheoCheDo();

        _dangDongBoUI = false;

        VeLaiTabHoaDon();
        TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi);
        CapNhatTongKet();
    }

    private void VeLaiTabHoaDon()
    {
        pnl_TabHoaDon.Children.Clear();

        foreach (HoaDonTamDTO hd in _dsHoaDon)
        {
            bool dangChon = ReferenceEquals(hd, _hoaDonHienTai);

            Border khung = new()
            {
                Background = dangChon
                    ? (Brush)FindResource("SurfaceWhiteBrush")
                    : new SolidColorBrush(Color.FromArgb(45, 255, 255, 255)),
                CornerRadius = new CornerRadius(6, 6, 0, 0),
                Height = 36,
                Margin = new Thickness(0, 6, 4, 0),
                Padding = new Thickness(10, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Bottom
            };

            StackPanel noiDung = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Button btnTab = new()
            {
                Content = hd.TieuDe,
                Tag = hd,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = dangChon
                    ? (Brush)FindResource("PrimaryBlueBrush")
                    : (Brush)FindResource("SurfaceWhiteBrush"),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand,
                Padding = new Thickness(0, 0, 6, 0)
            };
            btnTab.Click += (_, _) => ChonHoaDon(hd);
            noiDung.Children.Add(btnTab);

            if (_dsHoaDon.Count > 1)
            {
                Button btnDong = new()
                {
                    Content = "×",
                    Tag = hd,
                    Width = 18,
                    Height = 18,
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Foreground = dangChon
                        ? (Brush)FindResource("TextSecondaryBrush")
                        : (Brush)FindResource("SurfaceWhiteBrush"),
                    FontSize = 13,
                    FontWeight = FontWeights.Bold,
                    Cursor = Cursors.Hand
                };
                btnDong.Click += (_, _) => DongHoaDonTam(hd);
                noiDung.Children.Add(btnDong);
            }

            khung.Child = noiDung;
            pnl_TabHoaDon.Children.Add(khung);
        }
    }

    private void DongHoaDonTam(HoaDonTamDTO hd)
    {
        if (_dsHoaDon.Count <= 1) return;

        int index = _dsHoaDon.IndexOf(hd);
        _dsHoaDon.Remove(hd);

        if (ReferenceEquals(hd, _hoaDonHienTai))
        {
            int nextIndex = Math.Clamp(index - 1, 0, _dsHoaDon.Count - 1);
            ChonHoaDon(_dsHoaDon[nextIndex]);
        }
        else
        {
            VeLaiTabHoaDon();
        }
    }

    private void LocDanhSachSanPham()
    {
        string tuKhoa = txt_TimHangHoa.Text.Trim();
        string? nhomChon = cbo_NhomHang.SelectedItem as string;

        IEnumerable<SanPhamPOSDTO> truyVan = _dsSanPham;

        if (!string.IsNullOrEmpty(nhomChon) && nhomChon != "Tất cả nhóm hàng")
            truyVan = truyVan.Where(sp => sp.TenNhom == nhomChon);

        if (!string.IsNullOrEmpty(tuKhoa))
        {
            truyVan = truyVan.Where(sp =>
                sp.TenSKU.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                sp.MaSKU.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase));
        }

        ic_DanhSachHang.ItemsSource = truyVan.ToList();
    }

    private decimal LaySoLuongMacDinh()
    {
        if (TinhGiaPOSBLL.TryParseSoLuongKg(txt_SoLuongMacDinh.Text, out decimal kg))
            return kg;

        txt_SoLuongMacDinh.Text = "1.0";
        return 1.0m;
    }

    private void ThemSanPhamVaoGio(SanPhamPOSDTO sp)
    {
        decimal soKgThem = LaySoLuongMacDinh();
        DongGioHangDTO? dongDaCo = _hoaDonHienTai.GioHang.FirstOrDefault(x => x.MaMH == sp.MaMH);

        if (dongDaCo is not null)
        {
            dongDaCo.SoLuongKg = Math.Round(dongDaCo.SoLuongKg + soKgThem, 3);
            DongBoTextBoxSoLuong(dongDaCo);
        }
        else
        {
            _hoaDonHienTai.GioHang.Add(new DongGioHangDTO
            {
                MaMH = sp.MaMH,
                MaSKU = sp.MaSKU,
                TenSKU = sp.TenSKU,
                MaNhom = sp.MaNhom,
                TenNhom = sp.TenNhom,
                NguongKgGiaSi = sp.NguongKgGiaSi,
                GiaBanLe = sp.GiaBanLe,
                GiaBanSi = sp.GiaBanSi,
                SoLuongKg = soKgThem
            });
        }

        TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi);
        CapNhatTongKet();
    }

    private void DongBoTextBoxSoLuong(DongGioHangDTO dong)
    {
        TextBox? txt = TimTextBoxSoLuongTheoDong(ic_GioHang, dong);
        if (txt is not null)
        {
            _dangDongBoUI = true;
            txt.Text = dong.SoLuongKg.ToString("0.###", CultureInfo.InvariantCulture);
            _dangDongBoUI = false;
        }
    }

    private static TextBox? TimTextBoxSoLuongTheoDong(DependencyObject parent, DongGioHangDTO dong)
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is TextBox tb && tb.Name == "txt_SoLuongKg" && ReferenceEquals(tb.Tag, dong))
                return tb;

            TextBox? found = TimTextBoxSoLuongTheoDong(child, dong);
            if (found is not null)
                return found;
        }

        return null;
    }

    private void CapNhatTongKet()
    {
        int soDong = _hoaDonHienTai.GioHang.Count;
        decimal tongKg = _hoaDonHienTai.GioHang.Sum(x => x.SoLuongKg);
        decimal tongTien = _hoaDonHienTai.GioHang.Sum(x => x.ThanhTien);

        pnl_GioHangTrong.Visibility = soDong == 0 ? Visibility.Visible : Visibility.Collapsed;
        lbl_TongSoLuong.Text = $"{soDong} dòng • {tongKg:0.###} kg";
        lbl_TongTienHang.Text = $"{tongTien:N0} đ";
    }

    private void CapNhatTrangThaiCheDo()
    {
        btn_CheDoBanLe.Tag = _cheDoBanSi ? null : "Active";
        btn_CheDoBanSi.Tag = _cheDoBanSi ? "Active" : null;

        _dangDongBoUI = true;
        NapDanhSachKhachHangTheoCheDo();
        NapPhuongThucThanhToanTheoCheDo();
        _dangDongBoUI = false;

        CapNhatHienThiNguoiGiaoVaNut();

        if (_hoaDonHienTai is not null)
        {
            TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi);
            CapNhatTongKet();
        }
    }

    private void CapNhatHienThiNguoiGiaoVaNut()
    {
        string pt = cbo_PhuongThucTT.SelectedItem as string ?? PtTienMat;
        bool laXuatDiGiao = _cheDoBanSi && pt == PtXuatGiaoSi;

        pnl_NguoiGiaoHang.Visibility = laXuatDiGiao ? Visibility.Visible : Visibility.Collapsed;

        if (laXuatDiGiao)
        {
            btn_ThanhToan.Content = "XUẤT GIAO SỈ";
            lbl_GhiChuCheDo.Text = "Áp giá sỉ ngay từ kg đầu. Trạng thái Đang giao (chờ nghiệm thu thực nhận).";
        }
        else if (_cheDoBanSi)
        {
            btn_ThanhToan.Content = "CHỐT ĐƠN SỈ TẠI QUẦY";
            lbl_GhiChuCheDo.Text = "Áp giá sỉ đại lý/nhà hàng, hoàn tất ngay (hỗ trợ Ghi nợ / Tiền mặt / VietQR).";
        }
        else
        {
            btn_ThanhToan.Content = "THANH TOÁN & IN K80";
            lbl_GhiChuCheDo.Text = "Thanh toán 100%, hoàn tất ngay. Tự động nhảy giá sỉ khi đạt ngưỡng kg nhóm hàng.";
        }
    }

    private void btn_QuayLaiQuanLy_Click(object sender, RoutedEventArgs e) => QuayLaiQuanLyRequested?.Invoke(this, EventArgs.Empty);
    private void btn_ThemHoaDon_Click(object sender, RoutedEventArgs e) => TaoHoaDonMoi(chonNgay: true);

    private void btn_CheDoBanLe_Click(object sender, RoutedEventArgs e)
    {
        _cheDoBanSi = false;
        CapNhatTrangThaiCheDo();
    }

    private void btn_CheDoBanSi_Click(object sender, RoutedEventArgs e)
    {
        _cheDoBanSi = true;
        CapNhatTrangThaiCheDo();
    }

    private void txt_TimHangHoa_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimHang.Visibility = string.IsNullOrEmpty(txt_TimHangHoa.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        LocDanhSachSanPham();
    }

    private void txt_TimHangHoa_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && ic_DanhSachHang.ItemsSource is IEnumerable<SanPhamPOSDTO> ds)
        {
            SanPhamPOSDTO? dauTien = ds.FirstOrDefault();
            if (dauTien is not null)
            {
                ThemSanPhamVaoGio(dauTien);
                e.Handled = true;
            }
        }
    }

    private void cbo_NhomHang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_dangDongBoUI) LocDanhSachSanPham();
    }

    private void cbo_KhachHang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_dangDongBoUI && _hoaDonHienTai is not null && cbo_KhachHang.SelectedItem is KhachHangDto kh)
        {
            _hoaDonHienTai.MaKH = kh.MaKH;
            _hoaDonHienTai.KhachHang = kh.TenKH;
        }
    }

    private void cbo_PhuongThucTT_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_dangDongBoUI && _hoaDonHienTai is not null && cbo_PhuongThucTT.SelectedItem is string pt)
        {
            _hoaDonHienTai.PhuongThucTT = pt;
            CapNhatHienThiNguoiGiaoVaNut();
        }
    }

    private void txt_NguoiGiaoHang_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_dangDongBoUI && _hoaDonHienTai is not null)
            _hoaDonHienTai.NguoiGiaoHang = txt_NguoiGiaoHang.Text;
    }

    private void txt_GhiChuDonHang_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderGhiChu.Visibility = string.IsNullOrEmpty(txt_GhiChuDonHang.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (!_dangDongBoUI && _hoaDonHienTai is not null)
            _hoaDonHienTai.GhiChu = txt_GhiChuDonHang.Text;
    }

    private void btn_ChonSanPham_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: SanPhamPOSDTO sp })
            ThemSanPhamVaoGio(sp);
    }

    private void btn_XoaDong_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: DongGioHangDTO dong })
        {
            _hoaDonHienTai.GioHang.Remove(dong);
            TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi);
            CapNhatTongKet();
        }
    }

    private void btn_TangNuaKg_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: DongGioHangDTO dong })
        {
            dong.SoLuongKg = Math.Round(dong.SoLuongKg + 0.500m, 3);
            DongBoTextBoxSoLuong(dong);
            TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi);
            CapNhatTongKet();
        }
    }

    private void txt_SoLuongDecimal_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb)
        {
            DataObject.RemovePastingHandler(tb, OnDecimalPaste);
            DataObject.AddPastingHandler(tb, OnDecimalPaste);
        }
    }

    private void txt_SoLuongKg_Loaded(object sender, RoutedEventArgs e) => txt_SoLuongDecimal_Loaded(sender, e);

    private static void OnDecimalPaste(object sender, DataObjectPastingEventArgs e)
    {
        if (sender is not TextBox tb || !e.DataObject.GetDataPresent(DataFormats.Text))
        {
            e.CancelCommand();
            return;
        }

        string pasted = e.DataObject.GetData(DataFormats.Text) as string ?? string.Empty;
        string duKien = TaoChuoiSauKhiNhap(tb, pasted);
        if (!TinhGiaPOSBLL.LaChuoiNhapKgHopLe(duKien))
            e.CancelCommand();
    }

    private void txt_SoLuongDecimal_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (sender is not TextBox tb) return;
        string duKien = TaoChuoiSauKhiNhap(tb, e.Text);
        e.Handled = !TinhGiaPOSBLL.LaChuoiNhapKgHopLe(duKien);
    }

    private static string TaoChuoiSauKhiNhap(TextBox tb, string input)
    {
        string text = tb.Text ?? string.Empty;
        return text.Remove(tb.SelectionStart, tb.SelectionLength).Insert(tb.SelectionStart, input);
    }

    private void txt_SoLuongKg_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_dangDongBoUI || sender is not TextBox { Tag: DongGioHangDTO dong } tb) return;

        if (TinhGiaPOSBLL.TryParseSoLuongKg(tb.Text, out decimal soKg))
        {
            dong.SoLuongKg = soKg;
            TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi);
            CapNhatTongKet();
        }
    }

    private void txt_SoLuongKg_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox { Tag: DongGioHangDTO dong } tb) return;

        if (TinhGiaPOSBLL.TryParseSoLuongKg(tb.Text, out decimal soKg))
            dong.SoLuongKg = soKg;

        _dangDongBoUI = true;
        tb.Text = dong.SoLuongKg.ToString("0.###", CultureInfo.InvariantCulture);
        _dangDongBoUI = false;

        TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi);
        CapNhatTongKet();
    }

    private void txt_SoLuongMacDinh_LostFocus(object sender, RoutedEventArgs e)
    {
        decimal kg = LaySoLuongMacDinh();
        txt_SoLuongMacDinh.Text = kg.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private async void btn_ThanhToan_Click(object sender, RoutedEventArgs e)
    {
        if (_hoaDonHienTai.GioHang.Count == 0)
        {
            MessageBox.Show("Giỏ hàng đang trống. Vui lòng chọn ít nhất một mặt hàng.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (cbo_KhachHang.SelectedItem is not KhachHangDto khChon)
        {
            MessageBox.Show(
                _cheDoBanSi
                    ? "Chưa có Đại lý / Nhà hàng nào được chọn. Vui lòng báo Chủ sở hữu tạo khách sỉ trước."
                    : "Chưa tìm thấy thông tin Khách lẻ mặc định.",
                "Thiếu khách hàng",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi);

        // Chặn cứng bán vượt tồn kho (khớp ràng buộc SoLuongTon >= 0 của SQL Server)
        List<string> vuotTon = new();
        foreach (DongGioHangDTO d in _hoaDonHienTai.GioHang)
        {
            SanPhamPOSDTO? sp = _dsSanPham.FirstOrDefault(x => x.MaMH == d.MaMH);
            if (sp is not null && d.SoLuongKg > sp.SoLuongTon)
                vuotTon.Add($"{d.TenSKU} (cần {d.SoLuongKg:0.###} kg, chỉ còn {sp.SoLuongTon:0.###} kg)");
        }

        if (vuotTon.Count > 0)
        {
            MessageBox.Show(
                $"Tồn kho hiện tại không đủ xuất bán:\n• {string.Join("\n• ", vuotTon)}",
                "Không đủ tồn kho",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        string phuongThucUI = cbo_PhuongThucTT.SelectedItem as string ?? PtTienMat;
        bool giaoNgayTaiQuay = !(_cheDoBanSi && phuongThucUI == PtXuatGiaoSi);
        string? nguoiGiao = giaoNgayTaiQuay ? null : txt_NguoiGiaoHang.Text.Trim();

        if (!giaoNgayTaiQuay && string.IsNullOrWhiteSpace(nguoiGiao))
        {
            MessageBox.Show("Đơn sỉ xuất đi giao bắt buộc nhập tên Người giao hàng.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_NguoiGiaoHang.Focus();
            return;
        }

        decimal tongKg = _hoaDonHienTai.GioHang.Sum(x => x.SoLuongKg);
        decimal tongTien = _hoaDonHienTai.GioHang.Sum(x => x.ThanhTien);

        string? hinhThucApi = giaoNgayTaiQuay
            ? phuongThucUI switch
            {
                PtVietQR => PaymentMethods.VietQR,
                PtGhiNo => PaymentMethods.GhiNo,
                _ => PaymentMethods.TienMat
            }
            : null;

        decimal daThanhToan = (!giaoNgayTaiQuay || hinhThucApi == PaymentMethods.GhiNo) ? 0m : tongTien;

        ChungTuGanNhatDTO chungTu = new()
        {
            MaChungTu = "HD-CHO-LUU",
            LoaiChungTu = !giaoNgayTaiQuay ? "Phiếu giao hàng sỉ (A4/A5)" : (_cheDoBanSi ? "Hóa đơn bán sỉ tại quầy" : "Hóa đơn bán lẻ (Nhiệt K80)"),
            TrangThai = !giaoNgayTaiQuay ? "Đang giao (chờ nghiệm thu thực nhận)" : (hinhThucApi == PaymentMethods.GhiNo ? "Hoàn tất (Ghi nợ)" : "Hoàn tất (thanh toán 100%)"),
            KhachHang = khChon.TenKH,
            PhuongThucTT = phuongThucUI,
            ThoiGian = DateTime.Now,
            TongTrongLuongKg = tongKg,
            TongTien = tongTien,
            TienKhachDua = daThanhToan,
            TienThua = 0m,
            MaSoThue = VietQRBLL.MaSoThueMacDinh,
            GhiChu = txt_GhiChuDonHang.Text.Trim(),
            DanhSachDong = _hoaDonHienTai.GioHang
                .Select(d => new DongHoaDonInDTO
                {
                    TenSKU = d.TenSKU,
                    SoLuongKg = d.SoLuongKg,
                    DonGiaApDung = d.DonGiaApDung,
                    ThanhTien = d.ThanhTien,
                    DangApGiaSi = d.DangApGiaSi
                })
                .ToList()
        };

        winHoaDonThanhToan hoaDonWin = new(chungTu, cheDoXacNhan: true)
        {
            Owner = Window.GetWindow(this)
        };

        if (hoaDonWin.ShowDialog() != true)
            return;

        btn_ThanhToan.IsEnabled = false;
        try
        {
            string? maVietQr = hinhThucApi == PaymentMethods.VietQR
                ? VietQRBLL.TaoChuoiVietQR(VietQRBLL.MaNganHangMacDinh, VietQRBLL.SoTaiKhoanMacDinh, daThanhToan, $"THANH TOAN {khChon.TenKH}")
                : null;

            CreateHoaDonRequest req = new(
                MaKH: khChon.MaKH,
                GiaoNgayTaiQuay: giaoNgayTaiQuay,
                NguoiGiaoHang: nguoiGiao,
                DaThanhToan: daThanhToan,
                HinhThucTT: hinhThucApi,
                MaVietQR: maVietQr,
                GhiChu: string.IsNullOrWhiteSpace(txt_GhiChuDonHang.Text) ? null : txt_GhiChuDonHang.Text.Trim(),
                ChiTiet: _hoaDonHienTai.GioHang.Select(d => new HoaDonItemRequest(d.MaMH, d.SoLuongKg)).ToList());

            CreatedVoucherResponse created = await ApiClient.Instance.CreateOrderAsync(req);

            chungTu.MaHD = created.Id;
            chungTu.MaChungTu = created.SoChungTu;
            _chungTuGanNhat = chungTu;

            _dangTuCapNhat = true;
            try
            {
                await KhoDuLieuChung.NapTuApiAsync();
            }
            finally
            {
                _dangTuCapNhat = false;
            }

            _dsSanPham = KhoDuLieuChung.LayDanhSachSanPhamPOS();
            _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
            LocDanhSachSanPham();

            _hoaDonHienTai.GioHang.Clear();
            _hoaDonHienTai.GhiChu = string.Empty;
            _hoaDonHienTai.NguoiGiaoHang = string.Empty;
            txt_GhiChuDonHang.Text = string.Empty;
            txt_NguoiGiaoHang.Text = string.Empty;
            CapNhatTongKet();

            MessageBox.Show($"Đã lưu chứng từ thành công!\nSố hóa đơn: {created.SoChungTu}", "Hoàn tất", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lập hóa đơn", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_ThanhToan.IsEnabled = true;
        }
    }

    private void btn_InLai_Click(object sender, RoutedEventArgs e)
    {
        if (_chungTuGanNhat is null)
        {
            MessageBox.Show("Chưa có chứng từ nào được xuất trong phiên làm việc này.", "In lại chứng từ", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        winHoaDonThanhToan hoaDonWin = new(_chungTuGanNhat, cheDoXacNhan: false)
        {
            Owner = Window.GetWindow(this)
        };
        hoaDonWin.ShowDialog();
    }

    private void UserControl_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F3)
        {
            txt_TimHangHoa.Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.F4)
        {
            cbo_KhachHang.Focus();
            e.Handled = true;
        }
    }
}
