using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;

namespace GUI.DTO;

public class SanPhamPOSDTO : INotifyPropertyChanged
{
    private bool _dangCheDoBanSi;

    public int MaMH { get; set; }
    public string MaSKU { get; set; } = string.Empty;
    public string TenSKU { get; set; } = string.Empty;
    public int MaNhomId { get; set; }
    public string MaNhom { get; set; } = string.Empty;
    public string TenNhom { get; set; } = string.Empty;
    public decimal? NguongKgGiaSi { get; set; }
    public decimal PhanTramGiamGiaNhom { get; set; }
    public decimal GiaThuMua { get; set; }
    public decimal GiaBanLe { get; set; }
    public decimal GiaBanSi { get; set; }
    public decimal SoLuongTon { get; set; }
    public decimal NguongTonToiThieu { get; set; }
    public string KhoBeMacDinh { get; set; } = string.Empty;
    public string MauNhomHex { get; set; } = "#0070F4";

    public bool DangCheDoBanSi
    {
        get => _dangCheDoBanSi;
        set
        {
            if (_dangCheDoBanSi == value) return;
            _dangCheDoBanSi = value;
            OnPropertyChanged(nameof(DangCheDoBanSi));
            OnPropertyChanged(nameof(GiaHienThi));
            OnPropertyChanged(nameof(MoTaUuDai));
            OnPropertyChanged(nameof(CoMoTaUuDai));
        }
    }

    public decimal GiaHienThi => DangCheDoBanSi ? GiaBanSi : GiaBanLe;

    public string MoTaUuDai => (!DangCheDoBanSi && NguongKgGiaSi.HasValue && PhanTramGiamGiaNhom > 0m)
        ? $"≥ {NguongKgGiaSi.Value:0.#}kg: -{PhanTramGiamGiaNhom:0.##}%"
        : string.Empty;

    public bool CoMoTaUuDai => !string.IsNullOrEmpty(MoTaUuDai);

