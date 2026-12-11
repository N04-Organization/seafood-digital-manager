using System.IO;
using System.Text.Json;

namespace GUI.BLL;

public sealed class CauHinhHeThongDTO
{
    public string TenCuaHang { get; set; } = "VỰA THỦY HẢI SẢN TƯƠI SỐNG";
    public string DiaChi { get; set; } = "TP. Hồ Chí Minh";
    public string SoDienThoai { get; set; } = "0909 123 456";
    public string MaSoThue { get; set; } = "0321233125";
    public string MaBinNganHang { get; set; } = "970423";
    public string TenNganHang { get; set; } = "Ngan Hang Tien Phong (TPBANK)";
    public string SoTaiKhoan { get; set; } = "00006237727";
    public string ChuTaiKhoan { get; set; } = "CHU CUA HANG HAI SAN";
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
        string? dir = Path.GetDirectoryName(ConfigFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(ConfigFilePath, JsonSerializer.Serialize(cfg, JsonOpts));
        _cache = cfg;
    }

    public static CauHinhHeThongDTO KhoiPhucMacDinh()
    {
        CauHinhHeThongDTO def = new();
        LuuCauHinh(def);
        return def;
    }
}
