using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GUI.BLL;
using GUI.DTO;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views.Popups;

public partial class winKiemKeThanhLy : Window
{
    private readonly List<MatHangDTO> _dsMatHang;
    private bool _daTaiTheKho;

    public bool DaThayDoi { get; private set; }

    public winKiemKeThanhLy(int? maMHMacDinh = null)
    {
        InitializeComponent();

        _dsMatHang = KhoDuLieuChung.DsMatHang
            .Where(m => m.DangKinhDoanh)
            .OrderBy(m => m.TenMH)
            .ToList();

        NapDanhSachMatHang(maMHMacDinh);

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = DaThayDoi;
                e.Handled = true;
            }
        };
    }

    private void NapDanhSachMatHang(int? maMHMacDinh)
    {
        cbo_MatHangKiemKe.ItemsSource = _dsMatHang;
        cbo_MatHangGoc.ItemsSource = _dsMatHang;

        List<MatHangDTO> dsDich = _dsMatHang
            .Where(m => m.GiaNhapGanNhat > 0m)
            .OrderByDescending(m => m.LaHangThanhLy)
            .ThenBy(m => m.TenMH)
            .ToList();
        cbo_MatHangDich.ItemsSource = dsDich;
        if (dsDich.Count > 0) cbo_MatHangDich.SelectedIndex = 0;

        List<MatHangDTO> dsLocTheKho = [new MatHangDTO { MaMH = 0, TenMH = "Tất cả mặt hàng" }, .. _dsMatHang];
        cbo_LocTheKhoMH.ItemsSource = dsLocTheKho;

        if (maMHMacDinh.HasValue && _dsMatHang.Any(m => m.MaMH == maMHMacDinh.Value))
        {
            cbo_MatHangKiemKe.SelectedValue = maMHMacDinh.Value;
            cbo_MatHangGoc.SelectedValue = maMHMacDinh.Value;
            cbo_LocTheKhoMH.SelectedValue = maMHMacDinh.Value;
        }
        else if (_dsMatHang.Count > 0)
        {
            cbo_MatHangKiemKe.SelectedIndex = 0;
            cbo_MatHangGoc.SelectedIndex = 0;
            cbo_LocTheKhoMH.SelectedIndex = 0;
        }
    }

    private void cbo_MatHangKiemKe_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (cbo_MatHangKiemKe.SelectedItem is MatHangDTO mh)
        {
            txt_TonHeThong.Text = mh.SoLuongTon.ToString("0.###", CultureInfo.InvariantCulture);
            txt_TonThucTe.Text = mh.SoLuongTon.ToString("0.###", CultureInfo.InvariantCulture);
            CapNhatChenhLech();
        }
    }

    private void txt_TonThucTe_TextChanged(object sender, TextChangedEventArgs e) => CapNhatChenhLech();

    private void CapNhatChenhLech()
    {
        if (cbo_MatHangKiemKe.SelectedItem is not MatHangDTO mh) return;
        string clean = (txt_TonThucTe.Text ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal thucTe) || thucTe < 0m)
        {
            lbl_ChenhLechKiemKe.Text = "Vui lòng nhập số kg thực tế hợp lệ (≥ 0).";
            lbl_ChenhLechKiemKe.Foreground = (Brush)FindResource("DangerStrongBrush");
            return;
        }

        decimal chenhLech = Math.Round(thucTe - mh.SoLuongTon, 3);
        if (chenhLech == 0m)
        {
            lbl_ChenhLechKiemKe.Text = "Chênh lệch tồn kho: 0 kg (Khớp hệ thống)";
            lbl_ChenhLechKiemKe.Foreground = (Brush)FindResource("TextSecondaryBrush");
        }
        else if (chenhLech < 0m)
        {
            decimal thietHai = Math.Round(Math.Abs(chenhLech) * mh.GiaVonBinhQuan, 0, MidpointRounding.AwayFromZero);
            lbl_ChenhLechKiemKe.Text = $"Hao hụt: {chenhLech:0.###} kg (Ước tính giá trị thiệt hại vốn: {thietHai:N0} VNĐ)";
            lbl_ChenhLechKiemKe.Foreground = (Brush)FindResource("DangerStrongBrush");
        }
        else
        {
            lbl_ChenhLechKiemKe.Text = $"Kiểm kê dư: +{chenhLech:0.###} kg (Tăng tồn kho)";
            lbl_ChenhLechKiemKe.Foreground = (Brush)FindResource("SuccessStrongBrush");
        }
    }

    private async void btn_LuuKiemKe_Click(object sender, RoutedEventArgs e)
    {
        if (cbo_MatHangKiemKe.SelectedItem is not MatHangDTO mh)
        {
            MessageBox.Show("Vui lòng chọn mặt hàng cần kiểm kê.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string clean = (txt_TonThucTe.Text ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal thucTe) || thucTe < 0m)
        {
            MessageBox.Show("Tồn thực tế phải là số không âm.", "Lỗi nhập liệu", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_TonThucTe.Focus();
            return;
        }

        decimal chenhLech = Math.Round(thucTe - mh.SoLuongTon, 3);
        if (chenhLech == 0m)
        {
            MessageBox.Show("Số lượng thực tế khớp với hệ thống (chênh lệch = 0), không cần tạo phiếu điều chỉnh.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        string lyDo = txt_LyDoKiemKe.Text.Trim();
        if (string.IsNullOrWhiteSpace(lyDo))
        {
            MessageBox.Show("Vui lòng nhập lý do kiểm kê.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_LyDoKiemKe.Focus();
            return;
        }

        btn_LuuKiemKe.IsEnabled = false;
        try
        {
            VoucherNumberResponse res = await ApiClient.Instance.AdjustStockAsync(new DieuChinhTonRequest(
                "KiemKe",
                lyDo,
                [new DieuChinhTonItemRequest(mh.MaMH, chenhLech, null)]));

            await KhoDuLieuChung.NapTuApiAsync();
            DaThayDoi = true;
            _daTaiTheKho = false;
            CapNhatLaiTonSauThaoTac(mh.MaMH);
            txt_LyDoKiemKe.Clear();
            lbl_ThongBaoKho.Text = $"Đã lưu phiếu kiểm kê {res.SoPhieu} thành công!";
            MessageBox.Show($"Đã lưu phiếu kiểm kê {res.SoPhieu} và cập nhật Thẻ kho!", "Thành công", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lưu kiểm kê", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_LuuKiemKe.IsEnabled = true;
        }
    }

    private void cbo_MatHangGoc_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (cbo_MatHangGoc.SelectedItem is MatHangDTO mh)
        {
            lbl_TonGoc.Text = $"Tồn khả dụng mặt hàng gốc: {mh.SoLuongTon:0.###} kg (Giá vốn bình quân: {mh.GiaVonBinhQuan:N0} VNĐ/kg)";
        }
    }

    private async void btn_LuuThanhLy_Click(object sender, RoutedEventArgs e)
    {
        if (cbo_MatHangGoc.SelectedItem is not MatHangDTO mhGoc || cbo_MatHangDich.SelectedItem is not MatHangDTO mhDich)
        {
            MessageBox.Show("Vui lòng chọn đủ mặt hàng gốc và mặt hàng thanh lý đích.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (mhGoc.MaMH == mhDich.MaMH)
        {
            MessageBox.Show("Mặt hàng thanh lý đích phải khác mặt hàng gốc.", "Dữ liệu không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string clean = (txt_SoLuongChuyen.Text ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(clean, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal soLuong) || soLuong <= 0m)
        {
            MessageBox.Show("Số lượng chuyển phải lớn hơn 0 kg.", "Lỗi nhập liệu", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_SoLuongChuyen.Focus();
            return;
        }

        if (soLuong > mhGoc.SoLuongTon)
        {
            MessageBox.Show($"Số lượng chuyển ({soLuong:0.###} kg) vượt quá tồn hiện tại ({mhGoc.SoLuongTon:0.###} kg).", "Không đủ tồn", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string lyDo = txt_LyDoThanhLy.Text.Trim();
        if (string.IsNullOrWhiteSpace(lyDo))
        {
            MessageBox.Show("Vui lòng nhập lý do chuyển mã thanh lý.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_LyDoThanhLy.Focus();
            return;
        }

        btn_LuuThanhLy.IsEnabled = false;
        try
        {
            VoucherNumberResponse res = await ApiClient.Instance.TransferLiquidationAsync(
                new ChuyenMaThanhLyRequest(mhGoc.MaMH, mhDich.MaMH, Math.Round(soLuong, 3), lyDo));

            await KhoDuLieuChung.NapTuApiAsync();
            DaThayDoi = true;
            _daTaiTheKho = false;
            CapNhatLaiTonSauThaoTac(mhGoc.MaMH);
            txt_SoLuongChuyen.Clear();
            txt_LyDoThanhLy.Clear();
            lbl_ThongBaoKho.Text = $"Đã chuyển mã thanh lý — Số phiếu: {res.SoPhieu}";
            MessageBox.Show($"Đã chuyển {soLuong:0.###} kg từ {mhGoc.TenMH} sang {mhDich.TenMH}!\nSố phiếu: {res.SoPhieu}", "Thành công", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể chuyển mã thanh lý", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_LuuThanhLy.IsEnabled = true;
        }
    }

    private void CapNhatLaiTonSauThaoTac(int maMHChon)
    {
        _dsMatHang.Clear();
        _dsMatHang.AddRange(KhoDuLieuChung.DsMatHang.Where(m => m.DangKinhDoanh).OrderBy(m => m.TenMH));
        NapDanhSachMatHang(maMHChon);
    }

    private async void tab_Kho_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.Source == tab_Kho && tab_Kho.SelectedItem == tab_TheKho && !_daTaiTheKho)
        {
            await TaiTheKhoAsync();
        }
    }

    private async void cbo_LocTheKhoMH_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded && tab_Kho.SelectedItem == tab_TheKho)
        {
            await TaiTheKhoAsync();
        }
    }

    private async void btn_TaiLaiTheKho_Click(object sender, RoutedEventArgs e) => await TaiTheKhoAsync();

    private async Task TaiTheKhoAsync()
    {
        int? maMH = cbo_LocTheKhoMH.SelectedValue is int id && id > 0 ? id : null;
        try
        {
            List<TheKhoDto> rows = await ApiClient.Instance.GetStockLedgerAsync(maMH, top: 150);
            dg_TheKho.ItemsSource = rows;
            _daTaiTheKho = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể tải Thẻ kho", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void btn_Dong_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = DaThayDoi;
    }
}
