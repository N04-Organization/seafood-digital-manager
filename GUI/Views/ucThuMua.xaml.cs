using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using GUI.BLL;
using GUI.DTO;

namespace GUI.Views;

public partial class ucThuMua : UserControl
{
    private readonly ObservableCollection<ChiTietThuMuaItem> _dsChiTiet = new();
    private double _tongTienPhieu = 0;

    public ucThuMua()
    {
        InitializeComponent();
        dg_Thumua.ItemsSource = _dsChiTiet;
    }

    private void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        // --- CỤM 1: THÔNG TIN PHIẾU NHẬP ---
        dtp_NgayMua.SelectedDate = DateTime.Now;

        cbo_Thuonglai.Items.Clear();
        cbo_Thuonglai.Items.Add("TL01 - Thương lái Tư Cua");
        cbo_Thuonglai.Items.Add("TL02 - Hộ nuôi Hai Lúa");
        cbo_Thuonglai.Items.Add("TL03 - Thương lái Ba Rạch Gốc");
        cbo_Thuonglai.SelectedIndex = 0;

        // --- CỤM 2: ĐỒNG BỘ MÃ MH - TÊN MH - GIÁ BÁN NGÀY TỪ DỮ LIỆU POS ---
        List<SanPhamPOSDTO> dsSanPhamPOS = TinhGiaPOSBLL.LayDanhSachSanPhamChung();

        cbo_MaMH.Items.Clear();
        cbo_TenMH.Items.Clear();
        cbo_Giabanngay.Items.Clear();

        foreach (SanPhamPOSDTO sp in dsSanPhamPOS)
        {
            cbo_MaMH.Items.Add(sp.MaSKU);
            cbo_TenMH.Items.Add(sp.TenSKU);
            cbo_Giabanngay.Items.Add(sp.GiaBanSi.ToString("N0"));
        }

        if (cbo_MaMH.Items.Count > 0)
        {
            cbo_MaMH.SelectedIndex = 0;
        }

        // --- TRẠNG THÁI BAN ĐẦU ---
        pnl_Chitiet.IsEnabled = false;
        pnl_DanhSach.Visibility = Visibility.Collapsed;

        // Nạp lại danh sách phiếu đã lập
        NapDanhSachPhieuDaLap();