    public string TonKhoHienThi => $"{SoLuongTon:0.#} kg";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(string propertyName)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public class DongGioHangDTO : INotifyPropertyChanged
{
    private int _stt;
    private string _tenSKU = string.Empty;
    private string _tenNhom = string.Empty;
    private decimal _soLuongKg;
    private decimal _soLuongTon;
    private decimal _donGiaApDung;
    private bool _dangApGiaSi;
    private decimal _phanTramGiamGia;
    private bool _choPhepSuaGiamGia;
    private bool _laCheDoBanSi;
    private decimal _thanhTienGoc;
    private decimal _thanhTien;

    public int STT
    {
        get => _stt;
        set => SetField(ref _stt, value);
    }

    public int MaMH { get; init; }
    public string MaSKU { get; init; } = string.Empty;

    public string TenSKU
    {
        get => _tenSKU;
        set => SetField(ref _tenSKU, value);
    }

    public string MaNhom { get; set; } = string.Empty;

    public string TenNhom
    {
        get => _tenNhom;
        set => SetField(ref _tenNhom, value);
    }

    public decimal? NguongKgGiaSi { get; set; }
    public decimal PhanTramGiamGiaNhom { get; set; }
    public decimal PhanTramGiamTuDong { get; set; }
    public bool DaChinhTayGiamGia { get; set; }
    public decimal GiaBanLe { get; set; }
    public decimal GiaBanSi { get; set; }

    public decimal SoLuongKg
    {
        get => _soLuongKg;
        set
        {
            if (SetField(ref _soLuongKg, value))
            {
                OnPropertyChanged(nameof(CoTheTangSoLuong));
            }
        }
    }

    public decimal SoLuongTon
    {
        get => _soLuongTon;
        set
        {
            if (SetField(ref _soLuongTon, value))
            {
                OnPropertyChanged(nameof(CoTheTangSoLuong));
            }
        }
    }

    public bool CoTheTangSoLuong => SoLuongKg < SoLuongTon;

    public decimal DonGiaApDung
    {
        get => _donGiaApDung;
        set
        {
            if (SetField(ref _donGiaApDung, value))
            {
                OnPropertyChanged(nameof(DonGiaHienThi));
            }
        }
    }

    public bool DangApGiaSi
    {
        get => _dangApGiaSi;
        set
        {
            if (SetField(ref _dangApGiaSi, value))
            {
                OnPropertyChanged(nameof(NhanGiaApDung));
            }
        }
    }

    public decimal PhanTramGiamGia
    {
        get => _phanTramGiamGia;
        set
        {
            if (SetField(ref _phanTramGiamGia, value))
            {
                OnPropertyChanged(nameof(CoGiamGia));
                OnPropertyChanged(nameof(GiamGiaHienThi));
                OnPropertyChanged(nameof(NhanGiamTuDong));
                OnPropertyChanged(nameof(HienNhanGiamTuDong));
                OnPropertyChanged(nameof(LaChip5));
                OnPropertyChanged(nameof(LaChip10));
                OnPropertyChanged(nameof(LaChip15));
                OnPropertyChanged(nameof(LaChip20));
            }
        }
    }

    public bool ChoPhepSuaGiamGia
    {
        get => _choPhepSuaGiamGia;
        set
        {
            if (SetField(ref _choPhepSuaGiamGia, value))
            {
                OnPropertyChanged(nameof(HienNhanGiamTuDong));
            }
        }
    }

    public bool LaCheDoBanSi
    {
        get => _laCheDoBanSi;
        set
        {
            if (SetField(ref _laCheDoBanSi, value))
            {
                OnPropertyChanged(nameof(HienNhanGiamTuDong));
            }
        }
    }

    public decimal ThanhTienGoc
    {
        get => _thanhTienGoc;
        set
        {
            if (SetField(ref _thanhTienGoc, value))
            {
                OnPropertyChanged(nameof(TienGiamGia));
                OnPropertyChanged(nameof(ThanhTienGocHienThi));
            }
        }
    }

    public decimal ThanhTien
    {
        get => _thanhTien;
        set
        {
            if (SetField(ref _thanhTien, value))
            {
                OnPropertyChanged(nameof(TienGiamGia));
            }
        }
    }

    public decimal TienGiamGia => Math.Max(0m, ThanhTienGoc - ThanhTien);
    public bool CoGiamGia => PhanTramGiamGia > 0m;
    public bool HienNhanGiamTuDong => !LaCheDoBanSi && !ChoPhepSuaGiamGia && CoGiamGia;
    public string NhanGiamTuDong => CoGiamGia ? $"Giảm {PhanTramGiamGia:0.##}%" : string.Empty;
    public bool LaChip5 => PhanTramGiamGia == 5m;
    public bool LaChip10 => PhanTramGiamGia == 10m;
    public bool LaChip15 => PhanTramGiamGia == 15m;
    public bool LaChip20 => PhanTramGiamGia == 20m;
    public string GiamGiaHienThi => CoGiamGia ? $"-{PhanTramGiamGia:0.##}%" : string.Empty;
    public string ThanhTienGocHienThi => $"{ThanhTienGoc:N0} VNĐ";
    public string NhanGiaApDung => DangApGiaSi ? "Giá sỉ" : "Giá lẻ";
    public string DonGiaHienThi => $"{DonGiaApDung:N0}";

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public class HoaDonTamDTO
{
    public int Id { get; set; }
    public string TieuDe { get; set; } = string.Empty;
    public int? MaKH { get; set; }
    public string KhachHang { get; set; } = "Khách lẻ vãng lai";
    public string NguoiGiaoHang { get; set; } = string.Empty;
    public string GhiChu { get; set; } = string.Empty;
    public string PhuongThucTT { get; set; } = "Tiền mặt";
    public ObservableCollection<DongGioHangDTO> GioHang { get; } = new();
}

public class DongHoaDonInDTO
{
    public string TenSKU { get; set; } = string.Empty;
    public decimal SoLuongKg { get; set; }
    public decimal DonGiaApDung { get; set; }
    public decimal PhanTramGiamGia { get; set; }
    public decimal ThanhTienGoc { get; set; }
    public decimal ThanhTien { get; set; }
    public bool DangApGiaSi { get; set; }

    public bool CoGiamGia => PhanTramGiamGia > 0m;
    public decimal TienGiamGia => Math.Max(0m, ThanhTienGoc - ThanhTien);
    public string SoLuongHienThi => $"{SoLuongKg:0.###}";
    public string DonGiaHienThi => $"{DonGiaApDung:N0}";
    public string ThanhTienGocHienThi => $"{ThanhTienGoc:N0}";
    public string ThanhTienHienThi => $"{ThanhTien:N0}";
    public string ThongTinGiamGiaIn => CoGiamGia ? $"Giảm {PhanTramGiamGia:0.##}%: -{TienGiamGia:N0}" : string.Empty;
}

public class ChungTuGanNhatDTO
{
    public long MaHD { get; set; }
    public string MaChungTu { get; set; } = string.Empty;
    public string LoaiChungTu { get; set; } = string.Empty;
    public string TrangThai { get; set; } = string.Empty;
    public string KhachHang { get; set; } = string.Empty;
    public string PhuongThucTT { get; set; } = string.Empty;
    public DateTime ThoiGian { get; set; }
    public decimal TongTrongLuongKg { get; set; }
    public decimal TongTienGoc { get; set; }
    public decimal TongGiamGia { get; set; }
    public decimal TongTien { get; set; }
    public decimal TienKhachDua { get; set; }
    public decimal TienThua { get; set; }
    public string MaSoThue { get; set; } = string.Empty;
    public string GhiChu { get; set; } = string.Empty;
    public string NoiDungTomTat { get; set; } = string.Empty;
    public List<DongHoaDonInDTO> DanhSachDong { get; set; } = new();
}

public class CanhBaoTonKhoDTO
{
    public int MaMH { get; set; }
    public string MaSKU { get; set; } = string.Empty;
    public string TenSKU { get; set; } = string.Empty;
    public string KhoBeMacDinh { get; set; } = string.Empty;
    public decimal SoLuongTon { get; set; }
    public decimal NguongTonToiThieu { get; set; }

    public string TonHienThi => $"{SoLuongTon:0.#} kg";
    public string NguongHienThi => $"Ngưỡng tối thiểu: {NguongTonToiThieu:0.#} kg";
}

public class ChoDuyetHoanHangDTO
{
    public long MaHD { get; set; }
    public string MaHoaDon { get; set; } = string.Empty;
    public string MaSKU { get; set; } = string.Empty;
    public string TenKhachHang { get; set; } = string.Empty;
    public DateTime NgayGui { get; set; }
    public decimal SoLuongHoanKg { get; set; }
    public decimal GiaTriDuKien { get; set; }
    public string LyDoHoan { get; set; } = string.Empty;
    public string ChiTietSanPham { get; set; } = string.Empty;
    public int TrangThai { get; set; }

    public string SoLuongHoanHienThi => $"{SoLuongHoanKg:0.###} kg";
}

public class DoanhThuNhomDTO
{
    public string MaNhom { get; set; } = string.Empty;
    public string TenNhom { get; set; } = string.Empty;
    public decimal DoanhThu { get; set; }
    public decimal TongKgDaBan { get; set; }
    public double ChieuRongThanh { get; set; }
    public double TyLePhanTram { get; set; }
    public string MauHex { get; set; } = "#0070F4";
    public string MauNenBadgeHex { get; set; } = "#DBEAFE";

    public string DoanhThuHienThi => $"{DoanhThu:N0} VNĐ";
    public string KgBadgeHienThi => $"{TongKgDaBan:0.#} kg";
    public string TonKgTomTat => $"{TongKgDaBan:0.#} kg tồn";
    public GridLength BarStar => new(TyLePhanTram <= 0d ? 0d : Math.Max(2d, TyLePhanTram), GridUnitType.Star);
    public GridLength RestStar => new(Math.Max(0.001, 100d - (TyLePhanTram <= 0d ? 0d : Math.Max(2d, TyLePhanTram))), GridUnitType.Star);
}
