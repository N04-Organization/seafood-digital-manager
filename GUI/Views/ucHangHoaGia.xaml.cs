using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GUI.BLL;
using GUI.DTO;
using GUI.Views.Popups;

namespace GUI.Views;

public partial class ucHangHoaGia : UserControl
{
    private List<NhomHangDTO> _dsNhomHang = new();
    private List<KhoBeDTO> _dsKhoBe = new();
    private List<MatHangDTO> _dsMatHang = new();
    private List<LichSuGiaDTO> _dsLichSuGia = new();
    private List<BangGiaNgayItemDTO> _dsBangGiaNgay = new();

    private string _vaiTroHienTai = "ChuSoHuu";
    private bool _dangNapBoLoc;
    private bool _dangDongBoGiaInline;
    private bool _dangTuCapNhat;
    private int _phienBanDaNap = -1;

    public ucHangHoaGia()
    {
        InitializeComponent();

        TaiDuLieuMock();
        KhoiTaoBoLoc();
        LamMoiTatCaDuLieu(phatSuKien: false);

        Loaded += ucHangHoaGia_Loaded;
        Unloaded += ucHangHoaGia_Unloaded;
    }

    private void ucHangHoaGia_Loaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
        KhoDuLieuChung.DuLieuThayDoi += KhoDuLieuChung_DuLieuThayDoi;

        if (_phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
        {
            LamMoiTatCaDuLieu(phatSuKien: false);
        }
    }

