using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GUI.BLL;
using GUI.DTO;

namespace GUI.Views;

public partial class ucTongQuan : UserControl
{
    public event Action<int>? CanhBaoTongHopChanged;

    private readonly List<SanPhamPOSDTO> _dsSanPham;
    private readonly List<ChoDuyetHoanHangDTO> _dsHoanHang;

    public int TongSoCanhBao { get; private set; }

    public ucTongQuan()
    {
        InitializeComponent();

        _dsSanPham = TinhGiaPOSBLL.LayDanhSachSanPhamChung();
        _dsHoanHang = TinhGiaPOSBLL.TaoDuLieuMauHoanHang();

        TinhGiaPOSBLL.TonKhoChanged += NapDuLieuDieuHanh;

        NapDuLieuDieuHanh();
    }

    private void NapDuLieuDieuHanh()
    {
        List<CanhBaoTonKhoDTO> canhBaoTon = TinhGiaPOSBLL.LocCanhBaoTonKho(_dsSanPham);
        List<ChoDuyetHoanHangDTO> choDuyetHoan = TinhGiaPOSBLL.LocChoDuyetHoanHang(_dsHoanHang);

        dg_CanhBaoTonKho.ItemsSource = canhBaoTon;
        dg_ChoDuyetHoanHang.ItemsSource = choDuyetHoan;

        lbl_BadgeTonKho.Text = canhBaoTon.Count.ToString();
        lbl_BadgeHoanHang.Text = choDuyetHoan.Count.ToString();
        lbl_SoCanhBaoTon.Text = $"{canhBaoTon.Count} mặt hàng";
        lbl_SoChoDuyetHoan.Text = $"{choDuyetHoan.Count} hóa đơn";

        TongSoCanhBao = canhBaoTon.Count + choDuyetHoan.Count;
        CanhBaoTongHopChanged?.Invoke(TongSoCanhBao);
    }

    private void dg_ChoDuyetHoanHang_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (dg_ChoDuyetHoanHang.SelectedItem is ChoDuyetHoanHangDTO don)
        {
            MoPopupThamDinh(don);
        }
    }

    private void btn_MoThamDinh_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ChoDuyetHoanHangDTO don })
        {
            MoPopupThamDinh(don);
        }
    }

    private void MoPopupThamDinh(ChoDuyetHoanHangDTO don)
    {
        winThamDinhHoanHang popup = new(don)
        {
            Owner = Window.GetWindow(this)
        };

        if (popup.ShowDialog() == true)
        {
            // Chuyển khỏi trạng thái Chờ duyệt hoàn hàng (TrangThai = 2) sau khi chủ sở hữu thẩm định.
            don.TrangThai = 3;
            NapDuLieuDieuHanh();

            MessageBox.Show(
                $"Đã duyệt hoàn hàng cho {don.MaHoaDon}.\nHướng xử lý: {popup.HuongXuLyDaChon}",
                "Hoàn tất thẩm định",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }
}
