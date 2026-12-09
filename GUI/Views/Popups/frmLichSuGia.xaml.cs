using System.Windows;
using System.Windows.Input;
using GUI.DTO;

namespace GUI.Views.Popups;

public partial class frmLichSuGia : Window
{
    public frmLichSuGia(MatHangDTO matHang, IEnumerable<LichSuGiaDTO> dsLichSu)
    {
        InitializeComponent();

        List<LichSuGiaDTO> lichSuSku = dsLichSu
            .Where(x => string.Equals(x.MaSKU, matHang.MaSKU, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.NgayCapNhat)
            .ToList();

        lbl_TieuDeSKU.Text = $"{matHang.TenMH} ({matHang.MaSKU})";
        lbl_ThongTinGiaHienTai.Text =
            $"Giá hiện tại — Nhập: {matHang.GiaNhapHienThi}  •  Bán lẻ: {matHang.GiaBanLeHienThi}  •  Bán sỉ: {matHang.GiaBanSiHienThi}";
        lbl_TongLanCapNhat.Text = $"{lichSuSku.Count} lần điều chỉnh";

        dg_LichSuGia.ItemsSource = lichSuSku;
        lbl_KhongCoLichSu.Visibility = lichSuSku.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
        };
    }

    private void btn_Dong_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
