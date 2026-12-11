using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views.Popups;

public partial class frmThemDoiTac : Window
{
    private readonly bool _laNhaCungCap;

    public int? MaDoiTacMoi { get; private set; }

    public frmThemDoiTac(bool laNhaCungCap)
    {
        InitializeComponent();
        _laNhaCungCap = laNhaCungCap;

        KhoiTaoGiaoDienTheoLoai();
        Loaded += (_, _) => txt_TenDoiTac.Focus();
        PreviewKeyDown += FrmThemDoiTac_PreviewKeyDown;
    }

    private void KhoiTaoGiaoDienTheoLoai()
    {
        cbo_LoaiDoiTac.Items.Clear();

        if (_laNhaCungCap)
        {
            Title = "Thêm Nhà cung cấp mới";
            lbl_TieuDe.Text = "Thêm Nhà cung cấp mới";
            lbl_MoTa.Text = "Nhập thông tin Thương lái hoặc Hộ nuôi để lưu vào danh mục Nhà cung cấp.";
            lbl_TenDoiTac.Text = "Tên nhà cung cấp / Chủ vựa / Hộ nuôi *";
            lbl_LoaiDoiTac.Text = "Loại nhà cung cấp *";
            lbl_DiaChi.Text = "Địa chỉ / Vùng nuôi / Bến cảng";
            chk_TrangThai.Content = "Đang hoạt động (cho phép lập phiếu thu mua)";
            btn_LuuDoiTac.Content = "Lưu nhà cung cấp";

            bd_GhiChuQuyen.Visibility = Visibility.Collapsed;
            pnl_NganHang.Visibility = Visibility.Visible;

            cbo_LoaiDoiTac.Items.Add(new ComboBoxItem { Content = "Thương lái", Tag = "ThuongLai", IsSelected = true });
            cbo_LoaiDoiTac.Items.Add(new ComboBoxItem { Content = "Hộ nuôi", Tag = "HoNuoi" });
            cbo_LoaiDoiTac.IsEnabled = true;
            return;
        }

        Title = "Thêm Khách hàng mới";
        lbl_TieuDe.Text = "Thêm Khách hàng mới";
        lbl_MoTa.Text = "Nhập thông tin khách hàng mới để theo dõi công nợ và giao dịch bán hàng.";
        lbl_TenDoiTac.Text = "Tên khách hàng *";
        lbl_LoaiDoiTac.Text = "Nhóm khách hàng *";
        lbl_DiaChi.Text = "Địa chỉ giao hàng / Liên hệ";
        chk_TrangThai.Content = "Đang hoạt động (cho phép lập hóa đơn / giao dịch)";
        btn_LuuDoiTac.Content = "Lưu khách hàng";
        pnl_NganHang.Visibility = Visibility.Collapsed;

        cbo_LoaiDoiTac.Items.Add(new ComboBoxItem { Content = "Đại lý", Tag = CustomerTypes.DaiLy });
        cbo_LoaiDoiTac.Items.Add(new ComboBoxItem { Content = "Nhà hàng", Tag = CustomerTypes.NhaHang });
        cbo_LoaiDoiTac.Items.Add(new ComboBoxItem { Content = "Khách lẻ", Tag = CustomerTypes.KhachLe });

        if (SessionContext.IsOwner)
        {
            bd_GhiChuQuyen.Visibility = Visibility.Collapsed;
            cbo_LoaiDoiTac.IsEnabled = true;
            ChonComboBoxTag(CustomerTypes.DaiLy);
        }
        else
        {
            bd_GhiChuQuyen.Visibility = Visibility.Visible;
            ChonComboBoxTag(CustomerTypes.KhachLe);
            cbo_LoaiDoiTac.IsEnabled = false;
        }
    }

    private void ChonComboBoxTag(string tag)
    {
        foreach (object item in cbo_LoaiDoiTac.Items)
        {
            if (item is ComboBoxItem cbi && string.Equals(cbi.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                cbo_LoaiDoiTac.SelectedItem = cbi;
                return;
            }
        }
    }

    private void FrmThemDoiTac_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && cbo_LoaiDoiTac.IsDropDownOpen)
        {
            cbo_LoaiDoiTac.IsDropDownOpen = false;
            e.Handled = true;
        }
    }

    private void ChiNhapSo_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!e.Text.All(char.IsDigit))
        {
            e.Handled = true;
        }
    }

    private async void btn_LuuDoiTac_Click(object sender, RoutedEventArgs e)
    {
        string ten = (txt_TenDoiTac.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(ten))
        {
            MessageBox.Show(
                _laNhaCungCap ? "Vui lòng nhập Tên nhà cung cấp." : "Vui lòng nhập Tên khách hàng.",
                "Thiếu thông tin",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            txt_TenDoiTac.Focus();
            return;
        }

        string? sdt = string.IsNullOrWhiteSpace(txt_SoDienThoai.Text) ? null : txt_SoDienThoai.Text.Trim();
        if (sdt is not null && (sdt.Length < 9 || sdt.Length > 15 || !sdt.All(char.IsDigit)))
        {
            MessageBox.Show(
                "Số điện thoại không hợp lệ (chỉ gồm 9–15 chữ số).",
                "Dữ liệu không hợp lệ",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            txt_SoDienThoai.Focus();
            return;
        }

        string? diaChi = string.IsNullOrWhiteSpace(txt_DiaChi.Text) ? null : txt_DiaChi.Text.Trim();
        bool trangThai = chk_TrangThai.IsChecked == true;

        btn_LuuDoiTac.IsEnabled = false;
        try
        {
            if (_laNhaCungCap)
            {
                string loaiNcc = (cbo_LoaiDoiTac.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ThuongLai";
                string? stk = string.IsNullOrWhiteSpace(txt_SoTaiKhoan.Text) ? null : txt_SoTaiKhoan.Text.Trim();
                string? nganHang = string.IsNullOrWhiteSpace(txt_NganHang.Text) ? null : txt_NganHang.Text.Trim();

                CreatedIdResponse res = await ApiClient.Instance.SaveSupplierAsync(
                    new SaveNhaCungCapRequest(null, ten, loaiNcc, sdt, diaChi, stk, nganHang, trangThai));

                MaDoiTacMoi = res.Id;
                MessageBox.Show(
                    $"Đã thêm nhà cung cấp \"{ten}\" (Mã NCC-{res.Id:D3}) vào SQL Server.",
                    "Thêm mới thành công",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                string loaiKh = SessionContext.IsOwner
                    ? ((cbo_LoaiDoiTac.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? CustomerTypes.KhachLe)
                    : CustomerTypes.KhachLe;

                CreatedIdResponse res = await ApiClient.Instance.SaveCustomerAsync(
                    new SaveKhachHangRequest(null, ten, loaiKh, sdt, diaChi, trangThai));

                MaDoiTacMoi = res.Id;
                MessageBox.Show(
                    $"Đã thêm khách hàng \"{ten}\" (Mã KH-{res.Id:D3}) vào SQL Server.",
                    "Thêm mới thành công",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }

            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                ex.Message,
                _laNhaCungCap ? "Không thể lưu nhà cung cấp" : "Không thể lưu khách hàng",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            btn_LuuDoiTac.IsEnabled = true;
        }
    }

    private void btn_HuyBo_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