    private void ucHangHoaGia_Unloaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
    }

    private void KhoDuLieuChung_DuLieuThayDoi()
    {
        if (_dangTuCapNhat)
        {
            return;
        }

        LamMoiTatCaDuLieu(phatSuKien: false);
    }

    /// <summary>
    /// Điểm tải dữ liệu dùng chung từ KhoDuLieuChung (thay bằng lệnh gọi BLL/DAL SQL Server ở bước sau).
    /// </summary>
    private void TaiDuLieuMock()
    {
        _dsNhomHang = KhoDuLieuChung.DsNhomHang;
        _dsKhoBe = KhoDuLieuChung.DsKhoBe;
        _dsMatHang = KhoDuLieuChung.DsMatHang;
        _dsLichSuGia = KhoDuLieuChung.DsLichSuGia;
    }

    private void KhoiTaoBoLoc()
    {
        _dangNapBoLoc = true;

        cbo_LocTrangThai.ItemsSource = new List<KeyValuePair<string, string>>
        {
            new("ALL", "Tất cả trạng thái"),
            new("DangBan", "Đang bán"),
            new("SapHetTon", "Sắp hết tồn bể"),
            new("ThanhLy", "Hàng ngộp / Thanh lý"),
            new("DaKhoa", "Đã khóa")
        };
        cbo_LocTrangThai.SelectedIndex = 0;

        cbo_LoaiKhoBe.ItemsSource = new List<string>
        {
            "Bể nước mặn",
            "Bể nước ngọt",
            "Kho lạnh / Đá vảy"
        };
        cbo_LoaiKhoBe.SelectedIndex = 0;

        NapLaiBoLocNhomVaKho();
        _dangNapBoLoc = false;
    }

    private void NapLaiBoLocNhomVaKho()
    {
        string? nhomDangChon = cbo_LocNhomHang.SelectedValue as string;
        string? khoDangChon = cbo_LocKhoBe.SelectedValue as string;
        string? nhomBangGiaDangChon = cbo_LocNhomBangGia.SelectedValue as string;

        List<NhomHangDTO> dsNhomLoc = new() { new NhomHangDTO { MaNhom = "ALL", TenNhom = "Tất cả nhóm hàng" } };
        dsNhomLoc.AddRange(_dsNhomHang);

        cbo_LocNhomHang.ItemsSource = dsNhomLoc;
        cbo_LocNhomHang.SelectedValue = dsNhomLoc.Any(x => x.MaNhom == nhomDangChon) ? nhomDangChon! : "ALL";

        cbo_LocNhomBangGia.ItemsSource = dsNhomLoc;
        cbo_LocNhomBangGia.SelectedValue = dsNhomLoc.Any(x => x.MaNhom == nhomBangGiaDangChon) ? nhomBangGiaDangChon! : "ALL";

        List<KhoBeDTO> dsKhoLoc = new() { new KhoBeDTO { MaKhoBe = "ALL", TenKhoBe = "Tất cả kho / bể" } };
        dsKhoLoc.AddRange(_dsKhoBe);

        cbo_LocKhoBe.ItemsSource = dsKhoLoc;
        cbo_LocKhoBe.SelectedValue = dsKhoLoc.Any(x => x.MaKhoBe == khoDangChon) ? khoDangChon! : "ALL";
    }

    private void LamMoiTatCaDuLieu(bool phatSuKien = true)
    {
        if (phatSuKien)
        {
            PhatThayDoiDuLieuChung();
        }
        else
        {
            HangHoaGiaBLL.DongBoThongKeNhomVaKhoBe(_dsNhomHang, _dsKhoBe, _dsMatHang);
        }

        NapLaiBoLocNhomVaKho();

        dg_NhomHang.ItemsSource = null;
        dg_NhomHang.ItemsSource = _dsNhomHang;

        dg_KhoBe.ItemsSource = null;
        dg_KhoBe.ItemsSource = _dsKhoBe;

        ApDungLocMatHang();
        KhoiTaoBangGiaNgay();
        CapNhatKpiTongQuan();
        _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
    }

    private void PhatThayDoiDuLieuChung()
    {
        _dangTuCapNhat = true;
        try
        {
            KhoDuLieuChung.ThongBaoThayDoi();
        }
        finally
        {
            _dangTuCapNhat = false;
        }

        _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
    }

    private void CapNhatKpiTongQuan()
    {
        int tongDangBan = _dsMatHang.Count(m => m.DangKinhDoanh);
        int sapHetTon = _dsMatHang.Count(m => m.LaCanhBaoTon);

        lbl_KpiTongSKU.Text = $"{tongDangBan} mặt hàng đang bán";
        lbl_KpiCanhBaoTon.Text = $"{sapHetTon} sắp hết bể";
        lbl_KpiNhomKho.Text = $"{_dsNhomHang.Count} nhóm • {_dsKhoBe.Count} kho bể";
    }

    private void ApDungLocMatHang()
    {
        string? maNhom = cbo_LocNhomHang.SelectedValue as string;
        string? maKhoBe = cbo_LocKhoBe.SelectedValue as string;
        string? trangThai = cbo_LocTrangThai.SelectedValue as string;

        List<MatHangDTO> ketQua = HangHoaGiaBLL.LocMatHang(
            _dsMatHang,
            txt_TimMatHang.Text,
            maNhom,
            maKhoBe,
            trangThai);

        dg_MatHang.ItemsSource = ketQua;
        lbl_DemKetQuaLoc.Text = $"Đang hiển thị {ketQua.Count} / {_dsMatHang.Count} mặt hàng";
    }

    private void KhoiTaoBangGiaNgay()
    {
        bool chiXem = _vaiTroHienTai != "ChuSoHuu";
        _dsBangGiaNgay = _dsMatHang
            .Where(m => m.DangKinhDoanh)
            .Select(m => new BangGiaNgayItemDTO
            {
                MaSKU = m.MaSKU,
                TenMH = m.TenMH,
                MaNhom = m.MaNhom,
                TenNhom = m.TenNhom,
                NguongKgGiaSi = m.NguongKgGiaSi,
                GiaNhapGanNhat = m.GiaNhapGanNhat,
                GiaBanLeCu = m.GiaBanLe,
                GiaBanLeMoi = m.GiaBanLe,
                GiaBanSiCu = m.GiaBanSi,
                GiaBanSiMoi = m.GiaBanSi,
                ChiXem = chiXem
            })
            .ToList();

        LocBangGiaNgay();
    }

    private void LocBangGiaNgay()
    {
        string tuKhoa = txt_TimBangGia.Text.Trim();
        string? maNhom = cbo_LocNhomBangGia.SelectedValue as string;

        IEnumerable<BangGiaNgayItemDTO> query = _dsBangGiaNgay;

        if (!string.IsNullOrWhiteSpace(maNhom) && maNhom != "ALL")
        {
            query = query.Where(x => string.Equals(x.MaNhom, maNhom, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            query = query.Where(x =>
                x.MaSKU.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                x.TenMH.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase));
        }

        dg_BangGiaNgay.ItemsSource = query.ToList();
        CapNhatTrangThaiBangGia();
    }

    private void CapNhatTrangThaiBangGia()
    {
        int soThayDoi = _dsBangGiaNgay.Count(x => x.DaThayDoi);
        int soBanLo = _dsBangGiaNgay.Count(x => x.BienLaiLePhanTram <= 0m);

        lbl_TrangThaiBangGia.Text = soThayDoi == 0
            ? $"Chưa có dòng giá nào thay đổi.{(soBanLo > 0 ? $" ({soBanLo} mặt hàng biên lãi ≤ 0%)" : string.Empty)}"
            : $"Có {soThayDoi} mặt hàng đã điều chỉnh giá chờ lưu.{(soBanLo > 0 ? $" Cảnh báo: {soBanLo} mặt hàng biên lãi ≤ 0%!" : string.Empty)}";

        lbl_TrangThaiBangGia.Foreground = soBanLo > 0
            ? (Brush)FindResource("DangerStrongBrush")
            : (soThayDoi > 0 ? (Brush)FindResource("PrimaryBlueBrush") : (Brush)FindResource("TextPrimaryBrush"));
    }

    public void ApDungPhanQuyen(string vaiTro)
    {
        _vaiTroHienTai = vaiTro;
        bool laChuSoHuu = vaiTro == "ChuSoHuu";

        lbl_TrangThaiQuyen.Text = laChuSoHuu
            ? "Quyền: Chủ sở hữu (Toàn quyền)"
            : "Quyền: Nhân viên (Chỉ xem)";
        bd_QuyenHan.Background = laChuSoHuu
            ? new SolidColorBrush(Color.FromRgb(239, 246, 255))
            : new SolidColorBrush(Color.FromRgb(254, 243, 199));

        Visibility quyenSua = laChuSoHuu ? Visibility.Visible : Visibility.Collapsed;
        btn_ThemMatHang.Visibility = quyenSua;
        btn_SuaMatHang.Visibility = quyenSua;
        btn_KhoaMatHang.Visibility = quyenSua;

        btn_LuuBangGiaNgay.IsEnabled = laChuSoHuu;
        btn_DatLaiBangGia.IsEnabled = laChuSoHuu;
        txt_GhiChuBangGia.IsReadOnly = !laChuSoHuu;

        btn_ThemNhomHang.IsEnabled = laChuSoHuu;
        btn_LuuNhomHang.IsEnabled = laChuSoHuu;
        btn_ThemKhoBe.IsEnabled = laChuSoHuu;
        btn_LuuKhoBe.IsEnabled = laChuSoHuu;

        foreach (BangGiaNgayItemDTO item in _dsBangGiaNgay)
        {
            item.ChiXem = !laChuSoHuu;
        }
    }

    private void BoLocMatHang_Changed(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimMH.Visibility = string.IsNullOrEmpty(txt_TimMatHang.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (!_dangNapBoLoc)
        {
            ApDungLocMatHang();
        }
    }

    private void BoLocMatHang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_dangNapBoLoc)
        {
            ApDungLocMatHang();
        }
    }

    private void btn_LamMoiLoc_Click(object sender, RoutedEventArgs e)
    {
        _dangNapBoLoc = true;
        txt_TimMatHang.Text = string.Empty;
        cbo_LocNhomHang.SelectedValue = "ALL";
        cbo_LocKhoBe.SelectedValue = "ALL";
        cbo_LocTrangThai.SelectedValue = "ALL";
        _dangNapBoLoc = false;
        ApDungLocMatHang();
    }

    private void btn_ThemMatHang_Click(object sender, RoutedEventArgs e)
    {
        frmThemSuaMatHang popup = new(_dsNhomHang, _dsKhoBe, _dsMatHang)
        {
            Owner = Window.GetWindow(this)
        };

        if (popup.ShowDialog() == true && popup.MatHangKetQua is not null)
        {
            _dsMatHang.Insert(0, popup.MatHangKetQua);
            _dsLichSuGia.Insert(0, new LichSuGiaDTO
            {
                MaSKU = popup.MatHangKetQua.MaSKU,
                NgayCapNhat = DateTime.Now,
                GiaNhap = popup.MatHangKetQua.GiaNhapGanNhat,
                GiaBanLeCu = popup.MatHangKetQua.GiaBanLe,
                GiaBanLeMoi = popup.MatHangKetQua.GiaBanLe,
                GiaBanSiCu = popup.MatHangKetQua.GiaBanSi,
                GiaBanSiMoi = popup.MatHangKetQua.GiaBanSi,
                NguoiCapNhat = "Chủ sở hữu",
                GhiChu = "Khởi tạo mặt hàng mới"
            });
            LamMoiTatCaDuLieu();
        }
    }

    private void btn_SuaMatHang_Click(object sender, RoutedEventArgs e)
    {
        MoPopupSuaMatHang();
    }

    private void dg_MatHang_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_vaiTroHienTai == "ChuSoHuu")
        {
            MoPopupSuaMatHang();
        }
        else
        {
            btn_XemLichSuGia_Click(sender, e);
        }
    }

    private void MoPopupSuaMatHang()
    {
        if (dg_MatHang.SelectedItem is not MatHangDTO dangChon)
        {
            MessageBox.Show("Vui lòng chọn một mặt hàng trong danh sách để chỉnh sửa.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        frmThemSuaMatHang popup = new(_dsNhomHang, _dsKhoBe, _dsMatHang, dangChon)
        {
            Owner = Window.GetWindow(this)
        };

        if (popup.ShowDialog() == true && popup.MatHangKetQua is not null)
        {
            MatHangDTO moi = popup.MatHangKetQua;
            if (dangChon.GiaBanLe != moi.GiaBanLe || dangChon.GiaBanSi != moi.GiaBanSi)
            {
                _dsLichSuGia.Insert(0, new LichSuGiaDTO
                {
                    MaSKU = dangChon.MaSKU,
                    NgayCapNhat = DateTime.Now,
                    GiaNhap = moi.GiaNhapGanNhat,
                    GiaBanLeCu = dangChon.GiaBanLe,
                    GiaBanLeMoi = moi.GiaBanLe,
                    GiaBanSiCu = dangChon.GiaBanSi,
                    GiaBanSiMoi = moi.GiaBanSi,
                    NguoiCapNhat = "Chủ sở hữu",
                    GhiChu = "Cập nhật từ hồ sơ mặt hàng"
                });
            }

            dangChon.TenMH = moi.TenMH;
            dangChon.MaNhom = moi.MaNhom;
            dangChon.MaKhoBe = moi.MaKhoBe;
            dangChon.PhanLoaiHang = moi.PhanLoaiHang;
            dangChon.GiaNhapGanNhat = moi.GiaNhapGanNhat;
            dangChon.GiaBanLe = moi.GiaBanLe;
            dangChon.GiaBanSi = moi.GiaBanSi;
            dangChon.SoLuongTon = moi.SoLuongTon;
            dangChon.NguongTonToiThieu = moi.NguongTonToiThieu;
            dangChon.NgayCapNhatGia = DateTime.Now;

            LamMoiTatCaDuLieu();
        }
    }

    private void btn_KhoaMatHang_Click(object sender, RoutedEventArgs e)
    {
        if (dg_MatHang.SelectedItem is not MatHangDTO dangChon)
        {
            MessageBox.Show("Vui lòng chọn một mặt hàng để khóa hoặc mở bán.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string hanhDong = dangChon.DangKinhDoanh ? "khóa (ngừng bán)" : "mở bán lại";
        if (MessageBox.Show($"Bạn muốn {hanhDong} mặt hàng {dangChon.TenMH} ({dangChon.MaSKU})?", "Xác nhận", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        dangChon.DangKinhDoanh = !dangChon.DangKinhDoanh;
        LamMoiTatCaDuLieu();
    }

    private void btn_XemLichSuGia_Click(object sender, RoutedEventArgs e)
    {
        if (dg_MatHang.SelectedItem is not MatHangDTO dangChon)
        {
            MessageBox.Show("Vui lòng chọn một mặt hàng để xem lịch sử giá.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        MoPopupLichSuGia(dangChon);
    }

    private void btn_LichSuDongBangGia_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: BangGiaNgayItemDTO item })
        {
            MatHangDTO? mh = _dsMatHang.FirstOrDefault(x => string.Equals(x.MaSKU, item.MaSKU, StringComparison.OrdinalIgnoreCase));
            if (mh is not null)
            {
                MoPopupLichSuGia(mh);
            }
        }
    }

    private void MoPopupLichSuGia(MatHangDTO mh)
    {
        frmLichSuGia popup = new(mh, _dsLichSuGia)
        {
            Owner = Window.GetWindow(this)
        };
        popup.ShowDialog();
    }

    private void BoLocBangGia_Changed(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimBangGia.Visibility = string.IsNullOrEmpty(txt_TimBangGia.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (!_dangNapBoLoc)
        {
            LocBangGiaNgay();
        }
    }

    private void cbo_LocNhomBangGia_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_dangNapBoLoc)
        {
            LocBangGiaNgay();
        }
    }

    private void txt_GhiChuBangGia_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderGhiChuGia.Visibility = string.IsNullOrEmpty(txt_GhiChuBangGia.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void txt_GiaLeInline_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_dangDongBoGiaInline || sender is not TextBox { Tag: BangGiaNgayItemDTO item } tb)
        {
            return;
        }

        if (TryParseTienSoNguyen(tb.Text, out decimal giaMoi))
        {
            item.GiaBanLeMoi = giaMoi;
            CapNhatTrangThaiBangGia();
        }
    }

    private void txt_GiaLeInline_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox { Tag: BangGiaNgayItemDTO item } tb)
        {
            return;
        }

        if (TryParseTienSoNguyen(tb.Text, out decimal giaMoi) && giaMoi > 0m)
        {
            item.GiaBanLeMoi = giaMoi;
        }

        _dangDongBoGiaInline = true;
        tb.Text = item.GiaBanLeMoi.ToString("0", CultureInfo.InvariantCulture);
        _dangDongBoGiaInline = false;
        CapNhatTrangThaiBangGia();
    }

    private void txt_GiaSiInline_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_dangDongBoGiaInline || sender is not TextBox { Tag: BangGiaNgayItemDTO item } tb)
        {
            return;
        }

        if (TryParseTienSoNguyen(tb.Text, out decimal giaMoi))
        {
            item.GiaBanSiMoi = giaMoi;
            CapNhatTrangThaiBangGia();
        }
    }

    private void txt_GiaSiInline_LostFocus(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox { Tag: BangGiaNgayItemDTO item } tb)
        {
            return;
        }

        if (TryParseTienSoNguyen(tb.Text, out decimal giaMoi) && giaMoi > 0m)
        {
            item.GiaBanSiMoi = giaMoi;
        }

        _dangDongBoGiaInline = true;
        tb.Text = item.GiaBanSiMoi.ToString("0", CultureInfo.InvariantCulture);
        _dangDongBoGiaInline = false;
        CapNhatTrangThaiBangGia();
    }

    private static bool TryParseTienSoNguyen(string? text, out decimal giaTri)
    {
        giaTri = 0m;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string clean = new(text.Where(char.IsDigit).ToArray());
        return decimal.TryParse(clean, NumberStyles.Integer, CultureInfo.InvariantCulture, out giaTri);
    }

    private void btn_DatLaiBangGia_Click(object sender, RoutedEventArgs e)
    {
        KhoiTaoBangGiaNgay();
    }

    private void btn_LuuBangGiaNgay_Click(object sender, RoutedEventArgs e)
    {
        List<BangGiaNgayItemDTO> dongThayDoi = _dsBangGiaNgay.Where(x => x.DaThayDoi).ToList();
        if (dongThayDoi.Count == 0)
        {
            MessageBox.Show("Chưa có mặt hàng nào được thay đổi giá.", "Bảng giá ngày", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (dongThayDoi.Any(x => x.GiaBanLeMoi <= 0m || (x.CoTheSuaGiaSi && x.GiaBanSiMoi <= 0m)))
        {
            MessageBox.Show("Giá bán lẻ và giá bán sỉ phải lớn hơn 0 đ.", "Kiểm tra bảng giá", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        List<BangGiaNgayItemDTO> dongBanLo = dongThayDoi.Where(x => x.BienLaiLePhanTram <= 0m).ToList();
        if (dongBanLo.Count > 0)
        {
            string dsTen = string.Join(", ", dongBanLo.Select(x => x.MaSKU));
            if (MessageBox.Show($"Các mặt hàng sau đang có biên lãi bán lẻ ≤ 0% ({dsTen}). Bạn có chắc muốn áp dụng bảng giá ngày?", "Cảnh báo bán lỗ", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }
        }

        int soCapNhat = HangHoaGiaBLL.CapNhatBangGiaNgay(
            _dsMatHang,
            _dsBangGiaNgay,
            _dsLichSuGia,
            "Chủ sở hữu",
            txt_GhiChuBangGia.Text,
            DateTime.Now);

        txt_GhiChuBangGia.Text = string.Empty;
        PhatThayDoiDuLieuChung();
        ApDungLocMatHang();
        CapNhatTrangThaiBangGia();

        MessageBox.Show($"Đã lưu bảng giá ngày cho {soCapNhat} mặt hàng và ghi nhận vào Lịch sử giá.", "Thành công", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void dg_NhomHang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_NhomHang.SelectedItem is NhomHangDTO nhom)
        {
            txt_MaNhom.Text = nhom.MaNhom;
            txt_TenNhom.Text = nhom.TenNhom;
            txt_NguongKgGiaSi.Text = nhom.NguongKgGiaSi?.ToString("0.###", CultureInfo.InvariantCulture) ?? string.Empty;
        }
    }

    private void btn_ThemNhomHang_Click(object sender, RoutedEventArgs e)
    {
        string ma = txt_MaNhom.Text.Trim().ToUpperInvariant();
        string ten = txt_TenNhom.Text.Trim();
        if (string.IsNullOrEmpty(ma) || string.IsNullOrEmpty(ten))
        {
            MessageBox.Show("Vui lòng nhập đầy đủ Mã nhóm và Tên nhóm hàng.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (_dsNhomHang.Any(x => string.Equals(x.MaNhom, ma, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show($"Mã nhóm '{ma}' đã tồn tại.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryParseNguongSi(txt_NguongKgGiaSi.Text, out decimal? nguongSi))
        {
            MessageBox.Show("Ngưỡng kg giá sỉ phải là số dương (hoặc để trống nếu chỉ bán lẻ).", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _dsNhomHang.Add(new NhomHangDTO
        {
            MaNhom = ma,
            TenNhom = ten,
            NguongKgGiaSi = nguongSi
        });

        LamMoiTatCaDuLieu();
    }

    private void btn_LuuNhomHang_Click(object sender, RoutedEventArgs e)
    {
        if (dg_NhomHang.SelectedItem is not NhomHangDTO nhomChon)
        {
            MessageBox.Show("Vui lòng chọn một nhóm hàng trong bảng bên dưới để cập nhật.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string ten = txt_TenNhom.Text.Trim();
        if (string.IsNullOrEmpty(ten))
        {
            MessageBox.Show("Tên nhóm hàng không được để trống.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TryParseNguongSi(txt_NguongKgGiaSi.Text, out decimal? nguongSi))
        {
            MessageBox.Show("Ngưỡng kg giá sỉ phải là số dương (hoặc để trống nếu chỉ bán lẻ).", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        nhomChon.TenNhom = ten;
        nhomChon.NguongKgGiaSi = nguongSi;
        LamMoiTatCaDuLieu();
    }

    private static bool TryParseNguongSi(string? input, out decimal? nguongSi)
    {
        nguongSi = null;
        if (string.IsNullOrWhiteSpace(input))
        {
            return true;
        }

        string clean = input.Trim().Replace(',', '.');
        if (decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal val) && val > 0m)
        {
            nguongSi = val;
            return true;
        }

        return false;
    }

    private void dg_KhoBe_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_KhoBe.SelectedItem is KhoBeDTO kho)
        {
            txt_MaKhoBe.Text = kho.MaKhoBe;
            txt_TenKhoBe.Text = kho.TenKhoBe;
            cbo_LoaiKhoBe.SelectedItem = kho.LoaiKhoBe;
            txt_SucChuaKg.Text = kho.SucChuaKg.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }

    private void btn_ThemKhoBe_Click(object sender, RoutedEventArgs e)
    {
        string ma = txt_MaKhoBe.Text.Trim().ToUpperInvariant();
        string ten = txt_TenKhoBe.Text.Trim();
        if (string.IsNullOrEmpty(ma) || string.IsNullOrEmpty(ten))
        {
            MessageBox.Show("Vui lòng nhập đầy đủ Mã và Tên kho/bể.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (_dsKhoBe.Any(x => string.Equals(x.MaKhoBe, ma, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show($"Mã kho/bể '{ma}' đã tồn tại.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string cleanSucChua = txt_SucChuaKg.Text.Trim().Replace(',', '.');
        if (!decimal.TryParse(cleanSucChua, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal sucChua) || sucChua <= 0m)
        {
            MessageBox.Show("Sức chứa tối đa (kg) phải là số dương.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _dsKhoBe.Add(new KhoBeDTO
        {
            MaKhoBe = ma,
            TenKhoBe = ten,
            LoaiKhoBe = cbo_LoaiKhoBe.SelectedItem?.ToString() ?? "Bể nước mặn",
            SucChuaKg = sucChua
        });

        LamMoiTatCaDuLieu();
    }

    private void btn_LuuKhoBe_Click(object sender, RoutedEventArgs e)
    {
        if (dg_KhoBe.SelectedItem is not KhoBeDTO khoChon)
        {
            MessageBox.Show("Vui lòng chọn một kho/bể trong bảng bên dưới để cập nhật.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string ten = txt_TenKhoBe.Text.Trim();
        string cleanSucChua = txt_SucChuaKg.Text.Trim().Replace(',', '.');
        if (string.IsNullOrEmpty(ten) ||
            !decimal.TryParse(cleanSucChua, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal sucChua) ||
            sucChua <= 0m)
        {
            MessageBox.Show("Vui lòng nhập Tên kho/bể và Sức chứa (kg) hợp lệ.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        khoChon.TenKhoBe = ten;
        khoChon.LoaiKhoBe = cbo_LoaiKhoBe.SelectedItem?.ToString() ?? "Bể nước mặn";
        khoChon.SucChuaKg = sucChua;
        LamMoiTatCaDuLieu();
    }
}
