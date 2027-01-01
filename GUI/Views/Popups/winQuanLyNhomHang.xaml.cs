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
        AttachDecimalFilter(txt_NguongKg);
        AttachDecimalFilter(txt_PhanTramGiam);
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
            txt_PhanTramGiam.Text = nhom.PhanTramGiamGia.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }

    private static void AttachDecimalFilter(TextBox tb)
    {
        InputMethod.SetIsInputMethodEnabled(tb, false);
        tb.PreviewKeyDown += (_, e) => { if (e.Key == Key.Space) e.Handled = true; };
        tb.PreviewTextInput += (_, e) =>
        {
            string next = tb.Text.Remove(tb.SelectionStart, tb.SelectionLength).Insert(tb.SelectionStart, e.Text);
            if (!IsValidDecimalText(next)) e.Handled = true;
        };
        DataObject.AddPastingHandler(tb, (_, e) =>
        {
            if (!e.DataObject.GetDataPresent(DataFormats.UnicodeText)) { e.CancelCommand(); return; }
            string pasted = e.DataObject.GetData(DataFormats.UnicodeText) as string ?? string.Empty;
            string next = tb.Text.Remove(tb.SelectionStart, tb.SelectionLength).Insert(tb.SelectionStart, pasted);
            if (!IsValidDecimalText(next)) e.CancelCommand();
        });
    }

    private static bool IsValidDecimalText(string text)
    {
        bool seenSep = false;
        foreach (char c in text)
        {
            if (char.IsAsciiDigit(c)) continue;
            if ((c is '.' or ',') && !seenSep) { seenSep = true; continue; }
            return false;
        }
        return true;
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

    private static bool TryParsePhanTram(string? input, out decimal phanTram)
    {
        phanTram = 0m;
        if (string.IsNullOrWhiteSpace(input)) return true;

        string clean = input.Trim().Replace(',', '.');
        if (decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal val) && val >= 0m && val <= 100m)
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
            MessageBox.Show("Ngưỡng giảm (kg) phải là số dương (hoặc để trống).", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_NguongKg.Focus();
            return;
        }

        if (!TryParsePhanTram(txt_PhanTramGiam.Text, out decimal phanTram))
        {
            MessageBox.Show("Phần trăm giảm phải nằm trong khoảng từ 0 đến 100.", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_PhanTramGiam.Focus();
            return;
        }

        btn_ThemMoi.IsEnabled = false;
        try
        {
            await ApiClient.Instance.SaveCategoryAsync(new SaveNhomHangRequest(null, ten, nguongSi, null, true, phanTram));
            await KhoDuLieuChung.NapTuApiAsync();
            DaThayDoi = true;
            txt_TenNhom.Clear();
            txt_NguongKg.Clear();
            txt_PhanTramGiam.Clear();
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
            MessageBox.Show("Ngưỡng giảm (kg) phải là số dương (hoặc để trống).", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_NguongKg.Focus();
            return;
        }

        if (!TryParsePhanTram(txt_PhanTramGiam.Text, out decimal phanTram))
        {
            MessageBox.Show("Phần trăm giảm phải nằm trong khoảng từ 0 đến 100.", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_PhanTramGiam.Focus();
            return;
        }

        btn_CapNhat.IsEnabled = false;
        try
        {
            await ApiClient.Instance.SaveCategoryAsync(new SaveNhomHangRequest(nhomChon.MaNhomId, ten, nguongSi, nhomChon.MoTa, true, phanTram));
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

    private async void btn_XoaNhom_Click(object sender, RoutedEventArgs e)
    {
        if (dg_NhomHang.SelectedItem is not NhomHangDTO nhomChon)
        {
            MessageBox.Show("Vui lòng chọn một nhóm hàng trong danh sách để xóa.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        if (nhomChon.SoLuongSKU > 0)
        {
            MessageBox.Show(
                $"Không thể xóa nhóm \"{nhomChon.TenNhom}\" vì vẫn còn {nhomChon.SoLuongSKU} mặt hàng thuộc nhóm này.\nVui lòng chuyển các mặt hàng sang nhóm khác trước.",
                "Nhóm hàng đang được sử dụng",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        if (MessageBox.Show(
                $"Bạn có chắc chắn muốn xóa nhóm hàng \"{nhomChon.TenNhom}\" ({nhomChon.MaNhom})?",
                "Xác nhận xóa nhóm hàng",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        btn_XoaNhom.IsEnabled = false;
        try
        {
            await ApiClient.Instance.DeleteCategoryAsync(nhomChon.MaNhomId);
            await KhoDuLieuChung.NapTuApiAsync();
            DaThayDoi = true;
            txt_TenNhom.Clear();
            txt_NguongKg.Clear();
            txt_PhanTramGiam.Clear();
            NapDanhSach();
            lbl_TrangThai.Text = $"Đã xóa nhóm hàng '{nhomChon.TenNhom}'.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể xóa nhóm hàng", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_XoaNhom.IsEnabled = true;
        }
    }

    private void btn_Dong_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = DaThayDoi;
    }
}
