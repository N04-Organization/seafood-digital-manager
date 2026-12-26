using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GUI.BLL;

public class ChiTietThuMuaItem
{
    public int STT { get; set; }
    public string MaMH { get; set; } = string.Empty;
    public string TenMH { get; set; } = string.Empty;
    public double Soluong { get; set; }
    public string Giabanngay { get; set; } = string.Empty;
    public string Thanhtien { get; set; } = string.Empty;
}

public class PhieuThuMuaDTO
{
    public string MaPhieu { get; set; } = string.Empty;
    public string ThuongLai { get; set; } = string.Empty;
    public DateTime NgayNhap { get; set; } = DateTime.Now;
    public double TongSoLuongKg { get; set; }
    public double TongTien { get; set; }
    public List<ChiTietThuMuaItem> ChiTiet { get; set; } = new();

    [JsonIgnore]
    public string NgayNhapHienThi => NgayNhap.ToString("dd/MM/yyyy");

    [JsonIgnore]
    public int SoMatHang => ChiTiet.Count;

    [JsonIgnore]
    public string TongKgHienThi => $"{TongSoLuongKg:0.###} kg";

    [JsonIgnore]
    public string TongTienHienThi => $"{TongTien:N0} VNĐ";
}

public static class ThuMuaBLL
{
    private static readonly string FileDuLieuPath = Path.Combine(
        AppDomain.CurrentDomain.BaseDirectory,
        "phieu_thu_mua.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private static List<PhieuThuMuaDTO>? _dsPhieuDaLap;

    public static List<PhieuThuMuaDTO> LayDanhSachPhieuDaLap()
    {
        _dsPhieuDaLap ??= DocTuFile();
        return _dsPhieuDaLap;
    }

    public static bool DaTonTaiMaPhieu(string maPhieu)
    {
        return LayDanhSachPhieuDaLap().Any(p =>
            string.Equals(p.MaPhieu, maPhieu.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    public static void LuuPhieuMoi(PhieuThuMuaDTO phieu)
    {
        List<PhieuThuMuaDTO> danhSach = LayDanhSachPhieuDaLap();
        danhSach.Insert(0, phieu); // Đưa phiếu mới nhất lên đầu bảng
        GhiRaFile(danhSach);
    }

    private static List<PhieuThuMuaDTO> DocTuFile()
    {
        try
        {
            if (File.Exists(FileDuLieuPath))
            {
                string json = File.ReadAllText(FileDuLieuPath);
                List<PhieuThuMuaDTO>? duLieu = JsonSerializer.Deserialize<List<PhieuThuMuaDTO>>(json, JsonOptions);
                if (duLieu is not null)
                {
                    return duLieu;
                }
            }
        }
        catch
        {
            // Khởi tạo danh sách trống nếu file chưa hợp lệ
        }

        return new List<PhieuThuMuaDTO>();
    }

    private static void GhiRaFile(List<PhieuThuMuaDTO> danhSach)
    {
        try
        {
            string json = JsonSerializer.Serialize(danhSach, JsonOptions);
            File.WriteAllText(FileDuLieuPath, json);
        }
        catch
        {
            // Dữ liệu vẫn được giữ an toàn trong bộ nhớ của phiên làm việc
        }
    }
}