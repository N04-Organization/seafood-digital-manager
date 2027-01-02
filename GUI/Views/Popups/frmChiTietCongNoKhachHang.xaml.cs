using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views.Popups;

public partial class frmChiTietCongNoKhachHang : Window
{
    private readonly KhachHangDto _khachHang;

    public frmChiTietCongNoKhachHang(KhachHangDto khachHang)
    {
        InitializeComponent();
        _khachHang = khachHang;

        string nhom = khachHang.LoaiKhachHang switch
        {
            CustomerTypes.DaiLy => "Đại lý",
            CustomerTypes.NhaHang => "Nhà hàng",
            _ => "Khách lẻ"
        };
        string sdt = string.IsNullOrWhiteSpace(khachHang.SoDienThoai) ? "Chưa có SĐT" : khachHang.SoDienThoai;

        Title = $"Chi tiết công nợ — {khachHang.TenKH}";
        lbl_TenKhach.Text = khachHang.TenKH;
        lbl_ThongTinKhach.Text = $"{nhom} • SĐT: {sdt}";
        lbl_DuNoHienTai.Text = $"{khachHang.DuNoPhaiThu:N0} VNĐ";

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
        };
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        lbl_TrangThaiTai.Text = "Đang tải danh sách hóa đơn nợ và lịch sử trả nợ...";
        try
        {
            Task<List<HoaDonSummaryDto>> taskOrders = ApiClient.Instance.GetOrdersAsync(maKH: _khachHang.MaKH);
            Task<List<PhieuThuDto>> taskReceipts = ApiClient.Instance.GetReceiptsAsync(maKH: _khachHang.MaKH);
            await Task.WhenAll(taskOrders, taskReceipts);

            List<HoaDonKhachRow> dsHoaDonNo = taskOrders.Result
                .Where(x => x.TrangThai == 3 && x.ConNo > 0m)
                .OrderByDescending(x => x.NgayLap)
                .ThenByDescending(x => x.MaHD)
                .Select(x => new HoaDonKhachRow(x))
                .ToList();

            List<PhieuThuKhachRow> dsPhieuThuNo = taskReceipts.Result
                .Where(x => !x.MaHD.HasValue)
                .OrderByDescending(x => x.NgayThu)
                .ThenByDescending(x => x.MaPT)
                .Select(x => new PhieuThuKhachRow(x))
                .ToList();

            decimal tongTienNo = dsHoaDonNo.Sum(x => x.ConNo);
            decimal tongDaThu = dsPhieuThuNo.Where(x => x.TrangThai == 1).Sum(x => x.SoTien);

            lbl_TongTienNo.Text = $"{tongTienNo:N0} VNĐ";
            lbl_TongDaThu.Text = $"{tongDaThu:N0} VNĐ";
            lbl_DuNoHienTai.Text = $"{_khachHang.DuNoPhaiThu:N0} VNĐ";

            tab_HoaDon.Header = $"Hóa đơn ({dsHoaDonNo.Count})";
            tab_PhieuThu.Header = $"Lịch sử ({dsPhieuThuNo.Count})";

            dg_HoaDonKhach.ItemsSource = dsHoaDonNo;
            bd_TrongHoaDon.Visibility = dsHoaDonNo.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            dg_PhieuThuKhach.ItemsSource = dsPhieuThuNo;
            bd_TrongPhieuThu.Visibility = dsPhieuThuNo.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            lbl_TrangThaiTai.Text = $"Có {dsHoaDonNo.Count} hóa đơn phát sinh nợ và {dsPhieuThuNo.Count} lượt trả nợ.";
        }
        catch (Exception ex)
        {
            lbl_TrangThaiTai.Text = $"Lỗi tải dữ liệu: {ex.Message}";
            MessageBox.Show(ex.Message, "Không tải được chi tiết công nợ", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void dg_HoaDonKhach_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (dg_HoaDonKhach.SelectedItem is not HoaDonKhachRow row) return;
        try
        {
            HoaDonDetailDto detail = await ApiClient.Instance.GetOrderDetailAsync(row.MaHD);
            frmXemTruocHoaDon popup = new(detail) { Owner = this };
            popup.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không mở được hóa đơn", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void btn_Dong_Click(object sender, RoutedEventArgs e) => Close();

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static readonly SolidColorBrush Tt3Bg = Freeze(220, 252, 231);
    private static readonly SolidColorBrush Tt3Fg = Freeze(21, 128, 61);
    private static readonly SolidColorBrush Tt4Bg = Freeze(254, 226, 226);
    private static readonly SolidColorBrush Tt4Fg = Freeze(185, 28, 28);

    private sealed class HoaDonKhachRow
    {
        public long MaHD { get; }
        public string SoHoaDon { get; }
        public DateTime NgayLap { get; }
        public decimal TongTien { get; }
        public decimal ConNo { get; }

        public string NgayLapHienThi => NgayLap.ToString("dd/MM/yyyy HH:mm");
        public string TongTienHienThi => $"{TongTien:N0} VNĐ";
        public string ConNoHienThi => $"{ConNo:N0} VNĐ";
        public string TrangThaiHienThi => "Hoàn tất";
        public Brush TrangThaiBg => Tt3Bg;
        public Brush TrangThaiFg => Tt3Fg;

        public HoaDonKhachRow(HoaDonSummaryDto dto)
        {
            MaHD = dto.MaHD;
            SoHoaDon = dto.SoHoaDon;
            NgayLap = dto.NgayLap;
            TongTien = dto.TongTien;
            ConNo = dto.ConNo;
        }
    }

    private sealed class PhieuThuKhachRow
    {
        public string SoPhieuThu { get; }
        public DateTime NgayThu { get; }
        public decimal SoTien { get; }
        public string HinhThucTT { get; }
        public byte TrangThai { get; }
        public string GhiChu { get; }

        public string NgayThuHienThi => NgayThu.ToString("dd/MM/yyyy HH:mm");
        public string SoTienHienThi => $"{SoTien:N0} VNĐ";
        public string HinhThucHienThi => HinhThucTT switch
        {
            "TienMat" => "Tiền mặt",
            "VietQR" => "Chuyển khoản",
            "ChuyenKhoan" => "Chuyển khoản",
            _ => HinhThucTT
        };
        public string TrangThaiHienThi => TrangThai == 1 ? "Hiệu lực" : "Đã hủy";
        public Brush TrangThaiBg => TrangThai == 1 ? Tt3Bg : Tt4Bg;
        public Brush TrangThaiFg => TrangThai == 1 ? Tt3Fg : Tt4Fg;

        public PhieuThuKhachRow(PhieuThuDto dto)
        {
            SoPhieuThu = dto.SoPhieuThu;
            NgayThu = dto.NgayThu;
            SoTien = dto.SoTien;
            HinhThucTT = dto.HinhThucTT;
            TrangThai = dto.TrangThai;
            GhiChu = dto.GhiChu ?? string.Empty;
        }
    }
}
