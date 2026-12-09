using GUI.DTO;

namespace GUI.BLL;

/// <summary>
/// Kho dữ liệu dùng chung trong phiên làm việc để đồng bộ Hàng hóa & Giá, POS bán hàng, Tổng quan và Thanh cảnh báo.
/// Sau này khi tích hợp SQL Server chỉ cần thay nguồn đọc/ghi ở lớp này bằng các lớp DAL.
/// </summary>
public static class KhoDuLieuChung
{
    private static readonly Dictionary<string, string> MauTheoNhom = new(StringComparer.OrdinalIgnoreCase)
    {
        ["NH-TOM"] = "#0070F4",
        ["NH-CUA"] = "#0EA5E9",
        ["NH-CA"] = "#10B981",
        ["NH-TL"] = "#8B5CF6",
        ["NH-VIP"] = "#EC4899"
    };

    private static readonly Dictionary<string, string> MauNenBadgeTheoNhom = new(StringComparer.OrdinalIgnoreCase)
    {
        ["NH-TOM"] = "#DBEAFE",
        ["NH-CUA"] = "#E0F2FE",
        ["NH-CA"] = "#D1FAE5",
        ["NH-TL"] = "#EDE9FE",
        ["NH-VIP"] = "#FCE7F3"
    };

    public static List<NhomHangDTO> DsNhomHang { get; private set; } = new();
    public static List<KhoBeDTO> DsKhoBe { get; private set; } = new();
    public static List<MatHangDTO> DsMatHang { get; private set; } = new();
    public static List<LichSuGiaDTO> DsLichSuGia { get; private set; } = new();
    public static List<ChoDuyetHoanHangDTO> DsHoanHang { get; private set; } = new();
    public static List<ChungTuGanNhatDTO> DsHoaDonDaTao { get; private set; } = new();
    public static Dictionary<string, decimal> DoanhThuTheoNhom { get; private set; } = new(StringComparer.OrdinalIgnoreCase);
    public static Dictionary<string, decimal> KgDaBanTheoNhom { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

    public static decimal DoanhThuHomNay { get; private set; }
    public static int SoDonBanLeHomNay { get; private set; }
    public static int SoDonBanSiHomNay { get; private set; }
    public static int SoDonSiDangGiao { get; private set; }
    public static int PhienBanDuLieu { get; private set; }

    public static event Action? DuLieuThayDoi;

    static KhoDuLieuChung()
    {
        DatLaiDuLieuMau();
    }

    public static void DatLaiDuLieuMau()
    {
        DsNhomHang = HangHoaGiaBLL.TaoMockNhomHang();
        DsKhoBe = HangHoaGiaBLL.TaoMockKhoBe();
        DsMatHang = HangHoaGiaBLL.TaoMockMatHang(DsNhomHang, DsKhoBe);
        DsLichSuGia = HangHoaGiaBLL.TaoMockLichSuGia();
        DsHoaDonDaTao = new List<ChungTuGanNhatDTO>();

        DsHoanHang =
        [
            new ChoDuyetHoanHangDTO
            {
                MaHoaDon = "HBS-20261208-004",
                MaSKU = "GHE-XANH-L1",
                TenKhachHang = "Nhà hàng Biển Đông",
                NgayGui = new DateTime(2026, 12, 8, 17, 25, 0),
                SoLuongHoanKg = 4.500m,
                GiaTriDuKien = 1867500m,
                ChiTietSanPham = "Ghẹ xanh sống loại 1 (4.5 kg)",
                LyDoHoan = "Khách báo 4.5kg ghẹ yếu khi giao tới bếp, đề nghị hoàn.",
                TrangThai = 2
            },
            new ChoDuyetHoanHangDTO
            {
                MaHoaDon = "HBS-20261208-007",
                MaSKU = "TOM-THE-40",
                TenKhachHang = "Quán Hải Sản 68",
                NgayGui = new DateTime(2026, 12, 8, 19, 10, 0),
                SoLuongHoanKg = 3.250m,
                GiaTriDuKien = 601250m,
                ChiTietSanPham = "Tôm thẻ chân trắng (3.25 kg)",
                LyDoHoan = "Giao dư so với đơn đặt ban đầu của bếp.",
                TrangThai = 2
            },
            new ChoDuyetHoanHangDTO
            {
                MaHoaDon = "HBS-20261208-009",
                MaSKU = "MUC-LA-CAU",
                TenKhachHang = "Bếp Ăn Khách Sạn Cửu Long",
                NgayGui = new DateTime(2026, 12, 8, 20, 5, 0),
                SoLuongHoanKg = 2.000m,
                GiaTriDuKien = 630000m,
                ChiTietSanPham = "Mực lá câu tươi ướp đá (2 kg)",
                LyDoHoan = "Sai quy cách kích cỡ khách yêu cầu.",
                TrangThai = 2
            },
            new ChoDuyetHoanHangDTO
            {
                MaHoaDon = "HBS-20261208-001",
                MaSKU = "TOM-SU-20",
                TenKhachHang = "Nhà hàng Sông Xanh",
                NgayGui = new DateTime(2026, 12, 8, 11, 15, 0),
                SoLuongHoanKg = 1.500m,
                GiaTriDuKien = 510000m,
                ChiTietSanPham = "Tôm sú sống (1.5 kg)",
                LyDoHoan = "Đã thẩm định tái nhập bể.",
                TrangThai = 3
            }
        ];

        DoanhThuTheoNhom = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["NH-TOM"] = 16400000m,
            ["NH-CUA"] = 11200000m,
            ["NH-CA"] = 8350000m,
            ["NH-TL"] = 4200000m,
            ["NH-VIP"] = 2700000m
        };
        KgDaBanTheoNhom = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["NH-TOM"] = 52.4m,
            ["NH-CUA"] = 26.8m,
            ["NH-CA"] = 21.5m,
            ["NH-TL"] = 18.0m,
            ["NH-VIP"] = 2.1m
        };
        DoanhThuHomNay = DoanhThuTheoNhom.Values.Sum();
        SoDonBanLeHomNay = 18;
        SoDonBanSiHomNay = 6;
        SoDonSiDangGiao = 5;

