using System.IO;
using System.Text.Json;

namespace GUI.BLL;

public sealed class CauHinhHeThongDTO
{
    public string TenCuaHang { get; set; } = "CỬA HÀNG HẢI SẢN TƯƠI SỐNG";
    public string DiaChi { get; set; } = "TP. Hồ Chí Minh";
    public string SoDienThoai { get; set; } = "0909 123 456";
    public string MaSoThue { get; set; } = "0321233125";
    public string MaBinNganHang { get; set; } = "970423";
    public string TenNganHang { get; set; } = "TPBank — Ngân hàng TMCP Tiên Phong";
    public string SoTaiKhoan { get; set; } = "00006237727";
    public string ChuTaiKhoan { get; set; } = "CHU CUA HANG HAI SAN";

    // Cấu hình mẫu hóa đơn & phiếu cân
    public string KhoGiayIn { get; set; } = "K80";
    public bool InKemMaVietQR { get; set; } = true;
    public string MauNoiDungChuyenKhoan { get; set; } = "TT {MaDon}";
    public string CauChaoCuoiHoaDon { get; set; } = "Cảm ơn quý khách! Hẹn gặp lại.";

    public CauHinhHeThongDTO TaoBanSao() => new()
    {
        TenCuaHang = TenCuaHang,
        DiaChi = DiaChi,
        SoDienThoai = SoDienThoai,
        MaSoThue = MaSoThue,
        MaBinNganHang = MaBinNganHang,
        TenNganHang = TenNganHang,
        SoTaiKhoan = SoTaiKhoan,
        ChuTaiKhoan = ChuTaiKhoan,
        KhoGiayIn = KhoGiayIn,
        InKemMaVietQR = InKemMaVietQR,
        MauNoiDungChuyenKhoan = MauNoiDungChuyenKhoan,
        CauChaoCuoiHoaDon = CauChaoCuoiHoaDon
    };

    public bool BangNhau(CauHinhHeThongDTO? other)
    {
        if (other is null) return false;
        return string.Equals(TenCuaHang, other.TenCuaHang, StringComparison.Ordinal)
            && string.Equals(DiaChi, other.DiaChi, StringComparison.Ordinal)
            && string.Equals(SoDienThoai, other.SoDienThoai, StringComparison.Ordinal)
            && string.Equals(MaSoThue, other.MaSoThue, StringComparison.Ordinal)
            && string.Equals(MaBinNganHang, other.MaBinNganHang, StringComparison.Ordinal)
            && string.Equals(TenNganHang, other.TenNganHang, StringComparison.Ordinal)
            && string.Equals(SoTaiKhoan, other.SoTaiKhoan, StringComparison.Ordinal)
            && string.Equals(ChuTaiKhoan, other.ChuTaiKhoan, StringComparison.Ordinal)
            && string.Equals(KhoGiayIn, other.KhoGiayIn, StringComparison.Ordinal)
            && InKemMaVietQR == other.InKemMaVietQR
            && string.Equals(MauNoiDungChuyenKhoan, other.MauNoiDungChuyenKhoan, StringComparison.Ordinal)
            && string.Equals(CauChaoCuoiHoaDon, other.CauChaoCuoiHoaDon, StringComparison.Ordinal);
    }
}

public static class CauHinhHeThongBLL
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
    private static readonly string ConfigFilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SeafoodDigitalManager",
        "store-config.json");

    private static CauHinhHeThongDTO? _cache;

    public static CauHinhHeThongDTO HienTai => _cache ??= DocCauHinh();

    public static CauHinhHeThongDTO DocCauHinh()
    {
        try
        {
            if (File.Exists(ConfigFilePath))
            {
                string json = File.ReadAllText(ConfigFilePath);
                CauHinhHeThongDTO? loaded = JsonSerializer.Deserialize<CauHinhHeThongDTO>(json);
                if (loaded is not null)
                {
                    ChuanHoaMacDinhConThieu(loaded);
                    _cache = loaded;
                    return loaded;
                }
            }
        }
        catch
        {
            // Dùng mặc định nếu file cấu hình lỗi định dạng
        }

        _cache = new CauHinhHeThongDTO();
        return _cache;
    }

    public static void LuuCauHinh(CauHinhHeThongDTO cfg)
    {
        ChuanHoaMacDinhConThieu(cfg);
        string? dir = Path.GetDirectoryName(ConfigFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(ConfigFilePath, JsonSerializer.Serialize(cfg, JsonOpts));
        _cache = cfg.TaoBanSao();
    }

    public static string DinhDangSoDienThoai(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "—";
        string digits = new(raw.Where(char.IsDigit).ToArray());
        if (digits.Length == 10)
            return $"{digits[..4]} {digits[4..7]} {digits[7..]}";
        if (digits.Length == 11)
            return $"{digits[..4]} {digits[4..7]} {digits[7..]}";
        return raw.Trim();
    }

    private static void ChuanHoaMacDinhConThieu(CauHinhHeThongDTO cfg)
    {
        NganHangInfo? bank = NganHangCatalog.TimTheoBin(cfg.MaBinNganHang);
        if (bank is not null && (string.IsNullOrWhiteSpace(cfg.TenNganHang)
            || cfg.TenNganHang.Contains("Ngan Hang Tien Phong", StringComparison.OrdinalIgnoreCase)))
        {
            cfg.TenNganHang = bank.TenHienThi;
        }

        if (string.IsNullOrWhiteSpace(cfg.KhoGiayIn) || cfg.KhoGiayIn is not ("K80" or "K58" or "A5"))
            cfg.KhoGiayIn = "K80";

        if (string.IsNullOrWhiteSpace(cfg.MauNoiDungChuyenKhoan))
            cfg.MauNoiDungChuyenKhoan = "TT {MaDon}";

        if (string.IsNullOrWhiteSpace(cfg.CauChaoCuoiHoaDon))
            cfg.CauChaoCuoiHoaDon = "Cảm ơn quý khách! Hẹn gặp lại.";
    }
}
