using System.ComponentModel;
using System.Runtime.CompilerServices;
using GUI.BLL;

namespace GUI.DTO;

public class NhomHangDTO
{
    public int MaNhomId { get; set; }
    public string MaNhom { get; set; } = string.Empty;
    public string TenNhom { get; set; } = string.Empty;
    public decimal? NguongKgGiaSi { get; set; }
    public decimal PhanTramGiamGia { get; set; }
    public string MoTa { get; set; } = string.Empty;
    public int SoLuongSKU { get; set; }

    public string NguongSiHienThi => NguongKgGiaSi.HasValue
        ? $"≥ {NguongKgGiaSi.Value:0.#} kg"
        : "Không áp";

    public string GiamGiaHienThi => PhanTramGiamGia > 0m ? $"-{PhanTramGiamGia:0.##}%" : "0%";
    public bool CoGiamGia => PhanTramGiamGia > 0m;

    public string TenKemNguong => NguongKgGiaSi.HasValue && PhanTramGiamGia > 0m
        ? $"{TenNhom} (≥ {NguongKgGiaSi.Value:0.#} kg: -{PhanTramGiamGia:0.##}%)"
        : TenNhom;
}

public class KhoBeDTO
{
    public int MaBeId { get; set; }
    public string MaKhoBe { get; set; } = string.Empty;
    public string TenKhoBe { get; set; } = string.Empty;
    public string LoaiKhoBe { get; set; } = "Bể nước mặn";
    public decimal SucChuaKg { get; set; }
    public decimal DangChuaKg { get; set; }

    public string CongSuatHienThi => SucChuaKg > 0m
        ? $"{DangChuaKg:0.#} / {SucChuaKg:0.#} kg"
        : $"{DangChuaKg:0.#} kg";

    public bool QuaTai => SucChuaKg > 0m && DangChuaKg > SucChuaKg;
}

public class MatHangDTO
{
    public int MaMH { get; set; }
    public string MaSKU { get; set; } = string.Empty;
    public string TenMH { get; set; } = string.Empty;
    public int MaNhomId { get; set; }
    public string MaNhom { get; set; } = string.Empty;
    public string TenNhom { get; set; } = string.Empty;
    public decimal? NguongKgGiaSi { get; set; }
    public decimal PhanTramGiamGiaNhom { get; set; }
    public int? MaBeId { get; set; }
    public string? MaKhoBe { get; set; }
    public string TenKhoBe { get; set; } = "Chưa gán";
    public decimal SoLuongTon { get; set; }
    public decimal NguongTonToiThieu { get; set; }
    public decimal GiaNhapGanNhat { get; set; }
    public decimal GiaVonBinhQuan { get; set; }
    public decimal GiaBanLe { get; set; }
    public decimal GiaBanSi { get; set; }
    public string PhanLoaiHang { get; set; } = "Tươi sống";
    public bool DangKinhDoanh { get; set; } = true;
    public DateTime NgayCapNhatGia { get; set; } = DateTime.Now;

    public string TonKhoHienThi => $"{SoLuongTon:0.#} kg";
    public string NguongTonTooltip => NguongTonToiThieu > 0m
        ? $"Ngưỡng tối thiểu: {NguongTonToiThieu:0.#} kg"
        : "Không bật cảnh báo tồn tối thiểu";
    public bool LaCanhBaoTon => DangKinhDoanh && NguongTonToiThieu > 0m && SoLuongTon <= NguongTonToiThieu;
    public string GiaNhapHienThi => $"{GiaNhapGanNhat:N0} VNĐ";
    public string GiaBanLeHienThi => $"{GiaBanLe:N0} VNĐ";
    public string GiaBanSiHienThi => $"{GiaBanSi:N0} VNĐ";

    public bool LaHangThanhLy => DangKinhDoanh &&
        (PhanLoaiHang == "Ngộp / Thanh lý" || TenNhom.Contains("Thanh lý", StringComparison.OrdinalIgnoreCase));
    public string TrangThaiHienThi => !DangKinhDoanh
        ? "Đã khóa"
        : (LaHangThanhLy ? "Thanh lý ngộp" : "Đang bán");
}

public class BangGiaNgayItemDTO : INotifyPropertyChanged
{
    private decimal _giaBanLeMoi;
    private decimal _giaBanSiMoi;
    private decimal _giaBanLeCu;
    private decimal _giaBanSiCu;
    private bool _chiXem;

    public int MaMH { get; init; }
    public string MaSKU { get; init; } = string.Empty;
    public string TenMH { get; init; } = string.Empty;
    public string MaNhom { get; init; } = string.Empty;
    public string TenNhom { get; init; } = string.Empty;
    public decimal? NguongKgGiaSi { get; init; }
    public decimal PhanTramGiamGiaNhom { get; init; }
    public decimal GiaNhapGanNhat { get; init; }

    public decimal GiaBanLeCu
    {
        get => _giaBanLeCu;
        set
        {
            if (SetField(ref _giaBanLeCu, value))
            {
                OnPropertyChanged(nameof(DaThayDoi));
            }
        }
    }

