using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views.Popups;

public partial class frmChiTietCongNoNcc : Window
{
    private readonly NhaCungCapDto _ncc;

    public frmChiTietCongNoNcc(NhaCungCapDto ncc)
    {
        InitializeComponent();
        _ncc = ncc;

        bool coNganHang = !string.IsNullOrWhiteSpace(ncc.NganHang);
        bool coStk = !string.IsNullOrWhiteSpace(ncc.SoTaiKhoan);

        Title = $"Chi tiết công nợ NCC — {ncc.TenNCC}";
        lbl_TenNcc.Text = ncc.TenNCC;
        lbl_ThongTinNcc.Text = !coNganHang && !coStk
            ? (string.IsNullOrWhiteSpace(ncc.SoDienThoai) ? "Chưa cập nhật SĐT / STK" : $"SĐT: {ncc.SoDienThoai}")
            : $"Ngân hàng: {ncc.NganHang} • STK: {ncc.SoTaiKhoan}".Trim(' ', '•');
        lbl_DuNoHienTai.Text = $"{ncc.DuNoPhaiTra:N0} VNĐ";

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
        lbl_TrangThaiTai.Text = "Đang tải danh sách đơn nhập hàng và lịch sử trả nợ...";
        try
        {
            Task<List<PhieuThuMuaSummaryDto>> taskProc = ApiClient.Instance.GetProcurementsAsync();
            Task<List<PhieuChiDto>> taskPayments = ApiClient.Instance.GetPaymentsAsync(maNCC: _ncc.MaNCC);
            await Task.WhenAll(taskProc, taskPayments);

            List<DonNhapNccRow> dsDonNhapNo = taskProc.Result
                .Where(x => x.MaNCC == _ncc.MaNCC && x.TrangThai == 1 && x.ConNo > 0m)
                .OrderByDescending(x => x.NgayNhap)
                .ThenByDescending(x => x.MaPTM)
                .Select(x => new DonNhapNccRow(x))
                .ToList();

            List<PhieuChiNccRow> dsPhieuChiNo = taskPayments.Result
                .Where(x => !x.MaPTM.HasValue)
                .OrderByDescending(x => x.NgayChi)
                .ThenByDescending(x => x.MaPC)
                .Select(x => new PhieuChiNccRow(x))
                .ToList();

            decimal tongTienNo = dsDonNhapNo.Sum(x => x.ConNo);
            decimal tongDaTra = dsPhieuChiNo.Where(x => x.TrangThai == 1).Sum(x => x.SoTien);

            lbl_TongTienNo.Text = $"{tongTienNo:N0} VNĐ";
            lbl_TongDaTra.Text = $"{tongDaTra:N0} VNĐ";
            lbl_DuNoHienTai.Text = $"{_ncc.DuNoPhaiTra:N0} VNĐ";

            tab_DonNhap.Header = $"Đơn nhập hàng ({dsDonNhapNo.Count})";
            tab_PhieuChi.Header = $"Lịch sử ({dsPhieuChiNo.Count})";

            dg_DonNhapNcc.ItemsSource = dsDonNhapNo;
            bd_TrongDonNhap.Visibility = dsDonNhapNo.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            dg_PhieuChiNcc.ItemsSource = dsPhieuChiNo;
            bd_TrongPhieuChi.Visibility = dsPhieuChiNo.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            lbl_TrangThaiTai.Text = $"Có {dsDonNhapNo.Count} đơn nhập hàng phát sinh nợ và {dsPhieuChiNo.Count} lượt trả nợ.";
        }
        catch (Exception ex)
        {
            lbl_TrangThaiTai.Text = $"Lỗi tải dữ liệu: {ex.Message}";
            MessageBox.Show(ex.Message, "Không tải được chi tiết công nợ NCC", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void dg_DonNhapNcc_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (dg_DonNhapNcc.SelectedItem is not DonNhapNccRow row) return;
        try
        {
            PhieuThuMuaDetailDto detail = await ApiClient.Instance.GetProcurementDetailAsync(row.MaPTM);
            frmXemTruocPhieuThuMua popup = new(detail) { Owner = this };
            popup.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không mở được phiếu thu mua", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void btn_Dong_Click(object sender, RoutedEventArgs e) => Close();

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static readonly SolidColorBrush TtOkBg = Freeze(220, 252, 231);
    private static readonly SolidColorBrush TtOkFg = Freeze(21, 128, 61);
    private static readonly SolidColorBrush TtCancelBg = Freeze(254, 226, 226);
    private static readonly SolidColorBrush TtCancelFg = Freeze(185, 28, 28);

    private sealed class DonNhapNccRow
    {
        public long MaPTM { get; }
        public string SoPhieu { get; }
        public DateTime NgayNhap { get; }
        public decimal TongTien { get; }
        public decimal ConNo { get; }

        public string NgayNhapHienThi => NgayNhap.ToString("dd/MM/yyyy HH:mm");
        public string TongTienHienThi => $"{TongTien:N0} VNĐ";
        public string ConNoHienThi => $"{ConNo:N0} VNĐ";
        public string TrangThaiHienThi => "Hoàn tất";
        public Brush TrangThaiBg => TtOkBg;
        public Brush TrangThaiFg => TtOkFg;

        public DonNhapNccRow(PhieuThuMuaSummaryDto dto)
        {
            MaPTM = dto.MaPTM;
            SoPhieu = dto.SoPhieu;
            NgayNhap = dto.NgayNhap;
            TongTien = dto.TongTien;
            ConNo = dto.ConNo;
        }
    }

    private sealed class PhieuChiNccRow
    {
        public string SoPhieuChi { get; }
        public DateTime NgayChi { get; }
        public decimal SoTien { get; }
        public string HinhThucTT { get; }
        public byte TrangThai { get; }
        public string GhiChu { get; }

        public string NgayChiHienThi => NgayChi.ToString("dd/MM/yyyy HH:mm");
        public string SoTienHienThi => $"{SoTien:N0} VNĐ";
        public string HinhThucHienThi => HinhThucTT switch
        {
            "TienMat" => "Tiền mặt",
            "VietQR" => "Chuyển khoản",
            "ChuyenKhoan" => "Chuyển khoản",
            _ => HinhThucTT
        };
        public string TrangThaiHienThi => TrangThai == 1 ? "Hiệu lực" : "Đã hủy";
        public Brush TrangThaiBg => TrangThai == 1 ? TtOkBg : TtCancelBg;
        public Brush TrangThaiFg => TrangThai == 1 ? TtOkFg : TtCancelFg;

        public PhieuChiNccRow(PhieuChiDto dto)
        {
            SoPhieuChi = dto.SoPhieuChi;
            NgayChi = dto.NgayChi;
            SoTien = dto.SoTien;
            HinhThucTT = dto.HinhThucTT;
            TrangThai = dto.TrangThai;
            GhiChu = dto.GhiChu ?? string.Empty;
        }
    }
}
