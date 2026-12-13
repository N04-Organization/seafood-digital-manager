using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GUI.BLL;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class ucHeThong : UserControl
{
    private static readonly SolidColorBrush ConnGreenBgBrush = TaoBrushDongBang(240, 253, 244);
    private static readonly SolidColorBrush ConnGreenFgBrush = TaoBrushDongBang(22, 163, 74);
    private static readonly SolidColorBrush ConnRedBgBrush = TaoBrushDongBang(254, 242, 242);
    private static readonly SolidColorBrush ConnRedFgBrush = TaoBrushDongBang(220, 38, 38);

    private static SolidColorBrush TaoBrushDongBang(byte r, byte g, byte b)
    {
        SolidColorBrush brush = new(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private List<NguoiDungDto> _dsNguoiDung = new();
    private int? _maNDDangSua;
    private bool _dangNapCauHinh;
    private bool _dangTaiUser;
    private bool _dangTaiSql;
    private bool _dangKiemTraKetNoi;
    private bool _dangBackup;
    private bool _dangRestore;
    private bool _daNapLanDau;
    private readonly DispatcherTimer _qrDebounceTimer;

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
        _qrDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _qrDebounceTimer.Tick += (_, _) =>
        {
            _qrDebounceTimer.Stop();
            CapNhatXemTruocVietQR();
        };
        Unloaded += (_, _) => _qrDebounceTimer.Stop();

        cbo_NganHangNhanh.ItemsSource = DsNganHangVN;
        cbo_NganHangNhanh.DisplayMemberPath = nameof(NganHangOption.HienThi);
        lbl_ApiUrl.Text = ApiClient.Instance.BaseUrl;
        TaoTenBackupTuDong();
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

        _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (tab_HeThong.SelectedItem is TabItem active)
                active.Focus();
            else
                tab_TaiKhoan.Focus();
        });
    }

    // ==================== TAB 1: TÀI KHOẢN & PHÂN QUYỀN ====================

    private async Task TaiDanhSachNguoiDungAsync(int? chonMaND = null)
    {
        if (!SessionContext.IsAuthenticated || !SessionContext.IsOwner || _dangTaiUser) return;

        _dangTaiUser = true;
        try
        {
            _dsNguoiDung = await ApiClient.Instance.GetUsersAsync();
            lbl_KpiTongUser.Text = $"{_dsNguoiDung.Count} tài khoản";
            lbl_KpiUserHoatDong.Text = $"{_dsNguoiDung.Count(x => x.TrangThai)} hoạt động";
            ApDungLocNguoiDung(chonMaND);
        }
        catch (Exception ex)
        {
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
        string locTT = (cbo_LocTrangThaiUser.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ALL";

        IEnumerable<NguoiDungDto> q = _dsNguoiDung;
        if (locTT == "ACTIVE")
        {
            q = q.Where(x => x.TrangThai && (!x.KhoaDenLuc.HasValue || x.KhoaDenLuc.Value <= DateTime.Now));
        }
        else if (locTT == "LOCKED")
        {
            q = q.Where(x => !x.TrangThai || (x.KhoaDenLuc.HasValue && x.KhoaDenLuc.Value > DateTime.Now));
        }

        if (!string.IsNullOrEmpty(kw))
        {
            q = q.Where(x =>
                x.TenDangNhap.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || x.HoTen.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrWhiteSpace(x.SoDienThoai) && x.SoDienThoai.Contains(kw, StringComparison.OrdinalIgnoreCase)));
        }

        List<NguoiDungRowVM> rows = q.Select(x => new NguoiDungRowVM(x)).ToList();
        dg_NguoiDung.ItemsSource = rows;

        int? targetId = chonMaND ?? _maNDDangSua;
        if (targetId.HasValue)
        {
            NguoiDungRowVM? khop = rows.FirstOrDefault(r => r.Goc.MaND == targetId.Value);
            if (khop is not null)
                dg_NguoiDung.SelectedItem = khop;
        }
    }

    private string LayMatKhauDangNhap()
        => pwd_MatKhauUser.Visibility == Visibility.Visible
            ? pwd_MatKhauUser.Password
            : txt_MatKhauUserHien.Text;

    private void DatLaiOAnMatKhau()
    {
        pwd_MatKhauUser.Password = string.Empty;
        txt_MatKhauUserHien.Text = string.Empty;
        txt_MatKhauUserHien.Visibility = Visibility.Collapsed;
        pwd_MatKhauUser.Visibility = Visibility.Visible;
        btn_HienAnMatKhau.Content = "👁";
    }

    private void btn_HienAnMatKhau_Click(object sender, RoutedEventArgs e)
    {
        if (pwd_MatKhauUser.Visibility == Visibility.Visible)
        {
            txt_MatKhauUserHien.Text = pwd_MatKhauUser.Password;
            pwd_MatKhauUser.Visibility = Visibility.Collapsed;
            txt_MatKhauUserHien.Visibility = Visibility.Visible;
            btn_HienAnMatKhau.Content = "🙈";
            FocusControl(txt_MatKhauUserHien);
        }
        else
        {
            pwd_MatKhauUser.Password = txt_MatKhauUserHien.Text;
            txt_MatKhauUserHien.Visibility = Visibility.Collapsed;
            pwd_MatKhauUser.Visibility = Visibility.Visible;
            btn_HienAnMatKhau.Content = "👁";
            pwd_MatKhauUser.Focus();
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
        DatLaiOAnMatKhau();
        lbl_NhanMatKhau.Text = "Mật khẩu * (tối thiểu 6 ký tự)";
        cbo_VaiTroUser.IsEnabled = true;
        chk_TrangThaiUser.IsEnabled = true;
        chk_TrangThaiUser.IsChecked = true;
        ChonComboBoxTag(cbo_VaiTroUser, UserRoles.NhanVien);
        lbl_ThongTinBaoMatUser.Text = "Mật khẩu được mã hóa BCrypt (workFactor=11) trước khi lưu vào SQL Server.";
        FocusControl(txt_TenDangNhap);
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
        DatLaiOAnMatKhau();
        lbl_NhanMatKhau.Text = "Đặt lại mật khẩu mới (để trống nếu giữ nguyên)";
        chk_TrangThaiUser.IsChecked = nd.TrangThai;
        ChonComboBoxTag(cbo_VaiTroUser, nd.VaiTro);

        bool laChinhMinh = SessionContext.CurrentUser?.MaND == nd.MaND;
        cbo_VaiTroUser.IsEnabled = !laChinhMinh;
        chk_TrangThaiUser.IsEnabled = !laChinhMinh;

        if (laChinhMinh)
        {
            lbl_ThongTinBaoMatUser.Text = "Đây là tài khoản Quản trị đang đăng nhập — hệ thống khóa tự hạ quyền hoặc tự vô hiệu hóa để tránh mất quyền truy cập.";
        }
        else
        {
            string khoaInfo = nd.KhoaDenLuc.HasValue && nd.KhoaDenLuc.Value > DateTime.Now
                ? $"Đang tạm khóa đến {nd.KhoaDenLuc.Value:HH:mm dd/MM} (sai {nd.SoLanDangNhapSai} lần). Lưu với 'Đang hoạt động' để mở khóa ngay."
                : $"Số lần đăng nhập sai gần đây: {nd.SoLanDangNhapSai}. {(nd.BatBuocDoiMatKhau ? "Đang yêu cầu đổi mật khẩu." : "Trạng thái bình thường.")}";
            lbl_ThongTinBaoMatUser.Text = khoaInfo;
        }
    }

    private async void btn_LuuUser_Click(object sender, RoutedEventArgs e)
    {
        string username = (txt_TenDangNhap.Text ?? string.Empty).Trim();
        string hoTen = (txt_HoTenUser.Text ?? string.Empty).Trim();
        string sdt = (txt_SdtUser.Text ?? string.Empty).Trim();
        string matKhau = LayMatKhauDangNhap();
        string vaiTro = (cbo_VaiTroUser.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? UserRoles.NhanVien;
        bool trangThai = chk_TrangThaiUser.IsChecked == true;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(hoTen))
        {
            MessageBox.Show("Vui lòng nhập đầy đủ Tên đăng nhập và Họ tên.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(string.IsNullOrWhiteSpace(username) ? txt_TenDangNhap : txt_HoTenUser);
            return;
        }

        if (_maNDDangSua is null && (username.Length < 3 || !username.All(LaKyTuUsernameHopLe)))
        {
            MessageBox.Show("Tên đăng nhập phải từ 3–40 ký tự, chỉ gồm chữ không dấu, số, dấu chấm (.), gạch dưới (_) hoặc gạch ngang (-).",
                "Tên đăng nhập không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_TenDangNhap);
            return;
        }

        if (!string.IsNullOrEmpty(sdt) && (sdt.Length < 9 || sdt.Length > 15 || !sdt.All(char.IsDigit)))
        {
            MessageBox.Show("Số điện thoại phải gồm từ 9 đến 15 chữ số.", "Số điện thoại không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_SdtUser);
            return;
        }

        if (_maNDDangSua == SessionContext.CurrentUser?.MaND && (!trangThai || vaiTro != UserRoles.ChuSoHuu))
        {
            MessageBox.Show("Không thể tự khóa hoặc tự hạ quyền tài khoản Quản trị đang đăng nhập!",
                "Bảo vệ tài khoản Admin", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (_maNDDangSua is null && string.IsNullOrWhiteSpace(matKhau))
        {
            MessageBox.Show("Vui lòng nhập mật khẩu (tối thiểu 6 ký tự) khi tạo tài khoản mới.", "Thiếu mật khẩu", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusOAnMatKhau();
            return;
        }

        if (!string.IsNullOrWhiteSpace(matKhau) && matKhau.Length < 6)
        {
            MessageBox.Show("Mật khẩu phải có ít nhất 6 ký tự.", "Mật khẩu yếu", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusOAnMatKhau();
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
            DatLaiOAnMatKhau();
            await TaiDanhSachNguoiDungAsync(chonMaND: res.Id);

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

    private void FocusOAnMatKhau()
    {
        if (pwd_MatKhauUser.Visibility == Visibility.Visible) pwd_MatKhauUser.Focus();
        else FocusControl(txt_MatKhauUserHien);
    }

    private static bool LaKyTuUsernameHopLe(char ch)
        => (ch >= 'a' && ch <= 'z')
        || (ch >= 'A' && ch <= 'Z')
        || (ch >= '0' && ch <= '9')
        || ch is '.' or '_' or '-';

    private void TenDangNhap_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        if (!e.Text.All(LaKyTuUsernameHopLe))
            e.Handled = true;
    }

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

    private void txt_TimUser_TextChanged(object sender, TextChangedEventArgs e)
    {
        lbl_PlaceholderTimUser.Visibility = string.IsNullOrEmpty(txt_TimUser.Text) ? Visibility.Visible : Visibility.Collapsed;
        ApDungLocNguoiDung();
    }

    private void cbo_LocTrangThaiUser_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) ApDungLocNguoiDung();
    }

    private async void btn_TaiUser_Click(object sender, RoutedEventArgs e) => await TaiDanhSachNguoiDungAsync(_maNDDangSua);
    private void btn_TaoMoiUser_Click(object sender, RoutedEventArgs e) => DatLaiFormNguoiDung();

    // ==================== TAB 2: BACKUP & RESTORE SQL SERVER ====================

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
            lbl_ThuMucBackup.Text = $"Thư mục lưu trên SQL Server: {info.BackupDirectory}";

            List<BackupFileRowVM> rows = info.BackupFiles.Select(f => new BackupFileRowVM(f)).ToList();
            dg_DanhSachBackup.ItemsSource = rows;
            if (rows.Count > 0) dg_DanhSachBackup.SelectedIndex = 0;

            bd_TrangThaiKetNoi.Background = ConnGreenBgBrush;
            lbl_TrangThaiKetNoi.Foreground = ConnGreenFgBrush;
            lbl_TrangThaiKetNoi.Text = "API & SQL: Đang kết nối";
        }
        catch (Exception ex)
        {
            bd_TrangThaiKetNoi.Background = ConnRedBgBrush;
            lbl_TrangThaiKetNoi.Foreground = ConnRedFgBrush;
            lbl_TrangThaiKetNoi.Text = "API & SQL: Lỗi kết nối";
            lbl_ThuMucBackup.Text = $"Lỗi đọc thông tin SQL: {ex.Message}";
        }
        finally
        {
            btn_TaiThongTinSql.IsEnabled = true;
            _dangTaiSql = false;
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
        if (_dangKiemTraKetNoi) return;
        _dangKiemTraKetNoi = true;
        btn_KiemTraKetNoi.IsEnabled = false;
        try
        {
            bool ok = await ApiClient.Instance.CheckHealthAsync();
            if (ok)
            {
                await TaiThongTinSqlAsync();
                MessageBox.Show($"Kết nối tới API ({ApiClient.Instance.BaseUrl}) và SQL Server ({lbl_SqlServerName.Text}) hoạt động ổn định!", "Kiểm tra kết nối", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                bd_TrangThaiKetNoi.Background = ConnRedBgBrush;
                lbl_TrangThaiKetNoi.Foreground = ConnRedFgBrush;
                lbl_TrangThaiKetNoi.Text = "API & SQL: Mất kết nối";
                MessageBox.Show($"Không thể kết nối tới API ({ApiClient.Instance.BaseUrl}).", "Mất kết nối", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        finally
        {
            btn_KiemTraKetNoi.IsEnabled = true;
            _dangKiemTraKetNoi = false;
        }
    }

    private async void btn_ThucHienBackup_Click(object sender, RoutedEventArgs e)
    {
        if (_dangBackup) return;

        string fileName = (txt_TenFileBackup.Text ?? string.Empty).Trim();
        if (!string.IsNullOrEmpty(fileName))
        {
            if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || fileName.Contains('/') || fileName.Contains('\\'))
            {
                MessageBox.Show("Tên tệp sao lưu chứa ký tự không hợp lệ (chỉ nhập tên tệp, không nhập đường dẫn).", "Tên tệp không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
                FocusControl(txt_TenFileBackup);
                return;
            }
            if (!fileName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            {
                fileName += ".bak";
                txt_TenFileBackup.Text = fileName;
            }
        }

        _dangBackup = true;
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
            _dangBackup = false;
        }
    }

    private async void btn_ThucHienRestore_Click(object sender, RoutedEventArgs e)
    {
        if (_dangRestore) return;

        string path = (txt_DuongDanRestore.Text ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            MessageBox.Show("Vui lòng chọn một bản sao lưu từ danh sách bên dưới hoặc nhập đường dẫn tệp .bak.", "Thiếu tệp phục hồi", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_DuongDanRestore);
            return;
        }

        if (!path.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show("Đường dẫn tệp phục hồi phải là tệp sao lưu SQL Server có đuôi .bak.", "Định dạng không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_DuongDanRestore);
            return;
        }

        MessageBoxResult confirm = MessageBox.Show(
            $"CẢNH BÁO QUAN TRỌNG:\n\nBạn sắp phục hồi CSDL QuanLyThuyHaiSan từ tệp:\n{path}\n\nMọi dữ liệu phát sinh sau thời điểm sao lưu này sẽ bị ghi đè hoàn toàn!\nBạn có chắc chắn muốn tiếp tục?",
            "Xác nhận Phục hồi CSDL",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        _dangRestore = true;
        btn_ThucHienRestore.IsEnabled = false;
        try
        {
            await ApiClient.Instance.RestoreDatabaseAsync(path);
            await KhoDuLieuChung.NapTuApiAsync();
            await TaiDanhSachNguoiDungAsync(_maNDDangSua);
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
            _dangRestore = false;
        }
    }

    private void dg_DanhSachBackup_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (dg_DanhSachBackup.SelectedItem is BackupFileRowVM row)
            txt_DuongDanRestore.Text = row.FullPath;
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

        _qrDebounceTimer.Stop();
        CapNhatXemTruocVietQR();
    }

    private void cbo_NganHangNhanh_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_dangNapCauHinh || cbo_NganHangNhanh.SelectedItem is not NganHangOption opt) return;
        txt_CfgMaBin.Text = opt.Bin;
        txt_CfgTenNganHang.Text = opt.Ten;
        _qrDebounceTimer.Stop();
        CapNhatXemTruocVietQR();
    }

    private void CfgQr_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_dangNapCauHinh || !IsLoaded) return;
        _qrDebounceTimer.Stop();
        _qrDebounceTimer.Start();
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

        if (string.IsNullOrWhiteSpace(tenCH))
        {
            MessageBox.Show("Vui lòng nhập Tên cửa hàng / Đơn vị.", "Thiếu thông tin", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_CfgTenCuaHang);
            return;
        }

        if (bin.Length != 6 || !bin.All(char.IsDigit))
        {
            MessageBox.Show("Mã BIN ngân hàng chuẩn NAPAS 247 phải gồm đúng 6 chữ số (ví dụ: 970423).", "Mã BIN không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_CfgMaBin);
            return;
        }

        if (stk.Length < 6 || stk.Length > 24 || !stk.All(char.IsDigit))
        {
            MessageBox.Show("Số tài khoản nhận tiền phải gồm 6–24 chữ số.", "Số tài khoản không hợp lệ", MessageBoxButton.OK, MessageBoxImage.Warning);
            FocusControl(txt_CfgSoTaiKhoan);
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

    // ==================== ĐIỀU HƯỚNG BÀN PHÍM 4 CHIỀU ====================

    private static void FocusControl(Control ctrl)
    {
        ctrl.Focus();
        if (ctrl is TextBox tb)
            tb.CaretIndex = tb.Text.Length;
    }

    private static Control? TimControlHopLe(Control[] list, int curIdx, int step)
    {
        for (int i = curIdx + step; i >= 0 && i < list.Length; i += step)
        {
            if (list[i].IsEnabled && list[i].IsVisible)
                return list[i];
        }
        return null;
    }

    private static void FocusDataGridRow(DataGrid grid, int index)
    {
        if (grid.Items.Count == 0) return;
        index = Math.Clamp(index, 0, grid.Items.Count - 1);
        grid.SelectedIndex = index;
        grid.ScrollIntoView(grid.Items[index]);
        DataGridRow? row = grid.ItemContainerGenerator.ContainerFromIndex(index) as DataGridRow;
        if (row is null)
        {
            grid.UpdateLayout();
            row = grid.ItemContainerGenerator.ContainerFromIndex(index) as DataGridRow;
        }
        if (row is not null)
            row.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        else
            grid.Focus();
    }

    private static bool FocusControlNgang(Control[] row, int curIdx, Key key)
    {
        if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
        {
            if (key == Key.Left && tb.CaretIndex > 0) return false;
            if (key == Key.Right && tb.CaretIndex < tb.Text.Length) return false;
        }

        Control? ke = TimControlHopLe(row, curIdx, key == Key.Left ? -1 : 1);
        if (ke is not null)
            FocusControl(ke);
        return true;
    }

    private Control MatKhauControlHienTai
        => pwd_MatKhauUser.Visibility == Visibility.Visible ? pwd_MatKhauUser : txt_MatKhauUserHien;

    private void FocusNoiDungDauTabHienTai()
    {
        if (tab_HeThong.SelectedItem == tab_TaiKhoan) btn_TaiUser.Focus();
        else if (tab_HeThong.SelectedItem == tab_BackupRestore) btn_KiemTraKetNoi.Focus();
        else if (tab_HeThong.SelectedItem == tab_CauHinh) FocusControl(txt_CfgTenCuaHang);
    }

    private void UcHeThong_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        ComboBox? openCombo = cbo_LocTrangThaiUser.IsDropDownOpen ? cbo_LocTrangThaiUser
                            : cbo_VaiTroUser.IsDropDownOpen ? cbo_VaiTroUser
                            : cbo_NganHangNhanh.IsDropDownOpen ? cbo_NganHangNhanh
                            : null;
        if (openCombo is not null)
        {
            if (e.Key is Key.Down or Key.Up && openCombo.Items.Count > 0)
            {
                int count = openCombo.Items.Count;
                int cur = Keyboard.FocusedElement is ComboBoxItem fi
                    ? openCombo.ItemContainerGenerator.IndexFromContainer(fi)
                    : Math.Max(0, openCombo.SelectedIndex);
                if (cur < 0) cur = Math.Max(0, openCombo.SelectedIndex);
                int next = e.Key == Key.Down ? (cur + 1) % count : (cur - 1 + count) % count;
                if (openCombo.ItemContainerGenerator.ContainerFromIndex(next) is ComboBoxItem ni)
                {
                    ni.BringIntoView();
                    ni.Focus();
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Enter)
            {
                if (Keyboard.FocusedElement is ComboBoxItem fi)
                {
                    int idx = openCombo.ItemContainerGenerator.IndexFromContainer(fi);
                    if (idx >= 0) openCombo.SelectedIndex = idx;
                }
                openCombo.IsDropDownOpen = false;
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                Control[] row = openCombo == cbo_LocTrangThaiUser
                    ? [txt_TimUser, cbo_LocTrangThaiUser]
                    : openCombo == cbo_VaiTroUser
                        ? [cbo_VaiTroUser, txt_SdtUser]
                        : [cbo_NganHangNhanh];
                int idx = Array.IndexOf(row, openCombo);
                Control? target = TimControlHopLe(row, idx, e.Key == Key.Left ? -1 : 1);
                if (target is not null)
                {
                    openCombo.IsDropDownOpen = false;
                    _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, () => FocusControl(target));
                    e.Handled = true;
                }
            }
            return;
        }

        if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter))
            return;

        // 1. Thanh TabHeader
        TabItem[] tabs = [tab_TaiKhoan, tab_BackupRestore, tab_CauHinh];
        int tabIdx = Array.FindIndex(tabs, t => t.IsFocused);
        if (tabIdx >= 0)
        {
            if (e.Key == Key.Left && tabIdx > 0)
            {
                tab_HeThong.SelectedIndex = tabIdx - 1;
                tabs[tabIdx - 1].Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Right && tabIdx < tabs.Length - 1)
            {
                tab_HeThong.SelectedIndex = tabIdx + 1;
                tabs[tabIdx + 1].Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Down)
            {
                FocusNoiDungDauTabHienTai();
                e.Handled = true;
            }
            return;
        }

        // 2. Điều hướng theo Tab đang mở
        if (tab_HeThong.SelectedItem == tab_TaiKhoan)
        {
            XuLyPhimTabTaiKhoan(e);
            if (e.Handled) return;
        }
        else if (tab_HeThong.SelectedItem == tab_BackupRestore)
        {
            XuLyPhimTabBackup(e);
            if (e.Handled) return;
        }
        else if (tab_HeThong.SelectedItem == tab_CauHinh)
        {
            XuLyPhimTabCauHinh(e);
            if (e.Handled) return;
        }

        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down && Keyboard.FocusedElement is not TextBox and not PasswordBox)
        {
            FocusNoiDungDauTabHienTai();
            e.Handled = true;
        }
    }

    private void XuLyPhimTabTaiKhoan(KeyEventArgs e)
    {
        // Cột Trái Row 0: [btn_TaiUser, btn_TaoMoiUser]
        Control[] topBtns = [btn_TaiUser, btn_TaoMoiUser];
        int tbIdx = Array.FindIndex(topBtns, c => c.IsKeyboardFocusWithin);
        if (tbIdx >= 0)
        {
            if (e.Key == Key.Up) { tab_TaiKhoan.Focus(); e.Handled = true; }
            else if (e.Key == Key.Down) { FocusControl(txt_TimUser); e.Handled = true; }
            else if (e.Key is Key.Left or Key.Right)
            {
                Control? ke = TimControlHopLe(topBtns, tbIdx, e.Key == Key.Left ? -1 : 1);
                if (ke is not null) { FocusControl(ke); e.Handled = true; }
                else if (e.Key == Key.Right)
                {
                    FocusControl(!txt_TenDangNhap.IsReadOnly ? txt_TenDangNhap : txt_HoTenUser);
                    e.Handled = true;
                }
            }
            return;
        }

        // Cột Trái Row 1: [txt_TimUser, cbo_LocTrangThaiUser]
        Control[] filterRow = [txt_TimUser, cbo_LocTrangThaiUser];
        int fIdx = Array.FindIndex(filterRow, c => c.IsKeyboardFocusWithin);
        if (fIdx >= 0)
        {
            if (e.Key == Key.Up) { btn_TaiUser.Focus(); e.Handled = true; }
            else if (e.Key == Key.Down && dg_NguoiDung.Items.Count > 0)
            {
                FocusDataGridRow(dg_NguoiDung, Math.Max(0, dg_NguoiDung.SelectedIndex));
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                {
                    if (e.Key == Key.Left && tb.CaretIndex > 0) return;
                    if (e.Key == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                }
                Control? ke = TimControlHopLe(filterRow, fIdx, e.Key == Key.Left ? -1 : 1);
                if (ke is not null) { FocusControl(ke); e.Handled = true; }
                else if (e.Key == Key.Right) { FocusControl(txt_HoTenUser); e.Handled = true; }
            }
            else if (e.Key == Key.Enter && filterRow[fIdx] is ComboBox combo)
            {
                combo.IsDropDownOpen = true;
                e.Handled = true;
            }
            return;
        }

        // Cột Trái Row 2: dg_NguoiDung
        if (dg_NguoiDung.IsKeyboardFocusWithin)
        {
            int cur = dg_NguoiDung.SelectedIndex;
            if (e.Key == Key.Up)
            {
                if (cur > 0) FocusDataGridRow(dg_NguoiDung, cur - 1);
                else FocusControl(txt_TimUser);
                e.Handled = true;
            }
            else if (e.Key == Key.Down && cur < dg_NguoiDung.Items.Count - 1)
            {
                FocusDataGridRow(dg_NguoiDung, cur + 1);
                e.Handled = true;
            }
            else if (e.Key is Key.Right or Key.Enter)
            {
                FocusControl(txt_HoTenUser);
                e.Handled = true;
            }
            return;
        }

        // Cột Phải: Form Tài khoản
        if (txt_TenDangNhap.IsKeyboardFocusWithin)
        {
            if (e.Key == Key.Up) { tab_TaiKhoan.Focus(); e.Handled = true; }
            else if (e.Key == Key.Down) { FocusControl(txt_HoTenUser); e.Handled = true; }
            else if (e.Key == Key.Left && (txt_TenDangNhap.IsReadOnly || txt_TenDangNhap.CaretIndex == 0))
            {
                btn_TaoMoiUser.Focus();
                e.Handled = true;
            }
            return;
        }

        if (txt_HoTenUser.IsKeyboardFocusWithin)
        {
            if (e.Key == Key.Up) { FocusControl(txt_TenDangNhap); e.Handled = true; }
            else if (e.Key == Key.Down)
            {
                FocusControl(cbo_VaiTroUser.IsEnabled ? (Control)cbo_VaiTroUser : txt_SdtUser);
                e.Handled = true;
            }
            else if (e.Key == Key.Left && txt_HoTenUser.CaretIndex == 0)
            {
                if (dg_NguoiDung.Items.Count > 0) FocusDataGridRow(dg_NguoiDung, Math.Max(0, dg_NguoiDung.SelectedIndex));
                else FocusControl(cbo_LocTrangThaiUser);
                e.Handled = true;
            }
            return;
        }

        Control[] roleSdtRow = [cbo_VaiTroUser, txt_SdtUser];
        int rsIdx = Array.FindIndex(roleSdtRow, c => c.IsKeyboardFocusWithin);
        if (rsIdx >= 0)
        {
            if (e.Key == Key.Up) { FocusControl(txt_HoTenUser); e.Handled = true; }
            else if (e.Key == Key.Down) { FocusControl(MatKhauControlHienTai); e.Handled = true; }
            else if (e.Key is Key.Left or Key.Right)
            {
                if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                {
                    if (e.Key == Key.Left && tb.CaretIndex > 0) return;
                    if (e.Key == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                }
                Control? ke = TimControlHopLe(roleSdtRow, rsIdx, e.Key == Key.Left ? -1 : 1);
                if (ke is not null) { FocusControl(ke); e.Handled = true; }
                else if (e.Key == Key.Left)
                {
                    if (dg_NguoiDung.Items.Count > 0) FocusDataGridRow(dg_NguoiDung, Math.Max(0, dg_NguoiDung.SelectedIndex));
                    else FocusControl(cbo_LocTrangThaiUser);
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Enter && roleSdtRow[rsIdx] is ComboBox combo)
            {
                combo.IsDropDownOpen = true;
                e.Handled = true;
            }
            return;
        }

        Control[] pwdRow = [MatKhauControlHienTai, btn_HienAnMatKhau];
        int pwIdx = Array.FindIndex(pwdRow, c => c.IsKeyboardFocusWithin);
        if (pwIdx >= 0)
        {
            if (e.Key == Key.Up)
            {
                FocusControl(cbo_VaiTroUser.IsEnabled ? (Control)cbo_VaiTroUser : txt_SdtUser);
                e.Handled = true;
            }
            else if (e.Key == Key.Down)
            {
                FocusControl(chk_TrangThaiUser.IsEnabled ? (Control)chk_TrangThaiUser : btn_LuuUser);
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                if (Keyboard.FocusedElement is TextBox tb && !tb.IsReadOnly)
                {
                    if (e.Key == Key.Left && tb.CaretIndex > 0) return;
                    if (e.Key == Key.Right && tb.CaretIndex < tb.Text.Length) return;
                }
                Control? ke = TimControlHopLe(pwdRow, pwIdx, e.Key == Key.Left ? -1 : 1);
                if (ke is not null) { FocusControl(ke); e.Handled = true; }
                else if (e.Key == Key.Left)
                {
                    if (dg_NguoiDung.Items.Count > 0) FocusDataGridRow(dg_NguoiDung, Math.Max(0, dg_NguoiDung.SelectedIndex));
                    else FocusControl(txt_TimUser);
                    e.Handled = true;
                }
            }
            return;
        }

        if (chk_TrangThaiUser.IsKeyboardFocusWithin)
        {
            if (e.Key == Key.Up) { FocusControl(MatKhauControlHienTai); e.Handled = true; }
            else if (e.Key == Key.Down) { btn_LuuUser.Focus(); e.Handled = true; }
            else if (e.Key == Key.Left)
            {
                if (dg_NguoiDung.Items.Count > 0) FocusDataGridRow(dg_NguoiDung, Math.Max(0, dg_NguoiDung.SelectedIndex));
                else FocusControl(txt_TimUser);
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                chk_TrangThaiUser.IsChecked = !(chk_TrangThaiUser.IsChecked == true);
                e.Handled = true;
            }
            return;
        }

        Control[] formBtns = [btn_NhapMoiUser, btn_LuuUser];
        int fbIdx = Array.FindIndex(formBtns, c => c.IsKeyboardFocusWithin);
        if (fbIdx >= 0)
        {
            if (e.Key == Key.Up)
            {
                FocusControl(chk_TrangThaiUser.IsEnabled ? (Control)chk_TrangThaiUser : MatKhauControlHienTai);
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                Control? ke = TimControlHopLe(formBtns, fbIdx, e.Key == Key.Left ? -1 : 1);
                if (ke is not null) { FocusControl(ke); e.Handled = true; }
                else if (e.Key == Key.Left)
                {
                    if (dg_NguoiDung.Items.Count > 0) FocusDataGridRow(dg_NguoiDung, Math.Max(0, dg_NguoiDung.SelectedIndex));
                    else FocusControl(txt_TimUser);
                    e.Handled = true;
                }
            }
        }
    }

    private void XuLyPhimTabBackup(KeyEventArgs e)
    {
        Control[] topRow = [btn_KiemTraKetNoi, btn_TaiThongTinSql];
        int tIdx = Array.FindIndex(topRow, c => c.IsKeyboardFocusWithin);
        if (tIdx >= 0)
        {
            if (e.Key == Key.Up) { tab_BackupRestore.Focus(); e.Handled = true; }
            else if (e.Key == Key.Down)
            {
                FocusControl(tIdx == 0 ? txt_TenFileBackup : txt_DuongDanRestore);
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                if (FocusControlNgang(topRow, tIdx, e.Key)) e.Handled = true;
            }
            return;
        }

        Control[] midInputs = [txt_TenFileBackup, btn_TaoTenBackup, txt_DuongDanRestore];
        int mIdx = Array.FindIndex(midInputs, c => c.IsKeyboardFocusWithin);
        if (mIdx >= 0)
        {
            if (e.Key == Key.Up)
            {
                (mIdx <= 1 ? btn_KiemTraKetNoi : btn_TaiThongTinSql).Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Down)
            {
                (mIdx <= 1 ? btn_ThucHienBackup : btn_ThucHienRestore).Focus();
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                if (FocusControlNgang(midInputs, mIdx, e.Key)) e.Handled = true;
            }
            return;
        }

        Control[] actionRow = [btn_ThucHienBackup, btn_ThucHienRestore];
        int aIdx = Array.FindIndex(actionRow, c => c.IsKeyboardFocusWithin);
        if (aIdx >= 0)
        {
            if (e.Key == Key.Up)
            {
                FocusControl(aIdx == 0 ? txt_TenFileBackup : txt_DuongDanRestore);
                e.Handled = true;
            }
            else if (e.Key == Key.Down && dg_DanhSachBackup.Items.Count > 0)
            {
                FocusDataGridRow(dg_DanhSachBackup, Math.Max(0, dg_DanhSachBackup.SelectedIndex));
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                if (FocusControlNgang(actionRow, aIdx, e.Key)) e.Handled = true;
            }
            return;
        }

        if (dg_DanhSachBackup.IsKeyboardFocusWithin)
        {
            int cur = dg_DanhSachBackup.SelectedIndex;
            if (e.Key == Key.Up)
            {
                if (cur > 0) FocusDataGridRow(dg_DanhSachBackup, cur - 1);
                else btn_ThucHienBackup.Focus();
                e.Handled = true;
            }
            else if (e.Key == Key.Down && cur < dg_DanhSachBackup.Items.Count - 1)
            {
                FocusDataGridRow(dg_DanhSachBackup, cur + 1);
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                btn_ThucHienRestore.Focus();
                e.Handled = true;
            }
        }
    }

    private void XuLyPhimTabCauHinh(KeyEventArgs e)
    {
        Control[][] rows =
        [
            [txt_CfgTenCuaHang, txt_CfgMaSoThue],
            [txt_CfgSdt, txt_CfgDiaChi],
            [cbo_NganHangNhanh],
            [txt_CfgMaBin, txt_CfgTenNganHang],
            [txt_CfgSoTaiKhoan, txt_CfgChuTaiKhoan],
            [btn_KhoiPhucCauHinh, btn_LuuCauHinh]
        ];

        for (int r = 0; r < rows.Length; r++)
        {
            int c = Array.FindIndex(rows[r], ctrl => ctrl.IsKeyboardFocusWithin);
            if (c < 0) continue;

            if (e.Key == Key.Up)
            {
                if (r == 0) tab_CauHinh.Focus();
                else
                {
                    Control[] prevRow = rows[r - 1];
                    FocusControl(prevRow[Math.Min(c, prevRow.Length - 1)]);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.Down && r < rows.Length - 1)
            {
                Control[] nextRow = rows[r + 1];
                FocusControl(nextRow[Math.Min(c, nextRow.Length - 1)]);
                e.Handled = true;
            }
            else if (e.Key is Key.Left or Key.Right)
            {
                if (FocusControlNgang(rows[r], c, e.Key)) e.Handled = true;
            }
            else if (e.Key == Key.Enter && rows[r][c] is ComboBox combo)
            {
                combo.IsDropDownOpen = true;
                e.Handled = true;
            }
            return;
        }
    }

    // ==================== VIEW MODELS ====================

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