    public decimal GiaBanSiCu
    {
        get => _giaBanSiCu;
        set
        {
            if (SetField(ref _giaBanSiCu, value))
            {
                OnPropertyChanged(nameof(DaThayDoi));
            }
        }
    }

    public decimal GiaBanLeMoi
    {
        get => _giaBanLeMoi;
        set
        {
            if (SetField(ref _giaBanLeMoi, value))
            {
                ThongBaoBienLaiLe();
            }
        }
    }

    public decimal GiaBanSiMoi
    {
        get => _giaBanSiMoi;
        set
        {
            if (SetField(ref _giaBanSiMoi, value))
            {
                ThongBaoBienLaiSi();
            }
        }
    }

    public bool ChiXem
    {
        get => _chiXem;
        set
        {
            if (SetField(ref _chiXem, value))
            {
                OnPropertyChanged(nameof(KhoaSuaGiaLe));
                OnPropertyChanged(nameof(KhoaSuaGiaSi));
            }
        }
    }

    // Trong DB V3 mọi mặt hàng đều có cả GiaBanSi và GiaBanLe (dành cho Đại lý / Nhà hàng)
    public bool CoTheSuaGiaSi => true;
    public bool KhoaSuaGiaLe => ChiXem;
    public bool KhoaSuaGiaSi => ChiXem;

    public bool DaThayDoi => GiaBanLeMoi != GiaBanLeCu || GiaBanSiMoi != GiaBanSiCu;

    public decimal BienLaiLePhanTram => HangHoaGiaBLL.TinhBienLaiPhanTram(GiaBanLeMoi, GiaNhapGanNhat);
    public decimal BienLaiSiPhanTram => HangHoaGiaBLL.TinhBienLaiPhanTram(GiaBanSiMoi, GiaNhapGanNhat);

    public string BienLaiLeHienThi => $"{BienLaiLePhanTram:+0.0;-0.0;0.0}%";
    public string BienLaiSiHienThi => $"{BienLaiSiPhanTram:+0.0;-0.0;0.0}%";

    public string MucCanhBaoBienLaiLe => BienLaiLePhanTram <= 0m ? "Do" : (BienLaiLePhanTram < 10m ? "Cam" : "Xanh");
    public string MucCanhBaoBienLaiSi => BienLaiSiPhanTram <= 0m ? "Do" : (BienLaiSiPhanTram < 10m ? "Cam" : "Xanh");

    public string LoiNhuanLeTooltip => $"Lãi gộp lẻ: {GiaBanLeMoi - GiaNhapGanNhat:+#,##0;-#,##0;0} VNĐ/kg";
    public string NhomVaNguongHienThi => NguongKgGiaSi.HasValue && PhanTramGiamGiaNhom > 0m
        ? $"{TenNhom} (≥ {NguongKgGiaSi.Value:0.#}kg: -{PhanTramGiamGiaNhom:0.##}%)"
        : TenNhom;

    private void ThongBaoBienLaiLe()
    {
        OnPropertyChanged(nameof(DaThayDoi));
        OnPropertyChanged(nameof(BienLaiLePhanTram));
        OnPropertyChanged(nameof(BienLaiLeHienThi));
        OnPropertyChanged(nameof(MucCanhBaoBienLaiLe));
        OnPropertyChanged(nameof(LoiNhuanLeTooltip));
    }

    private void ThongBaoBienLaiSi()
    {
        OnPropertyChanged(nameof(DaThayDoi));
        OnPropertyChanged(nameof(BienLaiSiPhanTram));
        OnPropertyChanged(nameof(BienLaiSiHienThi));
        OnPropertyChanged(nameof(MucCanhBaoBienLaiSi));
    }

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

public class LichSuGiaDTO
{
    public string MaSKU { get; set; } = string.Empty;
    public DateTime NgayCapNhat { get; set; }
    public decimal GiaNhap { get; set; }
    public decimal GiaBanLeCu { get; set; }
    public decimal GiaBanLeMoi { get; set; }
    public decimal GiaBanSiCu { get; set; }
    public decimal GiaBanSiMoi { get; set; }
    public string NguoiCapNhat { get; set; } = string.Empty;
    public string GhiChu { get; set; } = string.Empty;

    public string NgayHienThi => NgayCapNhat.ToString("dd/MM/yyyy HH:mm");
    public string GiaNhapHienThi => $"{GiaNhap:N0} VNĐ";
    public string GiaBanLeHienThi => $"{GiaBanLeMoi:N0} VNĐ";
    public string GiaBanSiHienThi => GiaBanSiMoi > 0m ? $"{GiaBanSiMoi:N0} VNĐ" : "—";
    public decimal ChenhLechLe => GiaBanLeMoi - GiaBanLeCu;
    public string ChenhLechLeHienThi => ChenhLechLe == 0m ? "0 VNĐ" : $"{ChenhLechLe:+#,##0;-#,##0;0} VNĐ";
    public bool LaTangGiaLe => ChenhLechLe > 0m;
    public bool LaGiamGiaLe => ChenhLechLe < 0m;
    public string BienLaiLeHienThi => $"{HangHoaGiaBLL.TinhBienLaiPhanTram(GiaBanLeMoi, GiaNhap):+0.0;-0.0;0.0}%";
}
