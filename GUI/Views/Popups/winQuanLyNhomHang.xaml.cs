using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GUI.BLL;
using GUI.DTO;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views.Popups;

public partial class winQuanLyNhomHang : Window
{
    public bool DaThayDoi { get; private set; }

    public winQuanLyNhomHang()
    {
        InitializeComponent();
        NapDanhSach();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = DaThayDoi;
                e.Handled = true;
            }
        };
    }

    private void NapDanhSach()
    {
        dg_NhomHang.ItemsSource = null;
        dg_NhomHang.ItemsSource = KhoDuLieuChung.DsNhomHang.ToList();
    }

    private void dg_NhomHang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_NhomHang.SelectedItem is NhomHangDTO nhom)
        {
            txt_TenNhom.Text = nhom.TenNhom;
            txt_NguongKg.Text = nhom.NguongKgGiaSi?.ToString("0.###", CultureInfo.InvariantCulture) ?? string.Empty;
            txt_PhanTramGiamGia.Text = nhom.PhanTramGiamGia > 0m
                ? nhom.PhanTramGiamGia.ToString("0.##", CultureInfo.InvariantCulture)
                : string.Empty;
        }
    }

    private static bool TryParseNguongSi(string? input, out decimal? nguongSi)
    {
        nguongSi = null;
        if (string.IsNullOrWhiteSpace(input)) return true;

        string clean = input.Trim().Replace(',', '.');
        if (decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal val) && val > 0m)
        {
            nguongSi = val;
            return true;
        }
        return false;
    }

    private static bool TryParsePhanTramGiam(string? input, out decimal phanTram)
    {
        phanTram = 0m;
        if (string.IsNullOrWhiteSpace(input)) return true;

        string clean = input.Trim().Replace(',', '.').Replace("%", string.Empty);
        if (decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal val)
            && val >= 0m && val <= 100m)
        {
            phanTram = Math.Round(val, 2, MidpointRounding.AwayFromZero);
            return true;
        }
        return false;
    }

    private async void btn_ThemMoi_Click(object sender, RoutedEventArgs e)
    {
        string ten = txt_TenNhom.Text.Trim();
        if (string.IsNullOrEmpty(ten))
        {
            MessageBox.Show("Vui lòng nhập Tên nhóm hàng.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_TenNhom.Focus();
            return;
        }

        if (!TryParseNguongSi(txt_NguongKg.Text, out decimal? nguongSi))
        {
            MessageBox.Show("Ngưỡng kg giá sỉ phải là số dương (hoặc để trống).", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_NguongKg.Focus();
            return;
        }

        if (!TryParsePhanTramGiam(txt_PhanTramGiamGia.Text, out decimal phanTramGiam))
        {
            MessageBox.Show("Phần trăm giảm giá phải từ 0 đến 100 (hoặc để trống).", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_PhanTramGiamGia.Focus();
            return;
        }

        btn_ThemMoi.IsEnabled = false;
        try
        {
            await ApiClient.Instance.SaveCategoryAsync(new SaveNhomHangRequest(null, ten, nguongSi, null, true, phanTramGiam));
            await KhoDuLieuChung.NapTuApiAsync();
            DaThayDoi = true;
            txt_TenNhom.Clear();
            txt_NguongKg.Clear();
            txt_PhanTramGiamGia.Clear();
            NapDanhSach();
            lbl_TrangThai.Text = $"Đã thêm nhóm hàng '{ten}'.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể thêm nhóm hàng", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_ThemMoi.IsEnabled = true;
        }
    }

    private async void btn_CapNhat_Click(object sender, RoutedEventArgs e)
    {
        if (dg_NhomHang.SelectedItem is not NhomHangDTO nhomChon)
        {
            MessageBox.Show("Vui lòng chọn một nhóm hàng trong danh sách để cập nhật.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string ten = txt_TenNhom.Text.Trim();
        if (string.IsNullOrEmpty(ten))
        {
            MessageBox.Show("Tên nhóm hàng không được để trống.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_TenNhom.Focus();
            return;
        }

        if (!TryParseNguongSi(txt_NguongKg.Text, out decimal? nguongSi))
        {
            MessageBox.Show("Ngưỡng kg giá sỉ phải là số dương (hoặc để trống).", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_NguongKg.Focus();
            return;
        }

        if (!TryParsePhanTramGiam(txt_PhanTramGiamGia.Text, out decimal phanTramGiam))
        {
            MessageBox.Show("Phần trăm giảm giá phải từ 0 đến 100 (hoặc để trống).", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_PhanTramGiamGia.Focus();
            return;
        }

        btn_CapNhat.IsEnabled = false;
        try
        {
            await ApiClient.Instance.SaveCategoryAsync(new SaveNhomHangRequest(nhomChon.MaNhomId, ten, nguongSi, nhomChon.MoTa, true, phanTramGiam));
            await KhoDuLieuChung.NapTuApiAsync();
            DaThayDoi = true;
            NapDanhSach();
            lbl_TrangThai.Text = $"Đã cập nhật nhóm hàng '{ten}'.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể cập nhật nhóm hàng", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_CapNhat.IsEnabled = true;
        }
    }

    private void btn_Dong_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = DaThayDoi;
    }
}
