using System.Windows;

namespace GUI.Views.Popups;

public partial class winXemQuyenVaiTro : Window
{
    public winXemQuyenVaiTro()
    {
        InitializeComponent();
        dg_QuyenVaiTro.ItemsSource = new List<QuyenVaiTroItem>
        {
            new("Bán hàng (POS)", "Lập hóa đơn bán lẻ, xuất giao đơn sỉ, in hóa đơn & mã QR", "Toàn quyền", "Được phép"),
            new("Thu mua", "Lập phiếu thu mua nhập bể, thanh toán thương lái", "Toàn quyền", "Được phép"),
            new("Hàng hóa & Giá", "Xem danh mục tồn kho, giá bán sỉ / lẻ", "Toàn quyền", "Chỉ xem"),
            new("Hàng hóa & Giá", "Xem giá vốn bình quân, cập nhật bảng giá, điều chỉnh bể", "Toàn quyền", "Không"),
            new("Đơn hàng", "Nghiệm thu đơn sỉ đang giao", "Toàn quyền", "Được phép"),
            new("Đơn hàng", "Duyệt hoàn hàng, từ chối nghiệm thu, hủy hóa đơn", "Toàn quyền", "Không"),
            new("Công nợ & Sổ quỹ", "Lập phiếu thu nợ khách hàng, phiếu chi trả nhà cung cấp", "Toàn quyền", "Được phép"),
            new("Công nợ & Sổ quỹ", "Xác nhận sao kê chuyển khoản, hủy phiếu thu/chi", "Toàn quyền", "Không"),
            new("Báo cáo", "Xem lợi nhuận gộp, P&L ngày, kiểm toán số dư", "Toàn quyền", "Không"),
            new("Quản trị hệ thống", "Quản lý tài khoản, sao lưu/phục hồi, cấu hình, nhật ký", "Toàn quyền", "Không")
        };
    }

    private void btn_Dong_Click(object sender, RoutedEventArgs e) => Close();
}
