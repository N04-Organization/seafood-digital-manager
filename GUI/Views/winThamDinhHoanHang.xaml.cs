using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using GUI.DTO;
using Seafood.Shared.Contracts;

namespace GUI.Views;

public partial class winThamDinhHoanHang : Window
{
    private readonly ObservableCollection<DongThamDinhHoanVM> _dsDongHoan = new();
    private readonly List<MatHangDTO> _dsMaThanhLy;

    public List<XuLyHangHoanItemRequest> KetQuaXuLy { get; private set; } = new();
    public string HuongXuLyDaChon { get; private set; } = string.Empty;
    public string GhiChuThamDinh => txt_GhiChuThamDinh.Text.Trim();
    public bool LaTuChoiNghiemThu { get; private set; }

    public winThamDinhHoanHang(
        ChoDuyetHoanHangDTO donHoan,
        IReadOnlyList<ChiTietHoaDonDto> dongHoan,
        IEnumerable<MatHangDTO>? dsMaThanhLy = null,
        bool choPhepTuChoiTrongPopup = true)
    {
        InitializeComponent();

        btn_TuChoiNghiemThu.Visibility = choPhepTuChoiTrongPopup ? Visibility.Visible : Visibility.Collapsed;
        lbl_GhiChuThamDinh.Text = choPhepTuChoiTrongPopup
            ? "Ghi chú thẩm định / Lý do từ chối nghiệm thu:"
            : "Ghi chú thẩm định:";

        lbl_ThongTinHoaDon.Text = $"{donHoan.MaHoaDon} • {donHoan.TenKhachHang} ({donHoan.SoLuongHoanHienThi})";
        lbl_ChiTietSanPham.Text = $"Tổng thực nhận: {donHoan.GiaTriDuKien:N0} VNĐ • Số mặt hàng hoàn: {dongHoan.Count}";
        lbl_LyDoHoan.Text = donHoan.LyDoHoan;

        // Chỉ hiển thị mặt hàng phân loại Thanh lý (loại bỏ hàng Tươi sống)
        _dsMaThanhLy = (dsMaThanhLy ?? Array.Empty<MatHangDTO>())
            .Where(m => m.LaHangThanhLy)
            .OrderBy(m => m.MaSKU)
            .ToList();

        int? maDichMacDinh = _dsMaThanhLy.FirstOrDefault()?.MaMH;
        foreach (ChiTietHoaDonDto ct in dongHoan)
        {
            _dsDongHoan.Add(new DongThamDinhHoanVM(ct, _dsMaThanhLy, maDichMacDinh));
        }

        dg_DongHoan.ItemsSource = _dsDongHoan;

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                DialogResult = false;
                e.Handled = true;
            }
        };
    }

    private void btn_XacNhanThamDinh_Click(object sender, RoutedEventArgs e)
    {
        LaTuChoiNghiemThu = false;
        string? ghiChu = string.IsNullOrWhiteSpace(txt_GhiChuThamDinh.Text) ? null : txt_GhiChuThamDinh.Text.Trim();
        List<XuLyHangHoanItemRequest> ketQua = new();
        List<string> tomTat = new();

        foreach (DongThamDinhHoanVM row in _dsDongHoan)
        {
            if (row.HuongXuLy == 2 && !row.MaMHDich.HasValue)
            {
                MessageBox.Show(
                    $"Mặt hàng '{row.TenMH}' đang chọn Hạ cấp thanh lý nhưng chưa chọn mã thanh lý đích!",
                    "Thiếu mã thanh lý đích",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            ketQua.Add(new XuLyHangHoanItemRequest(
                row.MaCTHD,
                row.SoLuongHoan,
                row.HuongXuLy,
                row.HuongXuLy == 2 ? row.MaMHDich : null,
                ghiChu));

            string tenHuong = row.HuongXuLy switch
            {
                1 => "Tái nhập kho",
                2 => $"Chuyển sang {_dsMaThanhLy.FirstOrDefault(m => m.MaMH == row.MaMHDich)?.TenMH ?? "mã thanh lý"}",
                _ => "Xuất hủy hao hụt"
            };
            tomTat.Add($"• {row.TenMH} ({row.SoLuongHoan:0.###} kg): {tenHuong}");
        }

        KetQuaXuLy = ketQua;
        HuongXuLyDaChon = string.Join("\n", tomTat);
        DialogResult = true;
    }

    private void btn_TuChoiNghiemThu_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(txt_GhiChuThamDinh.Text))
        {
            MessageBox.Show("Vui lòng nhập lý do từ chối nghiệm thu vào ô ghi chú.", "Thiếu lý do", MessageBoxButton.OK, MessageBoxImage.Warning);
            txt_GhiChuThamDinh.Focus();
            return;
        }

        LaTuChoiNghiemThu = true;
        DialogResult = true;
    }

    private void btn_HuyBo_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}

public sealed record HuongXuLyOption(byte Ma, string Ten);

public sealed class DongThamDinhHoanVM : INotifyPropertyChanged
{
    public static readonly IReadOnlyList<HuongXuLyOption> DanhSachHuongMacDinh =
    [
        new(1, "1. Tái nhập kho"),
        new(2, "2. Hạ cấp thanh lý"),
        new(3, "3. Xuất hủy hao hụt")
    ];

    private byte _huongXuLy = 1;
    private int? _maMHDich;
    private readonly int? _maDichMacDinh;

    public long MaCTHD { get; }
    public string TenMH { get; }
    public decimal SoLuongHoan { get; }
    public string SoLuongHoanHienThi => $"{SoLuongHoan:0.###} kg";
    public IReadOnlyList<HuongXuLyOption> DsHuongXuLy => DanhSachHuongMacDinh;
    public IReadOnlyList<MatHangDTO> DsMaThanhLy { get; }

    public byte HuongXuLy
    {
        get => _huongXuLy;
        set
        {
            if (_huongXuLy == value) return;
            _huongXuLy = value;
            MaMHDich = _huongXuLy == 2 ? (_maMHDich ?? _maDichMacDinh) : null;
            OnPropertyChanged();
            OnPropertyChanged(nameof(LaHaCapThanhLy));
            OnPropertyChanged(nameof(HienChonThanhLy));
        }
    }

    public bool LaHaCapThanhLy => _huongXuLy == 2;
    public Visibility HienChonThanhLy => _huongXuLy == 2 ? Visibility.Visible : Visibility.Collapsed;

    public int? MaMHDich
    {
        get => _maMHDich;
        set
        {
            if (_maMHDich == value) return;
            _maMHDich = value;
            OnPropertyChanged();
        }
    }

    public DongThamDinhHoanVM(ChiTietHoaDonDto ct, IReadOnlyList<MatHangDTO> dsMaThanhLy, int? maDichMacDinh)
    {
        MaCTHD = ct.MaCTHD;
        TenMH = ct.TenMH;
        SoLuongHoan = ct.SoLuongHoan;
        DsMaThanhLy = dsMaThanhLy;
        _maDichMacDinh = maDichMacDinh;
        _maMHDich = null;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
