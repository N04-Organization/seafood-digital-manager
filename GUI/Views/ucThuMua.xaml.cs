using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using GUI.BLL;
using GUI.DTO;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class ucThuMua : UserControl
{
    private readonly ObservableCollection<ChiTietThuMuaItem> _dsChiTiet = new();
    private List<SanPhamPOSDTO> _dsSanPham = new();
    private decimal _tongTienPhieu;

    public ucThuMua()
    {
        InitializeComponent();
        dg_Thumua.ItemsSource = _dsChiTiet;
    }

    private void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        dtp_NgayMua.SelectedDate = DateTime.Now;
        txt_Maphieu.Text = "(Tự động sinh PTM...)";

        cbo_Thuonglai.ItemsSource = KhoDuLieuChung.DsNhaCungCap;
        if (KhoDuLieuChung.DsNhaCungCap.Count > 0 && cbo_Thuonglai.SelectedIndex < 0)
            cbo_Thuonglai.SelectedIndex = 0;

        _dsSanPham = KhoDuLieuChung.LayDanhSachSanPhamPOS();
        cbo_MaMH.Items.Clear();
        cbo_TenMH.Items.Clear();

        foreach (SanPhamPOSDTO sp in _dsSanPham)
        {
            cbo_MaMH.Items.Add(sp.MaSKU);
            cbo_TenMH.Items.Add(sp.TenSKU);
        }

        if (cbo_MaMH.Items.Count > 0)
            cbo_MaMH.SelectedIndex = 0;

        if (cbo_HinhThucTT.ItemsSource is null)
        {
            cbo_HinhThucTT.ItemsSource = new List<KeyValuePair<string, string>>
            {
                new(PaymentMethods.TienMat, "Tiền mặt"),
                new(PaymentMethods.ChuyenKhoan, "Chuyển khoản"),
                new(PaymentMethods.GhiNo, "Ghi nợ NCC")
            };
            cbo_HinhThucTT.DisplayMemberPath = "Value";
            cbo_HinhThucTT.SelectedValuePath = "Key";
            cbo_HinhThucTT.SelectedIndex = 0;
        }

        if (_dsChiTiet.Count == 0)
        {
            pnl_Chitiet.IsEnabled = false;
            pnl_DanhSach.Visibility = Visibility.Collapsed;
            btn_Lap.IsDefault = true;
            btn_Them.IsDefault = false;
        }
    }

    private void cbo_MaMH_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        int index = cbo_MaMH.SelectedIndex;
        if (index < 0 || index >= _dsSanPham.Count) return;

        if (cbo_TenMH.SelectedIndex != index) cbo_TenMH.SelectedIndex = index;
        decimal giaGoiY = _dsSanPham[index].GiaThuMua > 0m ? _dsSanPham[index].GiaThuMua : _dsSanPham[index].GiaBanSi;
        txt_DonGiaNhap.Text = giaGoiY.ToString("0", CultureInfo.InvariantCulture);
    }

    private void cbo_TenMH_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        int index = cbo_TenMH.SelectedIndex;
        if (index < 0 || index >= _dsSanPham.Count) return;

        if (cbo_MaMH.SelectedIndex != index) cbo_MaMH.SelectedIndex = index;
    }

    private void cbo_HinhThucTT_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        string? httt = cbo_HinhThucTT.SelectedValue as string;
        if (httt == PaymentMethods.GhiNo)
        {
            txt_DaThanhToan.Text = "0";
            txt_DaThanhToan.IsReadOnly = true;
        }
        else
        {
            txt_DaThanhToan.IsReadOnly = false;
            txt_DaThanhToan.Text = _tongTienPhieu.ToString("0", CultureInfo.InvariantCulture);
        }
    }

    private void btn_Lap_Click(object sender, RoutedEventArgs e)
    {
        if (cbo_Thuonglai.SelectedItem is not NhaCungCapDto)
        {
            MessageBox.Show("Vui lòng chọn Nhà cung cấp / Thương lái trước khi lập phiếu!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        pnl_Chitiet.IsEnabled = true;
        pnl_Lapphieu.IsEnabled = false;
        btn_Lap.IsDefault = false;
        btn_Them.IsDefault = true;
        txt_Soluong.Focus();
    }

    private void btn_Them_Click(object sender, RoutedEventArgs e)
    {
        int idx = cbo_MaMH.SelectedIndex;
        if (idx < 0 || idx >= _dsSanPham.Count)
        {
            MessageBox.Show("Vui lòng chọn mặt hàng!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!TinhGiaPOSBLL.TryParseSoLuongKg(txt_Soluong.Text, out decimal soLuong))
        {
            MessageBox.Show("Số lượng (kg) phải là số dương (tối đa 3 chữ số thập phân)!", "Lỗi nhập liệu", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_Soluong.Focus();
            return;
        }

        string cleanGia = new(txt_DonGiaNhap.Text.Where(char.IsDigit).ToArray());
        if (!decimal.TryParse(cleanGia, NumberStyles.Integer, CultureInfo.InvariantCulture, out decimal donGia) || donGia <= 0m)
        {
            MessageBox.Show("Đơn giá thu mua phải lớn hơn 0!", "Lỗi nhập liệu", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_DonGiaNhap.Focus();
            return;
        }

        SanPhamPOSDTO sp = _dsSanPham[idx];
        pnl_DanhSach.Visibility = Visibility.Visible;

        // Tránh trùng MaMH trong cùng phiếu thu mua (SQL Server chặn 50022)
        ChiTietThuMuaItem? daCo = _dsChiTiet.FirstOrDefault(x => x.MaMHId == sp.MaMH);
        if (daCo is not null)
        {
            decimal slMoi = Math.Round(daCo.SoLuongDecimal + soLuong, 3);
            decimal thanhTienMoi = Math.Round(slMoi * donGia, 0, MidpointRounding.AwayFromZero);
            daCo.SoLuongDecimal = slMoi;
            daCo.DonGiaDecimal = donGia;
            daCo.ThanhTienDecimal = thanhTienMoi;
            daCo.Soluong = (double)slMoi;
            daCo.Giabanngay = donGia.ToString("N0");
            daCo.Thanhtien = thanhTienMoi.ToString("N0");
            dg_Thumua.Items.Refresh();
        }
        else
        {
            decimal thanhTien = Math.Round(soLuong * donGia, 0, MidpointRounding.AwayFromZero);
            _dsChiTiet.Add(new ChiTietThuMuaItem
            {
                STT = _dsChiTiet.Count + 1,
                MaMHId = sp.MaMH,
                MaMH = sp.MaSKU,
                TenMH = sp.TenSKU,
                SoLuongDecimal = soLuong,
                DonGiaDecimal = donGia,
                ThanhTienDecimal = thanhTien,
                Soluong = (double)soLuong,
                Giabanngay = donGia.ToString("N0"),
                Thanhtien = thanhTien.ToString("N0")
            });
        }

        CapNhatTongTien();
        txt_Soluong.Clear();
        cbo_MaMH.Focus();
    }

    private void CapNhatTongTien()
    {
        _tongTienPhieu = _dsChiTiet.Sum(x => x.ThanhTienDecimal);
        lbl_TongTienPhieu.Text = $"Tổng tiền phiếu: {_tongTienPhieu:N0} đ";

        string? httt = cbo_HinhThucTT.SelectedValue as string;
        txt_DaThanhToan.Text = httt == PaymentMethods.GhiNo
            ? "0"
            : _tongTienPhieu.ToString("0", CultureInfo.InvariantCulture);
    }

    private async void btn_Hoanthanhphieu_Click(object sender, RoutedEventArgs e)
    {
        if (_dsChiTiet.Count == 0)
        {
            MessageBox.Show("Phiếu thu mua chưa có mặt hàng nào để hoàn thành!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (cbo_Thuonglai.SelectedItem is not NhaCungCapDto ncc)
        {
            MessageBox.Show("Vui lòng chọn nhà cung cấp!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string httt = cbo_HinhThucTT.SelectedValue as string ?? PaymentMethods.TienMat;
        string cleanDaTT = new(txt_DaThanhToan.Text.Where(char.IsDigit).ToArray());
        decimal daThanhToan = string.IsNullOrEmpty(cleanDaTT)
            ? 0m
            : decimal.Parse(cleanDaTT, CultureInfo.InvariantCulture);

        if (MessageBox.Show(
                $"Xác nhận lưu phiếu thu mua của [{ncc.TenNCC}]?\nTổng giá trị: {_tongTienPhieu:N0} đ\nThanh toán ngay: {daThanhToan:N0} đ ({httt})",
                "Xác nhận hoàn thành phiếu",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        btn_Hoanthanhphieu.IsEnabled = false;
        try
        {
            CreatePhieuThuMuaRequest req = new(
                MaNCC: ncc.MaNCC,
                DaThanhToan: daThanhToan,
                HinhThucTT: httt,
                GhiChu: string.IsNullOrWhiteSpace(txt_GhiChuThuMua.Text) ? null : txt_GhiChuThuMua.Text.Trim(),
                ChiTiet: _dsChiTiet.Select(x => new PhieuThuMuaItemRequest(x.MaMHId, x.SoLuongDecimal, x.DonGiaDecimal)).ToList());

            CreatedVoucherResponse res = await ApiClient.Instance.CreateProcurementAsync(req);
            await KhoDuLieuChung.NapTuApiAsync();

            MessageBox.Show(
                $"Đã lưu phiếu thu mua thành công!\nSố phiếu: {res.SoChungTu}\nTồn kho & giá vốn bình quân đã được cập nhật.",
                "Thành công",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            txt_Maphieu.Text = "(Tự động sinh PTM...)";
            txt_GhiChuThuMua.Clear();
            txt_Soluong.Clear();
            _dsChiTiet.Clear();
            _tongTienPhieu = 0m;
            lbl_TongTienPhieu.Text = "Tổng tiền phiếu: 0 đ";
            txt_DaThanhToan.Text = "0";
            pnl_DanhSach.Visibility = Visibility.Collapsed;

            pnl_Lapphieu.IsEnabled = true;
            pnl_Chitiet.IsEnabled = false;
            btn_Them.IsDefault = false;
            btn_Lap.IsDefault = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lập phiếu thu mua", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_Hoanthanhphieu.IsEnabled = true;
        }
    }
}

public class ChiTietThuMuaItem
{
    public int STT { get; set; }
    public int MaMHId { get; set; }
    public string MaMH { get; set; } = string.Empty;
    public string TenMH { get; set; } = string.Empty;
    public decimal SoLuongDecimal { get; set; }
    public decimal DonGiaDecimal { get; set; }
    public decimal ThanhTienDecimal { get; set; }
    public double Soluong { get; set; }
    public string Giabanngay { get; set; } = string.Empty;
    public string Thanhtien { get; set; } = string.Empty;
}
