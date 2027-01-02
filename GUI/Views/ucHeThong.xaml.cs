using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GUI.BLL;
using GUI.Services;
using GUI.Views.Popups;
using Microsoft.Win32;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class ucHeThong : UserControl
{
    private static readonly SolidColorBrush OkBgBrush = Freeze(240, 253, 244);
    private static readonly SolidColorBrush OkBorderBrush = Freeze(187, 247, 208);
    private static readonly SolidColorBrush OkFgBrush = Freeze(21, 128, 61);
    private static readonly SolidColorBrush ErrBgBrush = Freeze(254, 242, 242);
    private static readonly SolidColorBrush ErrBorderBrush = Freeze(254, 202, 202);
    private static readonly SolidColorBrush ErrFgBrush = Freeze(185, 28, 28);

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private List<NguoiDungDto> _dsNguoiDung = new();
    private List<BackupFileRowVM> _dsBackup = new();
    private CauHinhHeThongDTO _cauHinhDaLuu = new();
    private string _thuMucBackupHienTai = string.Empty;
    private int? _maNDDangSua;

    private bool _dangNapCauHinh;
    private bool _dangTaiUser;
    private bool _dangTaiSql;
    private bool _dangTaiAudit;
    private bool _dangDoiSoat;
    private bool _dangKiemTraKetNoi;
    private bool _dangBackup;
    private bool _dangRestore;
    private bool _daNapLanDau;
    private bool _daNapAuditLanDau;
    private bool _daNapDoiSoatLanDau;

    private readonly DispatcherTimer _qrDebounceTimer;
    private readonly DispatcherTimer _auditSearchDebounceTimer;

    public ucHeThong()
    {
        InitializeComponent();

        _qrDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _qrDebounceTimer.Tick += (_, _) =>
        {
            _qrDebounceTimer.Stop();
            CapNhatXemTruocVietQR();
        };

        _auditSearchDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) };
        _auditSearchDebounceTimer.Tick += async (_, _) =>
        {
            _auditSearchDebounceTimer.Stop();
            await TaiNhatKyHoatDongAsync();
        };

        Unloaded += (_, _) =>
        {
            _qrDebounceTimer.Stop();
            _auditSearchDebounceTimer.Stop();
        };

        cbo_NganHang.ItemsSource = NganHangCatalog.DanhSach;
        lbl_ApiUrl.Text = ApiClient.Instance.BaseUrl;
        dp_AuditFrom.SelectedDate = DateTime.Today.AddDays(-7);
        dp_AuditTo.SelectedDate = DateTime.Today;

        NapCauHinhLenForm();
        PreviewKeyDown += UcHeThong_PreviewKeyDown;
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        if (!_daNapLanDau)
        {
            _daNapLanDau = true;
            await Task.WhenAll(
                TaiDanhSachNguoiDungAsync(_maNDDangSua),
                TaiThongTinSqlAsync());
        }
    }

    private async void tab_HeThong_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || e.Source != tab_HeThong) return;

        if (tab_HeThong.SelectedItem == tab_NhatKy && !_daNapAuditLanDau)
        {
            _daNapAuditLanDau = true;
            await TaiNhatKyHoatDongAsync();
        }
        else if (tab_HeThong.SelectedItem == tab_KetNoi && !_daNapDoiSoatLanDau)
        {
            _daNapDoiSoatLanDau = true;
            await ChayDoiSoatDuLieuAsync();
        }
    }

    public void MoTabKetNoi()
    {
        tab_HeThong.SelectedItem = tab_KetNoi;
    }

    private void btn_MoTabKetNoi_Click(object sender, RoutedEventArgs e) => MoTabKetNoi();

    private void CapNhatTrangThaiMatKetNoi(bool matKetNoi, string? chiTiet = null)
    {
        bd_MatKetNoiBanner.Visibility = matKetNoi ? Visibility.Visible : Visibility.Collapsed;
        if (matKetNoi)
        {
            lbl_MatKetNoi.Text = string.IsNullOrWhiteSpace(chiTiet)
                ? $"Mất kết nối tới máy chủ ({ApiClient.Instance.BaseUrl}). Vui lòng kiểm tra trong mục Kết nối."
                : $"Mất kết nối tới máy chủ ({ApiClient.Instance.BaseUrl}): {chiTiet}";
        }
    }

    // ==================== TAB 1: TÀI KHOẢN ====================

    private async Task TaiDanhSachNguoiDungAsync(int? chonMaND = null)
    {
        if (!SessionContext.IsAuthenticated || !SessionContext.IsOwner || _dangTaiUser) return;

        _dangTaiUser = true;
        try
        {
            _dsNguoiDung = await ApiClient.Instance.GetUsersAsync();
            CapNhatTrangThaiMatKetNoi(false);
            ApDungLocNguoiDung(chonMaND);
        }
        catch (Exception ex)
        {
            CapNhatTrangThaiMatKetNoi(true, ex.Message);
            MessageBox.Show(ex.Message, "Không thể tải danh sách tài khoản", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangTaiUser = false;
        }
    }

    private void ApDungLocNguoiDung(int? chonMaND = null)
    {
        string kw = (txt_TimUser.Text ?? string.Empty).Trim();
        bool hienDaKhoa = chk_HienDaKhoa.IsChecked == true;

        IEnumerable<NguoiDungDto> q = _dsNguoiDung;
        if (!hienDaKhoa)
        {
            q = q.Where(x => x.TrangThai);
        }

        if (!string.IsNullOrEmpty(kw))
        {
            string kwDigits = new(kw.Where(char.IsDigit).ToArray());
            q = q.Where(x =>
                x.TenDangNhap.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || x.HoTen.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrWhiteSpace(x.SoDienThoai)
                    && (x.SoDienThoai.Contains(kw, StringComparison.OrdinalIgnoreCase)
                        || (!string.IsNullOrEmpty(kwDigits) && x.SoDienThoai.Contains(kwDigits, StringComparison.Ordinal)))));
        }

        List<NguoiDungRowVM> rows = q.Select(x => new NguoiDungRowVM(x)).ToList();
        dg_NguoiDung.ItemsSource = rows;
        pnl_EmptyUsers.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        int? targetId = chonMaND ?? _maNDDangSua;
        NguoiDungRowVM? khop = targetId.HasValue ? rows.FirstOrDefault(r => r.Goc.MaND == targetId.Value) : null;
        if (khop is not null) dg_NguoiDung.SelectedItem = khop;
        else if (rows.Count > 0) dg_NguoiDung.SelectedIndex = 0;
    }

    private void chk_HienDaKhoa_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) ApDungLocNguoiDung();
    }

    private void txt_TimUser_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimUser.Visibility = string.IsNullOrEmpty(txt_TimUser.Text) ? Visibility.Visible : Visibility.Collapsed;
        ApDungLocNguoiDung();
    }

    private void btn_XemQuyenVaiTro_Click(object sender, RoutedEventArgs e)
    {
        winXemQuyenVaiTro dlg = new() { Owner = Window.GetWindow(this) };
        dlg.ShowDialog();
    }

    private async void btn_TaiUser_Click(object sender, RoutedEventArgs e) => await TaiDanhSachNguoiDungAsync(_maNDDangSua);
    private async void btn_TaoMoiUser_Click(object sender, RoutedEventArgs e) => await MoPopupTaiKhoanAsync(null, false);

    private async void BtnSuaDongUser_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is NguoiDungRowVM row)
            await MoPopupTaiKhoanAsync(row.Goc, false);
    }

    private async void BtnDatLaiMkDongUser_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is NguoiDungRowVM row)
            await MoPopupTaiKhoanAsync(row.Goc, true);
    }

    private async void BtnKhoaMoDongUser_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not NguoiDungRowVM row || !row.CoTheKhoaMo) return;

        bool trangThaiMoi = !row.DangHoatDong;
        string hanhDong = trangThaiMoi ? "mở khóa" : "khóa";
        if (MessageBox.Show(
                $"Bạn có chắc muốn {hanhDong} tài khoản \"{row.TenDangNhap}\" ({row.HoTen})?",
                "Xác nhận thay đổi trạng thái",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            await ApiClient.Instance.SaveUserAsync(new SaveNguoiDungRequest(
                row.Goc.MaND,
                row.Goc.TenDangNhap,
                null,
                row.Goc.HoTen,
                row.Goc.SoDienThoai,
                row.Goc.VaiTro,
                trangThaiMoi));

            _maNDDangSua = row.Goc.MaND;
            await TaiDanhSachNguoiDungAsync(row.Goc.MaND);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể cập nhật trạng thái tài khoản", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void dg_NguoiDung_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (TimDataGridRow(e.OriginalSource as DependencyObject) is not null && dg_NguoiDung.SelectedItem is NguoiDungRowVM row)
            await MoPopupTaiKhoanAsync(row.Goc, false);
    }

    private async Task MoPopupTaiKhoanAsync(NguoiDungDto? nd, bool focusMatKhau)
    {
        frmThemSuaTaiKhoan popup = new(nd, focusMatKhau) { Owner = Window.GetWindow(this) };
        if (popup.ShowDialog() != true || !popup.MaNDKetQua.HasValue) return;

        _maNDDangSua = popup.MaNDKetQua.Value;
        await TaiDanhSachNguoiDungAsync(_maNDDangSua);
    }

    private static DataGridRow? TimDataGridRow(DependencyObject? source)
    {
        while (source is not null && source is not DataGridRow)
            source = VisualTreeHelper.GetParent(source);
        return source as DataGridRow;
    }

    // ==================== TAB 2: SAO LƯU & PHỤC HỒI ====================

    private async Task TaiThongTinSqlAsync()
    {
        if (!SessionContext.IsAuthenticated || !SessionContext.IsOwner || _dangTaiSql) return;

        _dangTaiSql = true;
        btn_TaiThongTinSql.IsEnabled = false;
        try
        {
            SystemInfoDto info = await ApiClient.Instance.GetSystemInfoAsync();
            lbl_SqlServerName.Text = info.ServerName;
            lbl_SqlDbName.Text = info.DatabaseName;
            lbl_SqlDbSize.Text = $"{info.DatabaseSizeMb:N2} MB";
            lbl_ApiUrl.Text = ApiClient.Instance.BaseUrl;

            _thuMucBackupHienTai = info.BackupDirectory ?? string.Empty;
            btn_MoThuMucBackup.IsEnabled = Directory.Exists(_thuMucBackupHienTai);
            btn_MoThuMucBackup.ToolTip = string.IsNullOrWhiteSpace(_thuMucBackupHienTai)
                ? "Mở thư mục lưu sao lưu"
                : _thuMucBackupHienTai;

            _dsBackup = info.BackupFiles.Select(f => new BackupFileRowVM(f)).ToList();
            dg_DanhSachBackup.ItemsSource = _dsBackup;

            // Chỉ giữ một thông báo: khi rỗng hiện Empty State trong bảng; khi đã có file nhưng quá 7 ngày mới hiện banner
            pnl_EmptyBackups.Visibility = _dsBackup.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            CapNhatCanhBaoQuaHanSaoLuu();
            CapNhatTrangThaiMatKetNoi(false);
        }
        catch (Exception ex)
        {
            CapNhatTrangThaiMatKetNoi(true, ex.Message);
            pnl_EmptyBackups.Visibility = Visibility.Visible;
            bd_CanhBaoSaoLuu.Visibility = Visibility.Collapsed;
        }
        finally
        {
            btn_TaiThongTinSql.IsEnabled = true;
            _dangTaiSql = false;
        }
    }

    private void CapNhatCanhBaoQuaHanSaoLuu()
    {
        if (_dsBackup.Count == 0)
        {
            bd_CanhBaoSaoLuu.Visibility = Visibility.Collapsed;
            return;
        }

        DateTime ganNhat = _dsBackup.Max(x => x.CreatedAt);
        double soNgay = (DateTime.Now - ganNhat).TotalDays;
        if (soNgay > 7)
        {
            bd_CanhBaoSaoLuu.Visibility = Visibility.Visible;
            lbl_CanhBaoSaoLuu.Text = $"Đã {(int)soNgay} ngày chưa tạo bản sao lưu mới (lần gần nhất: {ganNhat:dd/MM/yyyy HH:mm}). Nên sao lưu định kỳ và lưu thêm ra USB / Google Drive.";
        }
        else
        {
            bd_CanhBaoSaoLuu.Visibility = Visibility.Collapsed;
        }
    }

    private void btn_MoThuMucBackup_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_thuMucBackupHienTai) || !Directory.Exists(_thuMucBackupHienTai))
        {
            MessageBox.Show("Thư mục sao lưu nằm trên máy chủ khác hoặc không thể mở trực tiếp từ máy này.", "Mở thư mục", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        Process.Start(new ProcessStartInfo { FileName = _thuMucBackupHienTai, UseShellExecute = true });
    }

    private async void btn_TaiThongTinSql_Click(object sender, RoutedEventArgs e) => await TaiThongTinSqlAsync();

    private async void btn_ThucHienBackup_Click(object sender, RoutedEventArgs e)
    {
        if (_dangBackup) return;

        string dbName = string.IsNullOrWhiteSpace(lbl_SqlDbName.Text) ? "QuanLyThuyHaiSan" : lbl_SqlDbName.Text.Trim();
        string fileName = $"{dbName}_{DateTime.Now:yyyyMMdd_HHmmss}.bak";

        _dangBackup = true;
        btn_ThucHienBackup.IsEnabled = false;
        try
        {
            BackupDatabaseResponse res = await ApiClient.Instance.BackupDatabaseAsync(fileName);
            await TaiThongTinSqlAsync();

            MessageBox.Show(
                $"Sao lưu thành công!\n• Tệp: {res.FileName}\n• Dung lượng: {(res.SizeBytes / 1024.0):N1} KB\n\nGợi ý: Nhấn 'Xuất ra ngoài' ở bảng bên dưới để lưu thêm ra USB hoặc Google Drive.",
                "Sao lưu hoàn tất",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể sao lưu dữ liệu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_ThucHienBackup.IsEnabled = true;
            _dangBackup = false;
        }
    }

    private void txt_DuongDanRestore_TextChanged(object sender, TextChangedEventArgs e)
    {
        string path = (txt_DuongDanRestore.Text ?? string.Empty).Trim();
        btn_ThucHienRestore.IsEnabled = !_dangRestore
            && !string.IsNullOrWhiteSpace(path)
            && path.EndsWith(".bak", StringComparison.OrdinalIgnoreCase);
    }

    private async void btn_ChonTepRestore_Click(object sender, RoutedEventArgs e)
    {
        OpenFileDialog ofd = new()
        {
            Title = "Chọn tệp sao lưu (.bak)",
            Filter = "Tệp sao lưu (*.bak)|*.bak",
            CheckFileExists = true
        };

        if (ofd.ShowDialog() != true) return;

        btn_ChonTepRestore.IsEnabled = false;
        btn_ChonTepRestore.Content = "Đang tải lên...";
        try
        {
            BackupFileDto uploaded = await ApiClient.Instance.UploadBackupAsync(ofd.FileName);
            await TaiThongTinSqlAsync();
            txt_DuongDanRestore.Text = uploaded.FullPath;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể tải tệp sao lưu lên máy chủ", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_ChonTepRestore.IsEnabled = true;
            btn_ChonTepRestore.Content = "Chọn tệp .bak...";
        }
    }

    private async void btn_ThucHienRestore_Click(object sender, RoutedEventArgs e)
    {
        string path = (txt_DuongDanRestore.Text ?? string.Empty).Trim();
        BackupFileRowVM? matched = _dsBackup.FirstOrDefault(x => string.Equals(x.FullPath, path, StringComparison.OrdinalIgnoreCase));
        await ThucHienPhucHoiCoXacNhanAsync(path, matched);
    }

    private async void BtnChonPhucHoiDong_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not BackupFileRowVM row) return;
        txt_DuongDanRestore.Text = row.FullPath;
        await ThucHienPhucHoiCoXacNhanAsync(row.FullPath, row);
    }

    private async Task ThucHienPhucHoiCoXacNhanAsync(string path, BackupFileRowVM? meta)
    {
        if (_dangRestore || string.IsNullOrWhiteSpace(path) || !path.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            return;

        string? metaInfo = meta is null
            ? null
            : $"Thời gian tạo: {meta.CreatedAt:dd/MM/yyyy HH:mm:ss}  •  Dung lượng: {meta.DungLuongHienThi}";

        winXacNhanPhucHoi dlg = new(path, metaInfo) { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() != true) return;

        _dangRestore = true;
        btn_ThucHienRestore.IsEnabled = false;
        try
        {
            await ApiClient.Instance.RestoreDatabaseAsync(path, dlg.MatKhauXacNhan, dlg.SaoLuuTruocKhiPhucHoi);
            await KhoDuLieuChung.NapTuApiAsync();
            await TaiDanhSachNguoiDungAsync(_maNDDangSua);
            await TaiThongTinSqlAsync();

            MessageBox.Show("Phục hồi dữ liệu thành công và đã đồng bộ lại toàn bộ ứng dụng!", "Phục hồi hoàn tất", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể phục hồi dữ liệu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _dangRestore = false;
            txt_DuongDanRestore_TextChanged(txt_DuongDanRestore, null!);
        }
    }

    private async void BtnXuatBackupDong_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not BackupFileRowVM row) return;

        SaveFileDialog sfd = new()
        {
            Title = "Xuất bản sao lưu ra ổ đĩa ngoài / USB / Drive",
            FileName = row.FileName,
            Filter = "Tệp sao lưu (*.bak)|*.bak"
        };

        if (sfd.ShowDialog() != true) return;

        try
        {
            await ApiClient.Instance.DownloadBackupAsync(row.FileName, sfd.FileName);
            MessageBox.Show($"Đã xuất bản sao lưu thành công tới:\n{sfd.FileName}", "Xuất bản sao lưu", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể xuất bản sao lưu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void BtnXoaBackupDong_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not BackupFileRowVM row) return;

        if (MessageBox.Show(
                $"Bạn có chắc muốn xóa vĩnh viễn tệp sao lưu '{row.FileName}'?",
                "Xác nhận xóa bản sao lưu",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            await ApiClient.Instance.DeleteBackupAsync(row.FileName);
            if (string.Equals(txt_DuongDanRestore.Text.Trim(), row.FullPath, StringComparison.OrdinalIgnoreCase))
            {
                txt_DuongDanRestore.Text = string.Empty;
            }
            await TaiThongTinSqlAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể xóa bản sao lưu", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void dg_DanhSachBackup_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_DanhSachBackup.SelectedItem is BackupFileRowVM row)
            txt_DuongDanRestore.Text = row.FullPath;
    }

    // ==================== TAB 3: CỬA HÀNG & VIETQR ====================

    private void NapCauHinhLenForm()
    {
        _dangNapCauHinh = true;
        try
        {
            CauHinhHeThongDTO cfg = CauHinhHeThongBLL.DocCauHinh();
            _cauHinhDaLuu = cfg.TaoBanSao();

            txt_CfgTenCuaHang.Text = cfg.TenCuaHang;
            txt_CfgMaSoThue.Text = cfg.MaSoThue;
            txt_CfgSdt.Text = CauHinhHeThongBLL.DinhDangSoDienThoai(cfg.SoDienThoai);
            txt_CfgDiaChi.Text = cfg.DiaChi;

            NganHangInfo? match = NganHangCatalog.TimTheoBin(cfg.MaBinNganHang);
            cbo_NganHang.SelectedItem = match;
            if (match is null) cbo_NganHang.Text = cfg.TenNganHang;

            txt_CfgSoTaiKhoan.Text = cfg.SoTaiKhoan;
            txt_CfgChuTaiKhoan.Text = cfg.ChuTaiKhoan;

            ChonComboBoxTag(cbo_KhoGiayIn, cfg.KhoGiayIn);
            chk_InKemVietQR.IsChecked = cfg.InKemMaVietQR;
            txt_CfgMauNoiDungCK.Text = cfg.MauNoiDungChuyenKhoan;
            txt_CfgCauChao.Text = cfg.CauChaoCuoiHoaDon;
        }
        finally
        {
            _dangNapCauHinh = false;
        }

        _qrDebounceTimer.Stop();
        CapNhatXemTruocVietQR();
        CapNhatTrangThaiDirtyCauHinh();
    }

    private CauHinhHeThongDTO DocFormCauHinhHienTai()
    {
        NganHangInfo? bank = LayNganHangDangChon();
        string bin = bank?.Bin ?? _cauHinhDaLuu.MaBinNganHang;
        string tenNH = bank?.TenHienThi ?? (cbo_NganHang.Text ?? string.Empty).Trim();
        string khoGiay = (cbo_KhoGiayIn.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "K80";

        return new CauHinhHeThongDTO
        {
            TenCuaHang = (txt_CfgTenCuaHang.Text ?? string.Empty).Trim(),
            MaSoThue = (txt_CfgMaSoThue.Text ?? string.Empty).Trim(),
            SoDienThoai = (txt_CfgSdt.Text ?? string.Empty).Trim(),
            DiaChi = (txt_CfgDiaChi.Text ?? string.Empty).Trim(),
            MaBinNganHang = bin,
            TenNganHang = tenNH,
            SoTaiKhoan = (txt_CfgSoTaiKhoan.Text ?? string.Empty).Trim(),
            ChuTaiKhoan = (txt_CfgChuTaiKhoan.Text ?? string.Empty).Trim(),
            KhoGiayIn = khoGiay,
            InKemMaVietQR = chk_InKemVietQR.IsChecked == true,
            MauNoiDungChuyenKhoan = (txt_CfgMauNoiDungCK.Text ?? string.Empty).Trim(),
            CauChaoCuoiHoaDon = (txt_CfgCauChao.Text ?? string.Empty).Trim()
        };
    }

    private NganHangInfo? LayNganHangDangChon()
        => cbo_NganHang.SelectedItem as NganHangInfo ?? NganHangCatalog.TimTheoTuKhoa(cbo_NganHang.Text);

    private void CapNhatTrangThaiDirtyCauHinh()
    {
        if (_dangNapCauHinh) return;
        bool isDirty = !DocFormCauHinhHienTai().BangNhau(_cauHinhDaLuu);
        btn_LuuCauHinh.IsEnabled = isDirty;
        btn_HuyThayDoiCauHinh.IsEnabled = isDirty;
    }

    private void cbo_NganHang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_dangNapCauHinh) return;
        CapNhatTrangThaiDirtyCauHinh();
        _qrDebounceTimer.Stop();
        CapNhatXemTruocVietQR();
    }

    private void cbo_NganHang_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_dangNapCauHinh || !IsLoaded) return;
        CapNhatTrangThaiDirtyCauHinh();
        _qrDebounceTimer.Stop();
        _qrDebounceTimer.Start();
    }

    private void CfgForm_Changed(object sender, TextChangedEventArgs e)
    {
        if (_dangNapCauHinh || !IsLoaded) return;
        CapNhatTrangThaiDirtyCauHinh();
    }

    private void CfgQr_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_dangNapCauHinh || !IsLoaded) return;
        CapNhatTrangThaiDirtyCauHinh();
        _qrDebounceTimer.Stop();
        _qrDebounceTimer.Start();
    }

    private void CfgPrint_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_dangNapCauHinh || !IsLoaded) return;
        CapNhatTrangThaiDirtyCauHinh();
        CapNhatXemTruocVietQR();
    }

    private void CfgPrint_CheckedChanged(object sender, RoutedEventArgs e)
    {
        if (_dangNapCauHinh || !IsLoaded) return;
        CapNhatTrangThaiDirtyCauHinh();
        CapNhatXemTruocVietQR();
    }

    private void CapNhatXemTruocVietQR()
    {
        CauHinhHeThongDTO cfg = DocFormCauHinhHienTai();
        lbl_PreviewNganHang.Text = string.IsNullOrWhiteSpace(cfg.TenNganHang) ? "—" : cfg.TenNganHang;
        lbl_PreviewSoTk.Text = string.IsNullOrWhiteSpace(cfg.SoTaiKhoan) ? "STK: —" : $"STK: {cfg.SoTaiKhoan}";
        lbl_PreviewChuTk.Text = string.IsNullOrWhiteSpace(cfg.ChuTaiKhoan) ? "—" : cfg.ChuTaiKhoan.ToUpperInvariant();

        string noiDungMau = VietQRBLL.TaoNoiDungChuyenKhoanTheoMau(cfg.MauNoiDungChuyenKhoan, "DH001");
        lbl_PreviewGiaoDichMau.Text = $"Mẫu thử: 100.000 VNĐ • {noiDungMau}";
        lbl_PreviewInAn.Text = $"Khổ giấy: {cfg.KhoGiayIn} • {(cfg.InKemMaVietQR ? "In kèm mã VietQR" : "Không in mã QR")}";

        if (string.IsNullOrWhiteSpace(cfg.MaBinNganHang) || string.IsNullOrWhiteSpace(cfg.SoTaiKhoan))
        {
            img_QrPreview.Source = null;
            return;
        }

        try
        {
            string payload = VietQRBLL.TaoChuoiVietQR(cfg.MaBinNganHang, cfg.SoTaiKhoan, 100000m, noiDungMau);
            byte[] png = VietQRBLL.TaoAnhQRPngBytes(payload, 8);
            BitmapImage bmp = new();
            using (MemoryStream ms = new(png))
            {
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = ms;
                bmp.EndInit();
                bmp.Freeze();
            }
            img_QrPreview.Source = bmp;
        }
        catch
        {
            img_QrPreview.Source = null;
        }
    }

    private void btn_LuuCauHinh_Click(object sender, RoutedEventArgs e)
    {
        CauHinhHeThongDTO cfg = DocFormCauHinhHienTai();
        NganHangInfo? bank = LayNganHangDangChon();

        if (string.IsNullOrWhiteSpace(cfg.TenCuaHang))
        {
            MessageBox.Show("Vui lòng nhập Tên cửa hàng.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_CfgTenCuaHang);
            return;
        }

        if (bank is null)
        {
            MessageBox.Show("Vui lòng chọn ngân hàng hợp lệ từ danh sách.", "Ngân hàng không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            cbo_NganHang.Focus();
            return;
        }

        if (cfg.SoTaiKhoan.Length < 6 || cfg.SoTaiKhoan.Length > 24 || !cfg.SoTaiKhoan.All(char.IsDigit))
        {
            MessageBox.Show("Số tài khoản nhận tiền phải gồm 6–24 chữ số.", "Số tài khoản không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_CfgSoTaiKhoan);
            return;
        }

        cfg.SoDienThoai = CauHinhHeThongBLL.DinhDangSoDienThoai(cfg.SoDienThoai);
        if (cfg.SoDienThoai == "—") cfg.SoDienThoai = string.Empty;

        try
        {
            CauHinhHeThongBLL.LuuCauHinh(cfg);
            NapCauHinhLenForm();

            MessageBox.Show("Đã lưu cấu hình cửa hàng, VietQR và mẫu in!", "Lưu cấu hình thành công", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Không thể lưu tệp cấu hình cửa hàng.\nChi tiết: {ex.Message}", "Lỗi lưu cấu hình", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void btn_HuyThayDoiCauHinh_Click(object sender, RoutedEventArgs e) => NapCauHinhLenForm();

    // ==================== TAB 4: NHẬT KÝ HOẠT ĐỘNG ====================

    private async Task TaiNhatKyHoatDongAsync()
    {
        if (!SessionContext.IsAuthenticated || !SessionContext.IsOwner || _dangTaiAudit) return;

        _dangTaiAudit = true;
        btn_TaiAudit.IsEnabled = false;
        try
        {
            string? phanHe = (cbo_AuditPhanHe.SelectedItem as ComboBoxItem)?.Tag?.ToString();
            string? kw = (txt_TimAudit.Text ?? string.Empty).Trim();

            List<AuditLogDto> logs = await ApiClient.Instance.GetAuditLogsAsync(
                dp_AuditFrom.SelectedDate,
                dp_AuditTo.SelectedDate,
                string.IsNullOrWhiteSpace(phanHe) ? null : phanHe,
                null,
                string.IsNullOrWhiteSpace(kw) ? null : kw,
                top: 250);

            List<AuditLogRowVM> rows = logs.Select(x => new AuditLogRowVM(x)).ToList();
            dg_NhatKy.ItemsSource = rows;
            pnl_EmptyAudit.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể tải nhật ký hoạt động", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_TaiAudit.IsEnabled = true;
            _dangTaiAudit = false;
        }
    }

    private async void AuditFilter_Changed(object sender, EventArgs e)
    {
        if (!IsLoaded || tab_HeThong.SelectedItem != tab_NhatKy) return;
        await TaiNhatKyHoatDongAsync();
    }

    private void txt_TimAudit_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimAudit.Visibility = string.IsNullOrEmpty(txt_TimAudit.Text) ? Visibility.Visible : Visibility.Collapsed;
        if (!IsLoaded || tab_HeThong.SelectedItem != tab_NhatKy) return;
        _auditSearchDebounceTimer.Stop();
        _auditSearchDebounceTimer.Start();
    }

    private async void btn_TaiAudit_Click(object sender, RoutedEventArgs e) => await TaiNhatKyHoatDongAsync();

    // ==================== TAB 5: KẾT NỐI & ĐỐI SOÁT DỮ LIỆU ====================

    private async void btn_CauHinhLan_Click(object sender, RoutedEventArgs e)
    {
        winCauHinhMayChuLan dlg = new() { Owner = Window.GetWindow(this) };
        if (dlg.ShowDialog() != true) return;

        lbl_ApiUrl.Text = ApiClient.Instance.BaseUrl;
        await Task.WhenAll(
            TaiDanhSachNguoiDungAsync(_maNDDangSua),
            TaiThongTinSqlAsync());

        if (_daNapAuditLanDau) await TaiNhatKyHoatDongAsync();
        if (_daNapDoiSoatLanDau) await ChayDoiSoatDuLieuAsync();
    }

    private async void btn_KiemTraKetNoi_Click(object sender, RoutedEventArgs e)
    {
        if (_dangKiemTraKetNoi) return;
        _dangKiemTraKetNoi = true;
        btn_KiemTraKetNoi.IsEnabled = false;
        try
        {
            var (ok, data, latencyMs, err) = await ApiClient.Instance.CheckHealthDetailedAsync();
            if (ok)
            {
                await TaiThongTinSqlAsync();
                string mode = data?.Mode == "IN_MEMORY_RAM" ? "Chế độ kiểm thử RAM" : "SQL Server";
                MessageBox.Show(
                    $"Kết nối tới máy chủ API ({ApiClient.Instance.BaseUrl}) ổn định!\n• Chế độ: {mode}\n• Độ trễ: {latencyMs} ms",
                    "Kiểm tra kết nối",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                CapNhatTrangThaiMatKetNoi(true, err);
                MessageBox.Show($"Không thể kết nối tới API ({ApiClient.Instance.BaseUrl}).\nChi tiết: {err}", "Mất kết nối", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            CapNhatTrangThaiMatKetNoi(true, ex.Message);
            MessageBox.Show($"Không thể kiểm tra kết nối tới máy chủ API.\nChi tiết: {ex.Message}", "Lỗi kết nối", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_KiemTraKetNoi.IsEnabled = true;
            _dangKiemTraKetNoi = false;
        }
    }

    private async void btn_ChayDoiSoat_Click(object sender, RoutedEventArgs e) => await ChayDoiSoatDuLieuAsync();

    private async Task ChayDoiSoatDuLieuAsync()
    {
        if (!SessionContext.IsAuthenticated || !SessionContext.IsOwner || _dangDoiSoat) return;

        _dangDoiSoat = true;
        btn_ChayDoiSoat.IsEnabled = false;
        try
        {
            List<KiemToanSoDuDto> ketQua = await ApiClient.Instance.GetBalanceAuditAsync();
            dg_DoiSoatDuLieu.ItemsSource = ketQua;

            if (ketQua.Count == 0)
            {
                bd_KetQuaDoiSoat.Background = OkBgBrush;
                bd_KetQuaDoiSoat.BorderBrush = OkBorderBrush;
                lbl_KetQuaDoiSoat.Foreground = OkFgBrush;
                lbl_KetQuaDoiSoat.Text = $"✓ Dữ liệu toàn vẹn 100% — Không có sai lệch số dư (kiểm tra lúc {DateTime.Now:HH:mm:ss dd/MM/yyyy}).";
            }
            else
            {
                bd_KetQuaDoiSoat.Background = ErrBgBrush;
                bd_KetQuaDoiSoat.BorderBrush = ErrBorderBrush;
                lbl_KetQuaDoiSoat.Foreground = ErrFgBrush;
                lbl_KetQuaDoiSoat.Text = $"⚠ Phát hiện {ketQua.Count} sai lệch giữa bảng chính và sổ cái. Xem chi tiết bên dưới.";
            }
        }
        catch (Exception ex)
        {
            bd_KetQuaDoiSoat.Background = ErrBgBrush;
            bd_KetQuaDoiSoat.BorderBrush = ErrBorderBrush;
            lbl_KetQuaDoiSoat.Foreground = ErrFgBrush;
            lbl_KetQuaDoiSoat.Text = $"Không thể chạy đối soát: {ex.Message}";
        }
        finally
        {
            btn_ChayDoiSoat.IsEnabled = true;
            _dangDoiSoat = false;
        }
    }

    // ==================== TIỆN ÍCH NHẬP LIỆU ====================

    private void ChiSo_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!e.Text.All(char.IsDigit))
            e.Handled = true;
    }

    private void Sdt_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!e.Text.All(ch => char.IsDigit(ch) || ch is ' ' or '-' or '.'))
            e.Handled = true;
    }

    private static void ChonComboBoxTag(ComboBox combo, string tag)
    {
        foreach (object item in combo.Items)
        {
            if (item is ComboBoxItem cbi && string.Equals(cbi.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedItem = cbi;
                return;
            }
        }
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
    }
}
