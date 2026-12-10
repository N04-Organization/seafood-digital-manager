using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GUI.BLL;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class ucHeThong : UserControl
{
    private List<NguoiDungDto> _dsNguoiDung = new();
    private int? _maNDDangSua;
    private bool _daNapLanDau;
    private bool _dangNapCauHinh;

    private static readonly List<NganHangOption> DsNganHangVN =
    [
        new("970423", "Ngan Hang Tien Phong (TPBANK)"),
        new("970436", "Vietcombank (VCB)"),
        new("970418", "BIDV"),
        new("970415", "VietinBank (CTG)"),
        new("970407", "Techcombank (TCB)"),
        new("970422", "MB Bank (Quân Đội)"),
        new("970416", "ACB (Á Châu)"),
        new("970432", "VPBank"),
        new("970405", "Agribank"),
        new("970403", "Sacombank")
    ];

    public ucHeThong()
    {
        InitializeComponent();
        cbo_NganHangNhanh.ItemsSource = DsNganHangVN;
        cbo_NganHangNhanh.DisplayMemberPath = nameof(NganHangOption.HienThi);
        lbl_ApiUrl.Text = ApiClient.Instance.BaseUrl;
        TaoTenBackupTuDong();
        NapCauHinhLenForm();
    }

    private async void UserControl_Loaded(object sender, RoutedEventArgs e)
    {
        if (!_daNapLanDau)
        {
            _daNapLanDau = true;
            await TaiDanhSachNguoiDungAsync();
            await TaiThongTinSqlAsync();
        }
    }

    // ==================== TAB 1: TÀI KHOẢN ====================

    private async Task TaiDanhSachNguoiDungAsync()
    {
        if (!SessionContext.IsAuthenticated || !SessionContext.IsOwner) return;

        try
        {
            _dsNguoiDung = await ApiClient.Instance.GetUsersAsync();
            dg_NguoiDung.ItemsSource = _dsNguoiDung.Select(x => new NguoiDungRowVM(x)).ToList();

            lbl_KpiTongUser.Text = $"{_dsNguoiDung.Count} tài khoản";
            lbl_KpiUserHoatDong.Text = $"{_dsNguoiDung.Count(x => x.TrangThai)} hoạt động";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể tải danh sách tài khoản", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DatLaiFormNguoiDung()
    {
        _maNDDangSua = null;
        dg_NguoiDung.SelectedItem = null;
        lbl_TieuDeFormUser.Text = "Tạo tài khoản mới";
        lbl_BadgeCheDoUser.Text = "Tạo mới";
        txt_TenDangNhap.Text = string.Empty;
        txt_TenDangNhap.IsReadOnly = false;
        txt_HoTenUser.Text = string.Empty;
        txt_SdtUser.Text = string.Empty;
        pwd_MatKhauUser.Password = string.Empty;
        lbl_NhanMatKhau.Text = "Mật khẩu * (tối thiểu 6 ký tự)";
        chk_TrangThaiUser.IsChecked = true;
        ChonComboBoxTag(cbo_VaiTroUser, UserRoles.NhanVien);
        lbl_ThongTinBaoMatUser.Text = "Mật khẩu được mã hóa BCrypt (workFactor=11) trước khi lưu vào SQL Server.";
        txt_TenDangNhap.Focus();
    }

    private void dg_NguoiDung_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_NguoiDung.SelectedItem is not NguoiDungRowVM row) return;

        NguoiDungDto nd = row.Goc;
        _maNDDangSua = nd.MaND;
        lbl_TieuDeFormUser.Text = $"Chỉnh sửa tài khoản #{nd.MaND}";
        lbl_BadgeCheDoUser.Text = "Chỉnh sửa";
        txt_TenDangNhap.Text = nd.TenDangNhap;
        txt_TenDangNhap.IsReadOnly = true;
        txt_HoTenUser.Text = nd.HoTen;
        txt_SdtUser.Text = nd.SoDienThoai ?? string.Empty;
        pwd_MatKhauUser.Password = string.Empty;
        lbl_NhanMatKhau.Text = "Đặt lại mật khẩu mới (để trống nếu giữ nguyên)";
        chk_TrangThaiUser.IsChecked = nd.TrangThai;
        ChonComboBoxTag(cbo_VaiTroUser, nd.VaiTro);

        string khoaInfo = nd.KhoaDenLuc.HasValue && nd.KhoaDenLuc.Value > DateTime.Now
            ? $"Đang tạm khóa đến {nd.KhoaDenLuc.Value:HH:mm dd/MM} (sai {nd.SoLanDangNhapSai} lần). Lưu với 'Đang hoạt động' để mở khóa ngay."
            : $"Số lần đăng nhập sai gần đây: {nd.SoLanDangNhapSai}. {(nd.BatBuocDoiMatKhau ? "Đang yêu cầu đổi mật khẩu." : "Trạng thái bình thường.")}";
        lbl_ThongTinBaoMatUser.Text = khoaInfo;
    }

    private async void btn_LuuUser_Click(object sender, RoutedEventArgs e)
    {
        string username = (txt_TenDangNhap.Text ?? string.Empty).Trim();
        string hoTen = (txt_HoTenUser.Text ?? string.Empty).Trim();
        string sdt = (txt_SdtUser.Text ?? string.Empty).Trim();
        string matKhau = pwd_MatKhauUser.Password;
        string vaiTro = (cbo_VaiTroUser.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? UserRoles.NhanVien;
        bool trangThai = chk_TrangThaiUser.IsChecked == true;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(hoTen))
        {
            MessageBox.Show("Vui lòng nhập đầy đủ Tên đăng nhập và Họ tên.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (_maNDDangSua is null && string.IsNullOrWhiteSpace(matKhau))
        {
            MessageBox.Show("Vui lòng nhập mật khẩu (tối thiểu 6 ký tự) khi tạo tài khoản mới.", "Thiếu mật khẩu", MessageBoxButton.OK, MessageBoxImage.Warning);
            pwd_MatKhauUser.Focus();
            return;
        }

        if (!string.IsNullOrWhiteSpace(matKhau) && matKhau.Length < 6)
        {
            MessageBox.Show("Mật khẩu phải có ít nhất 6 ký tự.", "Mật khẩu yếu", MessageBoxButton.OK, MessageBoxImage.Warning);
            pwd_MatKhauUser.Focus();
            return;
        }

        btn_LuuUser.IsEnabled = false;
        try
        {
            CreatedIdResponse res = await ApiClient.Instance.SaveUserAsync(new SaveNguoiDungRequest(
                _maNDDangSua,
                username,
                string.IsNullOrWhiteSpace(matKhau) ? null : matKhau,
                hoTen,
                string.IsNullOrWhiteSpace(sdt) ? null : sdt,
                vaiTro,
                trangThai));

            _maNDDangSua = res.Id;
            pwd_MatKhauUser.Password = string.Empty;
            await TaiDanhSachNguoiDungAsync();

            MessageBox.Show($"Đã lưu tài khoản \"{username}\" ({hoTen}) thành công!", "Lưu tài khoản", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể lưu tài khoản", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_LuuUser.IsEnabled = true;
        }
    }

    private async void btn_TaiUser_Click(object sender, RoutedEventArgs e) => await TaiDanhSachNguoiDungAsync();
    private void btn_TaoMoiUser_Click(object sender, RoutedEventArgs e) => DatLaiFormNguoiDung();

    // ==================== TAB 2: BACKUP & RESTORE SQL SERVER ====================

    private async Task TaiThongTinSqlAsync()
    {
        if (!SessionContext.IsAuthenticated || !SessionContext.IsOwner) return;

        try
        {
            SystemInfoDto info = await ApiClient.Instance.GetSystemInfoAsync();
            lbl_SqlServerName.Text = info.ServerName;
            lbl_SqlDbName.Text = info.DatabaseName;
            lbl_SqlDbSize.Text = $"{info.DatabaseSizeMb:N2} MB";
            lbl_ThuMucBackup.Text = $"Thư mục lưu trên SQL Server: {info.BackupDirectory}";

            dg_DanhSachBackup.ItemsSource = info.BackupFiles.Select(f => new BackupFileRowVM(f)).ToList();

            bd_TrangThaiKetNoi.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F0FDF4"));
            lbl_TrangThaiKetNoi.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#16A34A"));
            lbl_TrangThaiKetNoi.Text = "API & SQL: Đang kết nối";
        }
        catch (Exception ex)
        {
            bd_TrangThaiKetNoi.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FEF2F2"));
            lbl_TrangThaiKetNoi.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#DC2626"));
            lbl_TrangThaiKetNoi.Text = "API & SQL: Lỗi kết nối";
            lbl_ThuMucBackup.Text = $"Lỗi đọc thông tin SQL: {ex.Message}";
        }
    }

    private void TaoTenBackupTuDong()
    {
        txt_TenFileBackup.Text = $"QuanLyThuyHaiSan_{DateTime.Now:yyyyMMdd_HHmmss}.bak";
    }

    private void btn_TaoTenBackup_Click(object sender, RoutedEventArgs e) => TaoTenBackupTuDong();
    private async void btn_TaiThongTinSql_Click(object sender, RoutedEventArgs e) => await TaiThongTinSqlAsync();

    private async void btn_KiemTraKetNoi_Click(object sender, RoutedEventArgs e)
    {
        bool ok = await ApiClient.Instance.CheckHealthAsync();
        if (ok)
        {
            await TaiThongTinSqlAsync();
            MessageBox.Show($"Kết nối tới API ({ApiClient.Instance.BaseUrl}) và SQL Server ({lbl_SqlServerName.Text}) hoạt động ổn định!", "Kiểm tra kết nối", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        else
        {
            MessageBox.Show($"Không thể kết nối tới API ({ApiClient.Instance.BaseUrl}).", "Mất kết nối", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void btn_ThucHienBackup_Click(object sender, RoutedEventArgs e)
    {
        string fileName = (txt_TenFileBackup.Text ?? string.Empty).Trim();
        btn_ThucHienBackup.IsEnabled = false;
        try
        {
            BackupDatabaseResponse res = await ApiClient.Instance.BackupDatabaseAsync(string.IsNullOrWhiteSpace(fileName) ? null : fileName);
            TaoTenBackupTuDong();
            await TaiThongTinSqlAsync();

            MessageBox.Show(
                $"Sao lưu Cơ sở dữ liệu thành công!\n• Tệp: {res.FileName}\n• Dung lượng: {(res.SizeBytes / 1024.0):N1} KB\n• Vị trí: {res.FullPath}",
                "Sao lưu hoàn tất",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể sao lưu CSDL", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_ThucHienBackup.IsEnabled = true;
        }
    }

    private async void btn_ThucHienRestore_Click(object sender, RoutedEventArgs e)
    {
        string path = (txt_DuongDanRestore.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            MessageBox.Show("Vui lòng chọn một bản sao lưu từ danh sách bên dưới hoặc nhập đường dẫn tệp .bak.", "Thiếu tệp phục hồi", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        MessageBoxResult confirm = MessageBox.Show(
            $"CẢNH BÁO QUAN TRỌNG:\n\nBạn sắp phục hồi CSDL QuanLyThuyHaiSan từ tệp:\n{path}\n\nMọi dữ liệu phát sinh sau thời điểm sao lưu này sẽ bị ghi đè hoàn toàn!\nBạn có chắc chắn muốn tiếp tục?",
            "Xác nhận Phục hồi CSDL",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        btn_ThucHienRestore.IsEnabled = false;
        try
        {
            await ApiClient.Instance.RestoreDatabaseAsync(path);
            await KhoDuLieuChung.NapTuApiAsync();
            await TaiDanhSachNguoiDungAsync();
            await TaiThongTinSqlAsync();

            MessageBox.Show("Phục hồi Cơ sở dữ liệu SQL Server thành công và đã đồng bộ lại toàn bộ ứng dụng!", "Phục hồi hoàn tất", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Không thể phục hồi CSDL", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            btn_ThucHienRestore.IsEnabled = true;
        }
    }

    private void dg_DanhSachBackup_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_DanhSachBackup.SelectedItem is BackupFileRowVM row)
        {
            txt_DuongDanRestore.Text = row.FullPath;
        }
    }

    // ==================== TAB 3: CẤU HÌNH CỬA HÀNG & VIETQR ====================

    private void NapCauHinhLenForm()
    {
        _dangNapCauHinh = true;
        try
        {
            CauHinhHeThongDTO cfg = CauHinhHeThongBLL.DocCauHinh();
            txt_CfgTenCuaHang.Text = cfg.TenCuaHang;
            txt_CfgMaSoThue.Text = cfg.MaSoThue;
            txt_CfgSdt.Text = cfg.SoDienThoai;
            txt_CfgDiaChi.Text = cfg.DiaChi;
            txt_CfgMaBin.Text = cfg.MaBinNganHang;
            txt_CfgTenNganHang.Text = cfg.TenNganHang;
            txt_CfgSoTaiKhoan.Text = cfg.SoTaiKhoan;
            txt_CfgChuTaiKhoan.Text = cfg.ChuTaiKhoan;

            NganHangOption? match = DsNganHangVN.FirstOrDefault(b => b.Bin == cfg.MaBinNganHang);
            cbo_NganHangNhanh.SelectedItem = match;
        }
        finally
        {
            _dangNapCauHinh = false;
        }

        CapNhatXemTruocVietQR();
    }

    private void cbo_NganHangNhanh_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_dangNapCauHinh || cbo_NganHangNhanh.SelectedItem is not NganHangOption opt) return;
        txt_CfgMaBin.Text = opt.Bin;
        txt_CfgTenNganHang.Text = opt.Ten;
        CapNhatXemTruocVietQR();
    }

    private void CfgQr_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_dangNapCauHinh || !IsLoaded) return;
        CapNhatXemTruocVietQR();
    }

    private void CapNhatXemTruocVietQR()
    {
        string bin = (txt_CfgMaBin.Text ?? string.Empty).Trim();
        string stk = (txt_CfgSoTaiKhoan.Text ?? string.Empty).Trim();
        string tenNH = (txt_CfgTenNganHang.Text ?? string.Empty).Trim();
        string chuTk = (txt_CfgChuTaiKhoan.Text ?? string.Empty).Trim();

        lbl_PreviewNganHang.Text = string.IsNullOrWhiteSpace(tenNH) ? "—" : tenNH;
        lbl_PreviewSoTk.Text = string.IsNullOrWhiteSpace(stk) ? "STK: —" : $"STK: {stk}";
        lbl_PreviewChuTk.Text = string.IsNullOrWhiteSpace(chuTk) ? "—" : chuTk.ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(bin) || string.IsNullOrWhiteSpace(stk))
        {
            img_QrPreview.Source = null;
            return;
        }

        try
        {
            string payload = VietQRBLL.TaoChuoiVietQR(bin, stk, 100000m, "TEST VIETQR HAI SAN");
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
        string tenCH = (txt_CfgTenCuaHang.Text ?? string.Empty).Trim();
        string bin = (txt_CfgMaBin.Text ?? string.Empty).Trim();
        string tenNH = (txt_CfgTenNganHang.Text ?? string.Empty).Trim();
        string stk = (txt_CfgSoTaiKhoan.Text ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(tenCH) || string.IsNullOrWhiteSpace(bin) || string.IsNullOrWhiteSpace(stk))
        {
            MessageBox.Show("Vui lòng nhập đầy đủ Tên cửa hàng, Mã BIN ngân hàng và Số tài khoản.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        CauHinhHeThongBLL.LuuCauHinh(new CauHinhHeThongDTO
        {
            TenCuaHang = tenCH,
            MaSoThue = (txt_CfgMaSoThue.Text ?? string.Empty).Trim(),
            SoDienThoai = (txt_CfgSdt.Text ?? string.Empty).Trim(),
            DiaChi = (txt_CfgDiaChi.Text ?? string.Empty).Trim(),
            MaBinNganHang = bin,
            TenNganHang = string.IsNullOrWhiteSpace(tenNH) ? bin : tenNH,
            SoTaiKhoan = stk,
            ChuTaiKhoan = (txt_CfgChuTaiKhoan.Text ?? string.Empty).Trim()
        });

        CapNhatXemTruocVietQR();
        MessageBox.Show("Đã lưu cấu hình Cửa hàng & tài khoản VietQR! Các hóa đơn POS và phiếu thu nợ tiếp theo sẽ tự động áp dụng.", "Lưu cấu hình thành công", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void btn_KhoiPhucCauHinh_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("Khôi phục toàn bộ cấu hình Cửa hàng & VietQR về mặc định?", "Khôi phục mặc định", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        CauHinhHeThongBLL.KhoiPhucMacDinh();
        NapCauHinhLenForm();
    }

    private static void ChonComboBoxTag(ComboBox cbo, string tag)
    {
        foreach (object item in cbo.Items)
        {
            if (item is ComboBoxItem cbi && string.Equals(cbi.Tag?.ToString(), tag, StringComparison.OrdinalIgnoreCase))
            {
                cbo.SelectedItem = cbi;
                return;
            }
        }
    }

    private sealed record NganHangOption(string Bin, string Ten)
    {
        public string HienThi => $"{Bin} — {Ten}";
    }

    private sealed class NguoiDungRowVM
    {
        public NguoiDungDto Goc { get; }
        public string MaHienThi => $"ND-{Goc.MaND:D2}";
        public string TenDangNhap => Goc.TenDangNhap;
        public string HoTen => Goc.HoTen;
        public string SoDienThoaiHienThi => string.IsNullOrWhiteSpace(Goc.SoDienThoai) ? "—" : Goc.SoDienThoai;
        public DateTime NgayTao => Goc.NgayTao;

        public string TenVaiTro => Goc.VaiTro == UserRoles.ChuSoHuu ? "Chủ sở hữu" : "Nhân viên";
        public string MauNenVaiTro => Goc.VaiTro == UserRoles.ChuSoHuu ? "#EFF6FF" : "#F0FDF4";
        public string MauChuVaiTro => Goc.VaiTro == UserRoles.ChuSoHuu ? "#0070F4" : "#15803D";

        public string TenTrangThai
        {
            get
            {
                if (!Goc.TrangThai) return "Đã khóa";
                if (Goc.KhoaDenLuc.HasValue && Goc.KhoaDenLuc.Value > DateTime.Now) return "Tạm khóa";
                return "Hoạt động";
            }
        }

        public string MauNenTrangThai => !Goc.TrangThai ? "#FEE2E2" : (Goc.KhoaDenLuc.HasValue && Goc.KhoaDenLuc.Value > DateTime.Now ? "#FEF3C7" : "#DCFCE7");
        public string MauChuTrangThai => !Goc.TrangThai ? "#DC2626" : (Goc.KhoaDenLuc.HasValue && Goc.KhoaDenLuc.Value > DateTime.Now ? "#B45309" : "#15803D");

        public NguoiDungRowVM(NguoiDungDto goc) => Goc = goc;
    }

    private sealed class BackupFileRowVM
    {
        public string FileName { get; }
        public string FullPath { get; }
        public DateTime CreatedAt { get; }
        public string DungLuongHienThi { get; }

        public BackupFileRowVM(BackupFileDto dto)
        {
            FileName = dto.FileName;
            FullPath = dto.FullPath;
            CreatedAt = dto.CreatedAt;
            DungLuongHienThi = dto.SizeBytes >= 1024 * 1024
                ? $"{(dto.SizeBytes / (1024.0 * 1024.0)):N2} MB"
                : $"{(dto.SizeBytes / 1024.0):N1} KB";
        }
    }
}
