using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GUI.BLL;
using GUI.DTO;

namespace GUI.Views;

public partial class ucTongQuan : UserControl
{
    private int _phienBanDaNap = -1;

    public ucTongQuan()
    {
        InitializeComponent();
        Loaded += ucTongQuan_Loaded;
        Unloaded += ucTongQuan_Unloaded;
        NapDuLieuDieuHanh();
    }

    private void ucTongQuan_Loaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
        KhoDuLieuChung.DuLieuThayDoi += KhoDuLieuChung_DuLieuThayDoi;

        if (_phienBanDaNap != KhoDuLieuChung.PhienBanDuLieu)
        {
            NapDuLieuDieuHanh();
        }
    }

    private void ucTongQuan_Unloaded(object sender, RoutedEventArgs e)
    {
        KhoDuLieuChung.DuLieuThayDoi -= KhoDuLieuChung_DuLieuThayDoi;
    }

    private void KhoDuLieuChung_DuLieuThayDoi()
    {
        NapDuLieuDieuHanh();
    }

    private void NapDuLieuDieuHanh()
    {
        List<CanhBaoTonKhoDTO> canhBaoTon = KhoDuLieuChung.LayDanhSachCanhBaoTonKho();
        List<ChoDuyetHoanHangDTO> choDuyetHoan = KhoDuLieuChung.LayDanhSachChoDuyetHoanHang();

        dg_CanhBaoTonKho.ItemsSource = canhBaoTon;
        dg_ChoDuyetHoanHang.ItemsSource = choDuyetHoan;
        ic_DoanhThuNhom.ItemsSource = KhoDuLieuChung.LayThongKeDoanhThuTheoNhom();

        lbl_DoanhThuHomNay.Text = $"{KhoDuLieuChung.DoanhThuHomNay:N0} đ";
        lbl_ChiTietDonHomNay.Text = $"{KhoDuLieuChung.SoDonBanLeHomNay} đơn bán lẻ • {KhoDuLieuChung.SoDonBanSiHomNay} đơn sỉ";
        lbl_DonSiDangGiao.Text = $"{KhoDuLieuChung.SoDonSiDangGiao} phiếu";

        lbl_BadgeTonKho.Text = canhBaoTon.Count.ToString();
        lbl_BadgeHoanHang.Text = choDuyetHoan.Count.ToString();
        lbl_SoCanhBaoTon.Text = $"{canhBaoTon.Count} mặt hàng";
        lbl_SoChoDuyetHoan.Text = $"{choDuyetHoan.Count} hóa đơn";

        _phienBanDaNap = KhoDuLieuChung.PhienBanDuLieu;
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
            KhoDuLieuChung.DuyetHoanHang(don, popup.MaHuongXuLy);

            string ghiChuTon = popup.MaHuongXuLy == 1
                ? $"\nĐã cộng lại +{don.SoLuongHoanHienThi} vào tồn kho bể."
                : string.Empty;

            MessageBox.Show(
                $"Đã duyệt hoàn hàng cho {don.MaHoaDon}.\nHướng xử lý: {popup.HuongXuLyDaChon}{ghiChuTon}",
                "Hoàn tất thẩm định",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }
}
