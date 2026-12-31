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

namespace GUI.Views;

public partial class ucBanHangPOS : UserControl
{
    private const string PtTienMat = "Tiền mặt";
    private const string PtVietQR = "Chuyển khoản";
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
    private bool _dangThanhToan;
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

        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () => txt_TimHangHoa.Focus());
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
                    dong.PhanTramGiamGiaNhom = sp.PhanTramGiamGiaNhom;
                    dong.GiaBanLe = sp.GiaBanLe;
                    dong.GiaBanSi = sp.GiaBanSi;
                    dong.SoLuongTon = sp.SoLuongTon;
                }
            }

            TinhGiaPOSBLL.TinhLaiGiaTheoNhom(hd.GioHang, _cheDoBanSi, SessionContext.IsOwner);
        }

        DongBoCheDoGiaTheSanPham();
        DongBoTatCaTextBoxGiamGia();
        LocDanhSachSanPham();
        CapNhatTongKet();
    }

    private void DongBoCheDoGiaTheSanPham()
    {
        foreach (SanPhamPOSDTO sp in _dsSanPham)
            sp.DangCheDoBanSi = _cheDoBanSi;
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
        TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi, SessionContext.IsOwner);
        DongBoTatCaTextBoxGiamGia();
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

        List<SanPhamPOSDTO> ketQua = truyVan.ToList();
        ic_DanhSachHang.ItemsSource = ketQua;
        lbl_KhongTimThaySP.Visibility = ketQua.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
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
        if (sp.SoLuongTon <= 0m)
        {
            MessageBox.Show($"Mặt hàng \"{sp.TenSKU}\" hiện đã hết tồn kho bể (0 kg)!", "Hết hàng trong bể", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        decimal soKgThem = LaySoLuongMacDinh();
        DongGioHangDTO? dongDaCo = _hoaDonHienTai.GioHang.FirstOrDefault(x => x.MaMH == sp.MaMH);
        decimal tongSauKhiThem = Math.Round((dongDaCo?.SoLuongKg ?? 0m) + soKgThem, 3);
        if (tongSauKhiThem > sp.SoLuongTon)
        {
            MessageBox.Show(
                $"Số lượng đặt ({tongSauKhiThem:0.###} kg) vượt quá tồn kho bể hiện tại của \"{sp.TenSKU}\" ({sp.SoLuongTon:0.###} kg).",
                "Không đủ tồn kho",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        if (dongDaCo is not null)
        {
            dongDaCo.SoLuongTon = sp.SoLuongTon;
            dongDaCo.SoLuongKg = tongSauKhiThem;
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
                PhanTramGiamGiaNhom = sp.PhanTramGiamGiaNhom,
                GiaBanLe = sp.GiaBanLe,
                GiaBanSi = sp.GiaBanSi,
                SoLuongTon = sp.SoLuongTon,
                SoLuongKg = soKgThem
            });
        }

        TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi, SessionContext.IsOwner);
        DongBoTatCaTextBoxGiamGia();
        CapNhatTongKet();
    }

    private void DongBoTextBoxSoLuong(DongGioHangDTO dong)
    {
        TextBox? txt = TimTextBoxTheoDong(ic_GioHang, "txt_SoLuongKg", dong);
        if (txt is not null)
        {
            _dangDongBoUI = true;
            txt.Text = dong.SoLuongKg.ToString("0.###", CultureInfo.InvariantCulture);
            _dangDongBoUI = false;
        }
    }

    private void DongBoTextBoxGiamGia(DongGioHangDTO dong, bool boQuaKhiDangFocus = true)
    {
        TextBox? txt = TimTextBoxTheoDong(ic_GioHang, "txt_GiamGiaPhanTram", dong);
        if (txt is null || (boQuaKhiDangFocus && txt.IsKeyboardFocused)) return;

        string moi = dong.PhanTramGiamGia.ToString("0.##", CultureInfo.InvariantCulture);
        if (txt.Text != moi)
        {
            _dangDongBoUI = true;
            txt.Text = moi;
            _dangDongBoUI = false;
        }
    }

    private void DongBoTatCaTextBoxGiamGia(bool boQuaKhiDangFocus = true)
    {
        foreach (DongGioHangDTO dong in _hoaDonHienTai.GioHang)
            DongBoTextBoxGiamGia(dong, boQuaKhiDangFocus);
    }

    private static TextBox? TimTextBoxTheoDong(DependencyObject parent, string controlName, DongGioHangDTO dong)
    {
        int count = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is TextBox tb && tb.Name == controlName && ReferenceEquals(tb.Tag, dong))
                return tb;

            TextBox? found = TimTextBoxTheoDong(child, controlName, dong);
            if (found is not null)
                return found;
        }

        return null;
    }

    private void CapNhatTongKet()
    {
        int soDong = _hoaDonHienTai.GioHang.Count;
        decimal tongKg = _hoaDonHienTai.GioHang.Sum(x => x.SoLuongKg);
        decimal tongGoc = _hoaDonHienTai.GioHang.Sum(x => x.ThanhTienGoc);
        decimal tongTien = _hoaDonHienTai.GioHang.Sum(x => x.ThanhTien);
        decimal tongGiam = _hoaDonHienTai.GioHang.Sum(x => x.TienGiamGia);

        pnl_GioHangTrong.Visibility = soDong == 0 ? Visibility.Visible : Visibility.Collapsed;
        lbl_TongSoLuong.Text = $"{soDong} dòng • {tongKg:0.###} kg";
        lbl_TongCongGoc.Text = tongGiam > 0m ? $"Tổng cộng: {tongGoc:N0} VNĐ" : string.Empty;
        lbl_TongGiamGia.Text = tongGiam > 0m ? $"Giảm giá: -{tongGiam:N0} VNĐ" : string.Empty;
        pnl_TomTatGiamGia.Visibility = tongGiam > 0m ? Visibility.Visible : Visibility.Collapsed;
        lbl_TongTienHang.Text = $"{tongTien:N0} VNĐ";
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
        DongBoCheDoGiaTheSanPham();

        if (_hoaDonHienTai is not null)
        {
            TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi, SessionContext.IsOwner);
            DongBoTatCaTextBoxGiamGia(boQuaKhiDangFocus: false);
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
            lbl_GhiChuCheDo.Text = "Áp giá sỉ đại lý/nhà hàng, hoàn tất ngay (hỗ trợ Ghi nợ / Tiền mặt / Chuyển khoản).";
        }
        else
        {
            btn_ThanhToan.Content = "THANH TOÁN";
            lbl_GhiChuCheDo.Text = SessionContext.IsOwner
                ? "Giữ nguyên giá lẻ, tự giảm % khi đạt ngưỡng kg nhóm hàng (Chủ sở hữu được sửa tay % từng dòng)."
                : "Thanh toán 100%, giữ nguyên giá lẻ và tự động giảm % trên thành tiền khi đạt ngưỡng kg nhóm hàng.";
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

    private static Key GiaiMaPhim(KeyEventArgs e) => e.Key switch
    {
        Key.System => e.SystemKey,
        Key.ImeProcessed => e.ImeProcessedKey,
        Key.DeadCharProcessed => e.DeadCharProcessedKey,
        _ => e.Key
    };

    private void txt_TimHangHoa_KeyDown(object sender, KeyEventArgs e)
    {
        if (GiaiMaPhim(e) == Key.Enter && ic_DanhSachHang.ItemsSource is IEnumerable<SanPhamPOSDTO> ds)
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
            TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi, SessionContext.IsOwner);
            DongBoTatCaTextBoxGiamGia();
            CapNhatTongKet();
        }
    }

    private decimal LayTonKhoToiDa(DongGioHangDTO dong)
    {
        return _dsSanPham.FirstOrDefault(x => x.MaMH == dong.MaMH)?.SoLuongTon ?? dong.SoLuongTon;
    }

    private void btn_TangNuaKg_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: DongGioHangDTO dong })
        {
            decimal tonToiDa = LayTonKhoToiDa(dong);
            dong.SoLuongTon = tonToiDa;
            if (dong.SoLuongKg >= tonToiDa)
                return;

            dong.SoLuongKg = TinhGiaPOSBLL.TinhSoLuongSauKhiTang(dong.SoLuongKg, 0.500m, tonToiDa);
            DongBoTextBoxSoLuong(dong);
            TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi, SessionContext.IsOwner);
            DongBoTatCaTextBoxGiamGia();
            CapNhatTongKet();
        }
    }

    private void btn_GiamNuaKg_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: DongGioHangDTO dong })
        {
            decimal tonToiDa = LayTonKhoToiDa(dong);
            dong.SoLuongTon = tonToiDa;
            decimal minKg = Math.Min(0.500m, tonToiDa > 0m ? tonToiDa : 0.500m);
            decimal soLuongMoi = Math.Round(dong.SoLuongKg - 0.500m, 3);
            dong.SoLuongKg = soLuongMoi < minKg ? minKg : soLuongMoi;
            DongBoTextBoxSoLuong(dong);
            TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi, SessionContext.IsOwner);
            DongBoTatCaTextBoxGiamGia();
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

    private void OnDecimalPaste(object sender, DataObjectPastingEventArgs e)
    {
        if (sender is not TextBox tb || !e.DataObject.GetDataPresent(DataFormats.Text))
        {
            e.CancelCommand();
            return;
        }

        string pasted = e.DataObject.GetData(DataFormats.Text) as string ?? string.Empty;
        string duKien = TaoChuoiSauKhiNhap(tb, pasted);
        if (tb.Tag is DongGioHangDTO dong)
        {
            decimal tonToiDa = LayTonKhoToiDa(dong);
            dong.SoLuongTon = tonToiDa;
            if (!TinhGiaPOSBLL.LaChuoiNhapKgTrongGioiHan(duKien, tonToiDa))
                e.CancelCommand();
        }
        else if (!TinhGiaPOSBLL.LaChuoiNhapKgHopLe(duKien))
        {
            e.CancelCommand();
        }
    }

    private void txt_SoLuongDecimal_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (sender is not TextBox tb) return;
        string duKien = TaoChuoiSauKhiNhap(tb, e.Text);
        if (tb.Tag is DongGioHangDTO dong)
        {
            decimal tonToiDa = LayTonKhoToiDa(dong);
            dong.SoLuongTon = tonToiDa;
            e.Handled = !TinhGiaPOSBLL.LaChuoiNhapKgTrongGioiHan(duKien, tonToiDa);
        }
        else
        {
            e.Handled = !TinhGiaPOSBLL.LaChuoiNhapKgHopLe(duKien);
        }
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
            decimal tonToiDa = LayTonKhoToiDa(dong);
            dong.SoLuongTon = tonToiDa;
            if (tonToiDa > 0m && soKg > tonToiDa)
            {
                soKg = tonToiDa;
                _dangDongBoUI = true;
                tb.Text = soKg.ToString("0.###", CultureInfo.InvariantCulture);
                tb.CaretIndex = tb.Text.Length;
                _dangDongBoUI = false;
            }

            dong.SoLuongKg = soKg;
            TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi, SessionContext.IsOwner);
            DongBoTatCaTextBoxGiamGia();
            CapNhatTongKet();
        }
    }

    private void txt_SoLuongKg_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox { Tag: DongGioHangDTO dong } tb) return;

        decimal tonToiDa = LayTonKhoToiDa(dong);
        dong.SoLuongTon = tonToiDa;
        if (TinhGiaPOSBLL.TryParseSoLuongKg(tb.Text, out decimal soKg))
            dong.SoLuongKg = tonToiDa > 0m ? Math.Min(soKg, tonToiDa) : soKg;
        else if (tonToiDa > 0m && dong.SoLuongKg > tonToiDa)
            dong.SoLuongKg = tonToiDa;

        _dangDongBoUI = true;
        tb.Text = dong.SoLuongKg.ToString("0.###", CultureInfo.InvariantCulture);
        _dangDongBoUI = false;

        TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi, SessionContext.IsOwner);
        DongBoTatCaTextBoxGiamGia();
        CapNhatTongKet();
    }

    private void txt_GiamGiaPhanTram_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb)
        {
            DataObject.RemovePastingHandler(tb, OnPercentPaste);
            DataObject.AddPastingHandler(tb, OnPercentPaste);
        }
    }

    private static void OnPercentPaste(object sender, DataObjectPastingEventArgs e)
    {
        if (sender is not TextBox tb || !e.DataObject.GetDataPresent(DataFormats.Text))
        {
            e.CancelCommand();
            return;
        }

        string pasted = e.DataObject.GetData(DataFormats.Text) as string ?? string.Empty;
        string duKien = TaoChuoiSauKhiNhap(tb, pasted);
        if (!TinhGiaPOSBLL.LaChuoiNhapPhanTramHopLe(duKien))
            e.CancelCommand();
    }

    private void txt_GiamGiaPhanTram_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (sender is not TextBox tb) return;
        string duKien = TaoChuoiSauKhiNhap(tb, e.Text);
        e.Handled = !TinhGiaPOSBLL.LaChuoiNhapPhanTramHopLe(duKien);
    }

    private void txt_GiamGiaPhanTram_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_dangDongBoUI || !SessionContext.IsOwner || _cheDoBanSi || sender is not TextBox { Tag: DongGioHangDTO dong } tb) return;

        if (TinhGiaPOSBLL.TryParsePhanTramGiamGia(tb.Text, out decimal phanTram))
        {
            dong.DaChinhTayGiamGia = true;
            dong.PhanTramGiamGia = phanTram;
            TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi, SessionContext.IsOwner);
            CapNhatTongKet();
        }
    }

    private void txt_GiamGiaPhanTram_LostFocus(object sender, RoutedEventArgs e)
    {
        if (!SessionContext.IsOwner || _cheDoBanSi || sender is not TextBox { Tag: DongGioHangDTO dong } tb) return;

        if (TinhGiaPOSBLL.TryParsePhanTramGiamGia(tb.Text, out decimal phanTram))
        {
            dong.DaChinhTayGiamGia = true;
            dong.PhanTramGiamGia = phanTram;
        }

        _dangDongBoUI = true;
        tb.Text = dong.PhanTramGiamGia.ToString("0.##", CultureInfo.InvariantCulture);
        _dangDongBoUI = false;

        TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi, SessionContext.IsOwner);
        CapNhatTongKet();
    }

    private void btn_ChonNhanhGiamGia_Click(object sender, RoutedEventArgs e)
    {
        if (!SessionContext.IsOwner || _cheDoBanSi || sender is not Button { Tag: DongGioHangDTO dong } btn) return;
        if (!decimal.TryParse(btn.CommandParameter?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out decimal mucChon)) return;

        dong.DaChinhTayGiamGia = true;
        dong.PhanTramGiamGia = dong.PhanTramGiamGia == mucChon ? 0m : mucChon;

        TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi, SessionContext.IsOwner);
        DongBoTextBoxGiamGia(dong, boQuaKhiDangFocus: false);
        CapNhatTongKet();
    }

    private void txt_SoLuongMacDinh_LostFocus(object sender, RoutedEventArgs e)
    {
        decimal kg = LaySoLuongMacDinh();
        txt_SoLuongMacDinh.Text = kg.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private async void btn_ThanhToan_Click(object sender, RoutedEventArgs e)
    {
        if (_dangThanhToan) return;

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

        TinhGiaPOSBLL.TinhLaiGiaTheoNhom(_hoaDonHienTai.GioHang, _cheDoBanSi, SessionContext.IsOwner);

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
        decimal tongGoc = _hoaDonHienTai.GioHang.Sum(x => x.ThanhTienGoc);
        decimal tongGiam = _hoaDonHienTai.GioHang.Sum(x => x.TienGiamGia);
        decimal tongTien = _hoaDonHienTai.GioHang.Sum(x => x.ThanhTien);

        string? hinhThucApi = (giaoNgayTaiQuay && tongTien > 0m)
            ? phuongThucUI switch
            {
                PtVietQR => PaymentMethods.VietQR,
                PtGhiNo => PaymentMethods.GhiNo,
                _ => PaymentMethods.TienMat
            }
            : null;

        string phuongThucIn = tongTien == 0m ? "Miễn thanh toán (Giảm 100%)" : phuongThucUI;
        decimal daThanhToan = (!giaoNgayTaiQuay || tongTien == 0m || hinhThucApi == PaymentMethods.GhiNo) ? 0m : tongTien;

        ChungTuGanNhatDTO chungTu = new()
        {
            MaChungTu = "HD-CHO-LUU",
            LoaiChungTu = !giaoNgayTaiQuay ? "Phiếu giao hàng sỉ (A4/A5)" : (_cheDoBanSi ? "Hóa đơn bán sỉ tại quầy" : "Hóa đơn bán lẻ"),
            TrangThai = !giaoNgayTaiQuay ? "Đang giao (chờ nghiệm thu thực nhận)" : (tongTien == 0m ? "Hoàn tất (Miễn thanh toán)" : (hinhThucApi == PaymentMethods.GhiNo ? "Hoàn tất (Ghi nợ)" : "Hoàn tất (thanh toán 100%)")),
            KhachHang = khChon.TenKH,
            PhuongThucTT = phuongThucIn,
            ThoiGian = DateTime.Now,
            TongTrongLuongKg = tongKg,
            TongTienGoc = tongGoc,
            TongGiamGia = tongGiam,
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
                    PhanTramGiamGia = d.PhanTramGiamGia,
                    ThanhTienGoc = d.ThanhTienGoc,
                    ThanhTien = d.ThanhTien,
                    DangApGiaSi = d.DangApGiaSi
                })
                .ToList()
        };

        string? maVietQr = (hinhThucApi == PaymentMethods.VietQR && daThanhToan > 0m)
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
            ChiTiet: _hoaDonHienTai.GioHang
                .Select(d => new HoaDonItemRequest(
                    d.MaMH,
                    d.SoLuongKg,
                    (!_cheDoBanSi && SessionContext.IsOwner && d.DaChinhTayGiamGia) ? d.PhanTramGiamGia : null))
                .ToList());

        _dangThanhToan = true;
        btn_ThanhToan.IsEnabled = false;
        try
        {
            CreatedVoucherResponse? created = null;
            winHoaDonThanhToan hoaDonWin = new(
                chungTu,
                cheDoXacNhan: true,
                onXacNhanLuuAsync: async () =>
                {
                    created = await ApiClient.Instance.CreateOrderAsync(req);
                    chungTu.MaHD = created.Id;
                    chungTu.MaChungTu = created.SoChungTu;
                    return created.SoChungTu;
                })
            {
                Owner = Window.GetWindow(this)
            };

            hoaDonWin.ShowDialog();
            if (!hoaDonWin.DaLuuThanhCong || created is null)
                return;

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
            DongBoCheDoGiaTheSanPham();
            LocDanhSachSanPham();

            _hoaDonHienTai.GioHang.Clear();
            _hoaDonHienTai.GhiChu = string.Empty;
            _hoaDonHienTai.NguoiGiaoHang = string.Empty;
            txt_GhiChuDonHang.Text = string.Empty;
            txt_NguoiGiaoHang.Text = string.Empty;
            CapNhatTongKet();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lập hóa đơn", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangThanhToan = false;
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

    private static void FocusControlPos(Control ctrl)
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

    private static void ThuThapButtonTrong(DependencyObject root, List<Button> dst)
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            if (child is Button btn && btn.Tag is SanPhamPOSDTO)
                dst.Add(btn);
            else
                ThuThapButtonTrong(child, dst);
        }
    }

    private List<Button> LayDanhSachNutSanPham()
    {
        List<Button> ds = [];
        ThuThapButtonTrong(ic_DanhSachHang, ds);
        return ds;
    }

    private void UserControl_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        Key phim = GiaiMaPhim(e);

        ComboBox? openCombo = cbo_KhachHang.IsDropDownOpen ? cbo_KhachHang
                            : cbo_NhomHang.IsDropDownOpen ? cbo_NhomHang
                            : cbo_PhuongThucTT.IsDropDownOpen ? cbo_PhuongThucTT
                            : null;
        if (openCombo is not null)
        {
            if (phim is Key.Down or Key.Up && openCombo.Items.Count > 0)
            {
                int count = openCombo.Items.Count;
                int cur = Keyboard.FocusedElement is ComboBoxItem fi
                    ? openCombo.ItemContainerGenerator.IndexFromContainer(fi)
                    : Math.Max(0, openCombo.SelectedIndex);
                if (cur < 0) cur = Math.Max(0, openCombo.SelectedIndex);
                int next = phim == Key.Down ? (cur + 1) % count : (cur - 1 + count) % count;
                if (openCombo.ItemContainerGenerator.ContainerFromIndex(next) is ComboBoxItem ni)
                {
                    ni.BringIntoView();
                    ni.Focus();
                    e.Handled = true;
                }
            }
            else if (phim == Key.Enter)
            {
                if (Keyboard.FocusedElement is ComboBoxItem fi)
                {
                    int idx = openCombo.ItemContainerGenerator.IndexFromContainer(fi);
                    if (idx >= 0) openCombo.SelectedIndex = idx;
                }
                openCombo.IsDropDownOpen = false;
                e.Handled = true;
            }
            else if (phim is Key.Left or Key.Right)
            {
                Control[] row = openCombo == cbo_PhuongThucTT
                    ? [cbo_PhuongThucTT]
                    : [cbo_KhachHang, cbo_NhomHang];
                int idx = Array.IndexOf(row, openCombo);
                Control? target = TimControlHopLe(row, idx, phim == Key.Left ? -1 : 1);
                if (target is not null)
                {
                    openCombo.IsDropDownOpen = false;
                    _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () => FocusControlPos(target));
                    e.Handled = true;
                }
            }
            return;
        }

        if (phim == Key.F2)
        {
            _cheDoBanSi = !_cheDoBanSi;
            CapNhatTrangThaiCheDo();
            e.Handled = true;
            return;
        }
        if (phim == Key.F3)
        {
            txt_TimHangHoa.Focus();
            txt_TimHangHoa.SelectAll();
            e.Handled = true;
            return;
        }
        if (phim == Key.F4)
        {
            cbo_KhachHang.Focus();
            e.Handled = true;
            return;
        }
        if (phim == Key.F8)
        {
            TaoHoaDonMoi(chonNgay: true);
            e.Handled = true;
            return;
        }
        if (phim == Key.F9 && btn_ThanhToan.IsEnabled && !_dangThanhToan)
        {
            btn_ThanhToan_Click(btn_ThanhToan, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        if (phim is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter)) return;

        List<Button> cardBtns = LayDanhSachNutSanPham();
        Control? dauChotDon = TimControlHopLe([txt_NguoiGiaoHang, cbo_PhuongThucTT, btn_ThanhToan], -1, 1);

        // 1. Thanh Top POS
        Control[] topBar = [txt_TimHangHoa, txt_SoLuongMacDinh, btn_ThemHoaDon, btn_InLai, btn_QuayLaiQuanLy];
        int topIdx = Array.FindIndex(topBar, c => c.IsKeyboardFocusWithin);
        if (topIdx >= 0)
        {
            if (phim == Key.Down)
            {
                if (cardBtns.Count > 0) cardBtns[0].Focus();
                else cbo_KhachHang.Focus();
                e.Handled = true;
            }
            else if (phim is Key.Left or Key.Right)
            {
                if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                {
                    if (phim == Key.Left && tb.CaretIndex > 0) return;
                    if (phim == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                }
                Control? ke = TimControlHopLe(topBar, topIdx, phim == Key.Left ? -1 : 1);
                if (ke is not null) { FocusControlPos(ke); e.Handled = true; }
            }
            else if (phim == Key.Enter && topBar[topIdx] == txt_SoLuongMacDinh)
            {
                FocusControlPos(txt_TimHangHoa);
                e.Handled = true;
            }
            return;
        }

        // 2. Bộ lọc Khách hàng & Nhóm hàng bên phải
        Control[] rightFilter = [cbo_KhachHang, cbo_NhomHang];
        int rfIdx = Array.FindIndex(rightFilter, c => c.IsKeyboardFocusWithin);
        if (rfIdx >= 0)
        {
            if (phim == Key.Up) { FocusControlPos(txt_TimHangHoa); e.Handled = true; }
            else if (phim == Key.Down)
            {
                if (cardBtns.Count > 0) cardBtns[0].Focus();
                else if (dauChotDon is not null) FocusControlPos(dauChotDon);
                e.Handled = true;
            }
            else if (phim is Key.Left or Key.Right)
            {
                Control? ke = TimControlHopLe(rightFilter, rfIdx, phim == Key.Left ? -1 : 1);
                if (ke is not null) { FocusControlPos(ke); e.Handled = true; }
            }
            else if (phim == Key.Enter && rightFilter[rfIdx] is ComboBox combo)
            {
                combo.IsDropDownOpen = true;
                e.Handled = true;
            }
            return;
        }

        // 3. Lưới thẻ mặt hàng 3 cột
        if (Keyboard.FocusedElement is Button focusedCard && focusedCard.Tag is SanPhamPOSDTO)
        {
            int idx = cardBtns.IndexOf(focusedCard);
            if (idx >= 0)
            {
                if (phim == Key.Left && idx > 0)
                {
                    cardBtns[idx - 1].BringIntoView();
                    cardBtns[idx - 1].Focus();
                    e.Handled = true;
                }
                else if (phim == Key.Right && idx < cardBtns.Count - 1)
                {
                    cardBtns[idx + 1].BringIntoView();
                    cardBtns[idx + 1].Focus();
                    e.Handled = true;
                }
                else if (phim == Key.Up)
                {
                    if (idx - 3 >= 0)
                    {
                        cardBtns[idx - 3].BringIntoView();
                        cardBtns[idx - 3].Focus();
                    }
                    else
                    {
                        FocusControlPos(cbo_KhachHang);
                    }
                    e.Handled = true;
                }
                else if (phim == Key.Down)
                {
                    if (idx + 3 < cardBtns.Count)
                    {
                        cardBtns[idx + 3].BringIntoView();
                        cardBtns[idx + 3].Focus();
                    }
                    else if (dauChotDon is not null)
                    {
                        FocusControlPos(dauChotDon);
                    }
                    e.Handled = true;
                }
                return;
            }
        }

        // 4. Cụm chốt đơn góc phải dưới
        Control[] checkoutCol = [txt_NguoiGiaoHang, cbo_PhuongThucTT, btn_ThanhToan];
        int cIdx = Array.FindIndex(checkoutCol, c => c.IsKeyboardFocusWithin);
        if (cIdx >= 0)
        {
            if (phim == Key.Up)
            {
                Control? prev = TimControlHopLe(checkoutCol, cIdx, -1);
                if (prev is not null) FocusControlPos(prev);
                else if (cardBtns.Count > 0)
                {
                    cardBtns[^1].BringIntoView();
                    cardBtns[^1].Focus();
                }
                else FocusControlPos(cbo_KhachHang);
                e.Handled = true;
            }
            else if (phim == Key.Down)
            {
                Control? next = TimControlHopLe(checkoutCol, cIdx, 1);
                if (next is not null) FocusControlPos(next);
                e.Handled = true;
            }
            else if (phim == Key.Enter)
            {
                if (checkoutCol[cIdx] == txt_NguoiGiaoHang)
                {
                    FocusControlPos(cbo_PhuongThucTT);
                    e.Handled = true;
                }
                else if (checkoutCol[cIdx] is ComboBox combo)
                {
                    combo.IsDropDownOpen = true;
                    e.Handled = true;
                }
            }
        }
    }
}