        PhienBanDuLieu++;
        DuLieuThayDoi?.Invoke();
    }

    public static void ThongBaoThayDoi()
    {
        HangHoaGiaBLL.DongBoThongKeNhomVaKhoBe(DsNhomHang, DsKhoBe, DsMatHang);
        PhienBanDuLieu++;
        DuLieuThayDoi?.Invoke();
    }

    public static List<SanPhamPOSDTO> LayDanhSachSanPhamPOS()
    {
        return DsMatHang
            .Where(m => m.DangKinhDoanh)
            .Select(m => new SanPhamPOSDTO
            {
                MaSKU = m.MaSKU,
                TenSKU = m.TenMH,
                MaNhom = m.MaNhom,
                TenNhom = m.TenNhom,
                NguongKgGiaSi = m.NguongKgGiaSi,
                GiaBanLe = m.GiaBanLe,
                GiaBanSi = m.GiaBanSi,
                SoLuongTon = m.SoLuongTon,
                NguongTonToiThieu = m.NguongTonToiThieu,
                KhoBeMacDinh = m.TenKhoBe,
                MauNhomHex = MauTheoNhom.TryGetValue(m.MaNhom, out string? hex) ? hex : "#0070F4"
            })
            .ToList();
    }

    public static List<CanhBaoTonKhoDTO> LayDanhSachCanhBaoTonKho()
    {
        return DsMatHang
            .Where(m => m.LaCanhBaoTon)
            .OrderBy(m => m.SoLuongTon)
            .Select(m => new CanhBaoTonKhoDTO
            {
                MaSKU = m.MaSKU,
                TenSKU = m.TenMH,
                KhoBeMacDinh = m.TenKhoBe,
                SoLuongTon = m.SoLuongTon,
                NguongTonToiThieu = m.NguongTonToiThieu
            })
            .ToList();
    }

    public static List<ChoDuyetHoanHangDTO> LayDanhSachChoDuyetHoanHang()
    {
        return TinhGiaPOSBLL.LocChoDuyetHoanHang(DsHoanHang);
    }

    public static int TinhTongSoCanhBao()
    {
        return LayDanhSachCanhBaoTonKho().Count + LayDanhSachChoDuyetHoanHang().Count;
    }

    public static List<DoanhThuNhomDTO> LayThongKeDoanhThuTheoNhom()
    {
        decimal maxDoanhThu = Math.Max(1m, DoanhThuTheoNhom.Values.DefaultIfEmpty(1m).Max());
        List<DoanhThuNhomDTO> ketQua = new();

        foreach (NhomHangDTO nhom in DsNhomHang)
        {
            DoanhThuTheoNhom.TryGetValue(nhom.MaNhom, out decimal doanhThu);
            KgDaBanTheoNhom.TryGetValue(nhom.MaNhom, out decimal tongKg);
            double width = doanhThu <= 0m
                ? 0d
                : Math.Max(12d, (double)(doanhThu / maxDoanhThu) * 260d);

            ketQua.Add(new DoanhThuNhomDTO
            {
                MaNhom = nhom.MaNhom,
                TenNhom = nhom.TenNhom,
                DoanhThu = doanhThu,
                TongKgDaBan = tongKg,
                ChieuRongThanh = Math.Round(width, 1),
                MauHex = MauTheoNhom.TryGetValue(nhom.MaNhom, out string? hex) ? hex : "#0070F4",
                MauNenBadgeHex = MauNenBadgeTheoNhom.TryGetValue(nhom.MaNhom, out string? bgHex) ? bgHex : "#DBEAFE"
            });
        }

        return ketQua.OrderByDescending(x => x.DoanhThu).ToList();
    }

    public static void GhiNhanDonHangPOS(
        ChungTuGanNhatDTO chungTu,
        IEnumerable<DongGioHangDTO> chiTietGio,
        bool laBanSi)
    {
        DsHoaDonDaTao.Insert(0, chungTu);

        foreach (DongGioHangDTO dong in chiTietGio)
        {
            MatHangDTO? mh = DsMatHang.FirstOrDefault(m =>
                string.Equals(m.MaSKU, dong.MaSKU, StringComparison.OrdinalIgnoreCase));
            if (mh is not null)
            {
                mh.SoLuongTon = Math.Max(0m, Math.Round(mh.SoLuongTon - dong.SoLuongKg, 3));
            }

            DoanhThuTheoNhom.TryGetValue(dong.MaNhom, out decimal hienTai);
            DoanhThuTheoNhom[dong.MaNhom] = hienTai + dong.ThanhTien;

            KgDaBanTheoNhom.TryGetValue(dong.MaNhom, out decimal kgHienTai);
            KgDaBanTheoNhom[dong.MaNhom] = kgHienTai + dong.SoLuongKg;
        }

        DoanhThuHomNay += chungTu.TongTien;
        if (laBanSi)
        {
            SoDonBanSiHomNay++;
            SoDonSiDangGiao++;
        }
        else
        {
            SoDonBanLeHomNay++;
        }

        ThongBaoThayDoi();
    }

    public static void DuyetHoanHang(ChoDuyetHoanHangDTO donHoan, int maHuongXuLy)
    {
        donHoan.TrangThai = 3;

        if (maHuongXuLy == 1 && !string.IsNullOrWhiteSpace(donHoan.MaSKU))
        {
            MatHangDTO? mh = DsMatHang.FirstOrDefault(m =>
                string.Equals(m.MaSKU, donHoan.MaSKU, StringComparison.OrdinalIgnoreCase));
            if (mh is not null)
            {
                mh.SoLuongTon = Math.Round(mh.SoLuongTon + donHoan.SoLuongHoanKg, 3);
            }
        }

        ThongBaoThayDoi();
    }
}