        // Mặc định nhấn Enter sẽ kích hoạt nút Lập
        btn_Lap.IsDefault = true;
        btn_Them.IsDefault = false;
        txt_Maphieu.Focus();
    }

    // 1. Chọn Mã MH -> Tên MH và Giá bán ngày tự nhảy theo
    private void cbo_MaMH_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        int index = cbo_MaMH.SelectedIndex;
        if (index < 0) return;

        if (cbo_TenMH.SelectedIndex != index) cbo_TenMH.SelectedIndex = index;
        if (cbo_Giabanngay.SelectedIndex != index) cbo_Giabanngay.SelectedIndex = index;
    }

    // 2. Chọn Tên MH -> Mã MH và Giá bán ngày tự nhảy theo
    private void cbo_TenMH_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        int index = cbo_TenMH.SelectedIndex;
        if (index < 0) return;

        if (cbo_MaMH.SelectedIndex != index) cbo_MaMH.SelectedIndex = index;
        if (cbo_Giabanngay.SelectedIndex != index) cbo_Giabanngay.SelectedIndex = index;
    }

    // 3. Chọn Giá bán ngày -> Mã và Tên tự nhảy theo
    private void cbo_Giabanngay_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        int index = cbo_Giabanngay.SelectedIndex;
        if (index < 0) return;

        if (cbo_MaMH.SelectedIndex != index) cbo_MaMH.SelectedIndex = index;
        if (cbo_TenMH.SelectedIndex != index) cbo_TenMH.SelectedIndex = index;
    }

    // Nút Lập phiếu
    private void btn_Lap_Click(object sender, RoutedEventArgs e)
    {
        string maPhieu = txt_Maphieu.Text.Trim();
        if (string.IsNullOrWhiteSpace(maPhieu))
        {
            MessageBox.Show("Vui lòng nhập Mã phiếu trước khi lập!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_Maphieu.Focus();
            return;
        }

        if (ThuMuaBLL.DaTonTaiMaPhieu(maPhieu))
        {
            MessageBox.Show($"Mã phiếu [{maPhieu}] đã tồn tại trong lịch sử. Vui lòng nhập mã phiếu khác!", "Trùng mã phiếu", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_Maphieu.Focus();
            txt_Maphieu.SelectAll();
            return;
        }

        pnl_Chitiet.IsEnabled = true;   // Mở sáng khung Chi tiết mặt hàng
        pnl_Lapphieu.IsEnabled = false; // Khóa khung Lập phiếu lại để cố định thông tin

        // Chuyển phím Enter sang nút Thêm
        btn_Lap.IsDefault = false;
        btn_Them.IsDefault = true;

        cbo_MaMH.Focus();
    }

    // Nút Thêm mặt hàng
    private void btn_Them_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(txt_Soluong.Text))
        {
            MessageBox.Show("Vui lòng nhập Số lượng (kg)!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_Soluong.Focus();
            return;
        }

        string chuoiSoLuong = txt_Soluong.Text.Trim().Replace(',', '.');
        if (!double.TryParse(chuoiSoLuong, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double soLuong) || soLuong <= 0)
        {
            MessageBox.Show("Số lượng (kg) phải là số lớn hơn 0!", "Lỗi nhập liệu", MessageBoxButton.OK, MessageBoxImage.Error);
            txt_Soluong.Focus();
            return;
        }

        string chuoiDonGia = cbo_Giabanngay.Text.Replace(",", "").Replace(".", "").Trim();
        if (!double.TryParse(chuoiDonGia, out double donGia) || donGia <= 0)
        {
            MessageBox.Show("Giá bán ngày chưa hợp lệ!", "Lỗi nhập liệu", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        // Hiện khung danh sách bên dưới
        pnl_DanhSach.Visibility = Visibility.Visible;

        // Tính STT và Thành tiền
        int stt = _dsChiTiet.Count + 1;
        double thanhTien = Math.Round(soLuong * donGia, 0);

        _dsChiTiet.Add(new ChiTietThuMuaItem
        {
            STT = stt,
            MaMH = cbo_MaMH.SelectedItem?.ToString() ?? string.Empty,
            TenMH = cbo_TenMH.SelectedItem?.ToString() ?? string.Empty,
            Soluong = soLuong,
            Giabanngay = donGia.ToString("N0"),
            Thanhtien = thanhTien.ToString("N0")
        });

        _tongTienPhieu += thanhTien;
        lbl_TongTienPhieu.Text = $"Tổng tiền phiếu: {_tongTienPhieu:N0} đ";

        // Xóa trống ô Số lượng và đưa con trỏ quay lại cbo_MaMH
        txt_Soluong.Clear();
        cbo_MaMH.Focus();
    }

    // Nút Hoàn thành phiếu
    private void btn_Hoanthanhphieu_Click(object sender, RoutedEventArgs e)
    {
        if (_dsChiTiet.Count == 0)
        {
            MessageBox.Show("Phiếu thu mua chưa có mặt hàng nào để hoàn thành!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string maPhieu = txt_Maphieu.Text.Trim();
        string thuongLai = cbo_Thuonglai.SelectedItem?.ToString() ?? cbo_Thuonglai.Text;
        DateTime ngayNhap = dtp_NgayMua.SelectedDate ?? DateTime.Now;

        MessageBoxResult xacNhan = MessageBox.Show(
            $"Xác nhận hoàn thành phiếu [{maPhieu}] của [{thuongLai}]?\nTổng giá trị: {_tongTienPhieu:N0} đ",
            "Xác nhận hoàn thành phiếu",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question
        );

        if (xacNhan == MessageBoxResult.Yes)
        {
            // 1. Lưu phiếu thu mua đã lập vào lịch sử (bộ nhớ + file JSON)
            PhieuThuMuaDTO phieuMoi = new()
            {
                MaPhieu = maPhieu,
                ThuongLai = thuongLai,
                NgayNhap = ngayNhap,
                TongSoLuongKg = Math.Round(_dsChiTiet.Sum(x => x.Soluong), 3),
                TongTien = _tongTienPhieu,
                ChiTiet = _dsChiTiet.Select(x => new ChiTietThuMuaItem
                {
                    STT = x.STT,
                    MaMH = x.MaMH,
                    TenMH = x.TenMH,
                    Soluong = x.Soluong,
                    Giabanngay = x.Giabanngay,
                    Thanhtien = x.Thanhtien
                }).ToList()
            };

            ThuMuaBLL.LuuPhieuMoi(phieuMoi);

            // 2. Cộng số lượng (kg) của từng mặt hàng vào tồn kho chung
            foreach (ChiTietThuMuaItem item in _dsChiTiet)
            {
                TinhGiaPOSBLL.CongTonKhoSauThuMua(item.MaMH, (decimal)item.Soluong);
            }

            // 3. Cập nhật bảng lịch sử phiếu đã lập ngay bên dưới
            NapDanhSachPhieuDaLap();

            MessageBox.Show("Đã hoàn thành phiếu thu mua, lưu lịch sử và cập nhật tồn kho!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);

            // Reset toàn bộ giao diện nhập phiếu về trạng thái ban đầu
            txt_Maphieu.Clear();
            cbo_Thuonglai.SelectedIndex = 0;
            dtp_NgayMua.SelectedDate = DateTime.Now;

            txt_Soluong.Clear();
            if (cbo_MaMH.Items.Count > 0) cbo_MaMH.SelectedIndex = 0;

            _dsChiTiet.Clear();
            _tongTienPhieu = 0;
            lbl_TongTienPhieu.Text = "Tổng tiền phiếu: 0 đ";
            pnl_DanhSach.Visibility = Visibility.Collapsed;

            pnl_Lapphieu.IsEnabled = true;
            pnl_Chitiet.IsEnabled = false;

            // Trả phím Enter về lại nút Lập
            btn_Them.IsDefault = false;
            btn_Lap.IsDefault = true;

            txt_Maphieu.Focus();
        }
    }

    // Nạp và lọc danh sách phiếu thu mua đã lập
    private void NapDanhSachPhieuDaLap()
    {
        string tuKhoa = txt_TimPhieu.Text.Trim();
        List<PhieuThuMuaDTO> tatCa = ThuMuaBLL.LayDanhSachPhieuDaLap();

        List<PhieuThuMuaDTO> ketQua = string.IsNullOrWhiteSpace(tuKhoa)
            ? tatCa
            : tatCa.Where(p =>
                p.MaPhieu.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase) ||
                p.ThuongLai.Contains(tuKhoa, StringComparison.OrdinalIgnoreCase))
            .ToList();

        dg_PhieuDaLap.ItemsSource = null;
        dg_PhieuDaLap.ItemsSource = ketQua;

        double tongChi = ketQua.Sum(p => p.TongTien);
        lbl_ThongKePhieuDaLap.Text = $"{ketQua.Count} phiếu • Tổng chi: {tongChi:N0} đ";

        pnl_ChiTietPhieuDaLap.Visibility = Visibility.Collapsed;
    }

    private void txt_TimPhieu_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded) return;
        NapDanhSachPhieuDaLap();
    }

    private void dg_PhieuDaLap_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_PhieuDaLap.SelectedItem is PhieuThuMuaDTO phieu)
        {
            lbl_TieuDeChiTietPhieu.Text = $"Chi tiết phiếu {phieu.MaPhieu} — {phieu.ThuongLai} ({phieu.NgayNhapHienThi})";
            dg_ChiTietPhieuDaLap.ItemsSource = null;
            dg_ChiTietPhieuDaLap.ItemsSource = phieu.ChiTiet;
            pnl_ChiTietPhieuDaLap.Visibility = Visibility.Visible;
        }
        else
        {
            pnl_ChiTietPhieuDaLap.Visibility = Visibility.Collapsed;
        }
    }

    private void btn_DongChiTietPhieu_Click(object sender, RoutedEventArgs e)
    {
        dg_PhieuDaLap.SelectedItem = null;
        pnl_ChiTietPhieuDaLap.Visibility = Visibility.Collapsed;
    }
}