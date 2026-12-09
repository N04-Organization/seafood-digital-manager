using System.Globalization;
using GUI.DTO;

namespace GUI.BLL;

public static class TinhGiaPOSBLL
{
    /// <summary>
    /// Kiểm tra chuỗi đang nhập có hợp lệ theo chuẩn DECIMAL(10,3) dương không âm hay không.
    /// </summary>
    public static bool LaChuoiNhapKgHopLe(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return true;
        }

        string chuanHoa = text.Replace(',', '.');
        int soDauCham = 0;

        foreach (char c in chuanHoa)
        {
            if (c == '.')
            {
                soDauCham++;
                if (soDauCham > 1)
                {
                    return false;
                }
            }
            else if (c < '0' || c > '9')
            {
                return false;
            }
        }

        string[] phan = chuanHoa.Split('.');
        string phanNguyen = phan[0];
        string phanThapPhan = phan.Length > 1 ? phan[1] : string.Empty;

        // DECIMAL(10,3): tối đa 7 chữ số phần nguyên và 3 chữ số phần thập phân.
        return phanNguyen.Length <= 7 && phanThapPhan.Length <= 3;
    }

    public static bool TryParseSoLuongKg(string? text, out decimal soLuongKg)
    {
        soLuongKg = 0m;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string chuanHoa = text.Trim().Replace(',', '.');
        if (chuanHoa == "." || !LaChuoiNhapKgHopLe(chuanHoa))
        {
            return false;
        }

        if (!decimal.TryParse(chuanHoa, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal giaTri))
        {
            return false;
        }

        if (giaTri <= 0m || giaTri > 9999999.999m || decimal.Round(giaTri, 3) != giaTri)
        {
            return false;
        }

        soLuongKg = giaTri;
        return true;
    }

    /// <summary>
    /// Gom tổng trọng lượng (kg) theo MaNhom; nếu đạt ngưỡng NguongKgGiaSi (khác null) thì áp GiaBanSi cho toàn nhóm.
    /// </summary>
    public static void TinhLaiGiaTheoNhom(IList<DongGioHangDTO> gioHang)
    {
        Dictionary<string, decimal> tongKgTheoNhom = new(StringComparer.OrdinalIgnoreCase);

        foreach (DongGioHangDTO dong in gioHang)
        {
            tongKgTheoNhom.TryGetValue(dong.MaNhom, out decimal hienTai);
            tongKgTheoNhom[dong.MaNhom] = hienTai + dong.SoLuongKg;
        }

        for (int i = 0; i < gioHang.Count; i++)
        {
            DongGioHangDTO dong = gioHang[i];
            dong.STT = i + 1;

            decimal tongNhom = tongKgTheoNhom[dong.MaNhom];
            bool datGiaSi = dong.NguongKgGiaSi.HasValue && tongNhom >= dong.NguongKgGiaSi.Value;

            dong.DangApGiaSi = datGiaSi;
            dong.DonGiaApDung = datGiaSi ? dong.GiaBanSi : dong.GiaBanLe;
            dong.ThanhTien = Math.Round(dong.SoLuongKg * dong.DonGiaApDung, 0, MidpointRounding.AwayFromZero);
        }
    }

    public static List<CanhBaoTonKhoDTO> LocCanhBaoTonKho(IEnumerable<SanPhamPOSDTO> dsSanPham)
    {
        return dsSanPham
            .Where(sp => sp.SoLuongTon <= sp.NguongTonToiThieu)
            .OrderBy(sp => sp.SoLuongTon)
            .Select(sp => new CanhBaoTonKhoDTO
            {
                MaSKU = sp.MaSKU,
                TenSKU = sp.TenSKU,
                KhoBeMacDinh = sp.KhoBeMacDinh,
                SoLuongTon = sp.SoLuongTon,
                NguongTonToiThieu = sp.NguongTonToiThieu
            })
            .ToList();
    }

    public static List<ChoDuyetHoanHangDTO> LocChoDuyetHoanHang(IEnumerable<ChoDuyetHoanHangDTO> dsHoanHang)
    {
        return dsHoanHang
            .Where(hd => hd.TrangThai == 2)
            .OrderByDescending(hd => hd.NgayGui)
            .ToList();
    }

    // Cau noi dong bo ton kho Thu mua sang KhoDuLieuChung (Tong quan, Hang hoa, POS)
    private static List<SanPhamPOSDTO>? _khoSanPhamChung;

    public static event Action? TonKhoChanged;

    public static List<SanPhamPOSDTO> LayDanhSachSanPhamChung()
    {
        _khoSanPhamChung = KhoDuLieuChung.LayDanhSachSanPhamPOS();
        return _khoSanPhamChung;
    }

    public static void CongTonKhoSauThuMua(string maSKU, decimal soLuongNhapKg)
    {
        if (string.IsNullOrWhiteSpace(maSKU) || soLuongNhapKg <= 0m)
        {
            return;
        }

        MatHangDTO? mh = KhoDuLieuChung.DsMatHang.FirstOrDefault(m =>
            string.Equals(m.MaSKU, maSKU, StringComparison.OrdinalIgnoreCase));

        if (mh is not null)
        {
            mh.SoLuongTon = Math.Round(mh.SoLuongTon + soLuongNhapKg, 3);
            KhoDuLieuChung.ThongBaoThayDoi();
        }

        SanPhamPOSDTO? sp = _khoSanPhamChung?.FirstOrDefault(x =>
            string.Equals(x.MaSKU, maSKU, StringComparison.OrdinalIgnoreCase));

        if (sp is not null)
        {
            sp.SoLuongTon = Math.Round(sp.SoLuongTon + soLuongNhapKg, 3);
        }

        TonKhoChanged?.Invoke();
    }

    // shortcut: dữ liệu mẫu cục bộ cho đến khi kết nối DAL/SQL Server ở giai đoạn tích hợp.
    public static List<SanPhamPOSDTO> TaoDuLieuMauSanPham()
    {
        return
        [
            new SanPhamPOSDTO
            {
                MaSKU = "TOM-SU-20",
                TenSKU = "Tôm sú sống (Size 20)",
                MaNhom = "NH01",
                TenNhom = "Tôm các loại",
                NguongKgGiaSi = 5.000m,
                GiaBanLe = 380000m,
                GiaBanSi = 340000m,
                SoLuongTon = 18.500m,
                NguongTonToiThieu = 10.000m,
                KhoBeMacDinh = "Bể A1 - Nước mặn",
                MauNhomHex = "#0EA5E9"
            },
            new SanPhamPOSDTO
            {
                MaSKU = "TOM-THE-40",
                TenSKU = "Tôm thẻ chân trắng (Size 40)",
                MaNhom = "NH01",
                TenNhom = "Tôm các loại",
                NguongKgGiaSi = 5.000m,
                GiaBanLe = 210000m,
                GiaBanSi = 185000m,
                SoLuongTon = 4.200m,
                NguongTonToiThieu = 8.000m,
                KhoBeMacDinh = "Bể A2 - Nước mặn",
                MauNhomHex = "#0EA5E9"
            },
            new SanPhamPOSDTO
            {
                MaSKU = "TOM-CANG-XANH",
                TenSKU = "Tôm càng xanh sống",
                MaNhom = "NH01",
                TenNhom = "Tôm các loại",
                NguongKgGiaSi = 5.000m,
                GiaBanLe = 320000m,
                GiaBanSi = 285000m,
                SoLuongTon = 14.000m,
                NguongTonToiThieu = 6.000m,
                KhoBeMacDinh = "Bể N1 - Nước ngọt",
                MauNhomHex = "#0EA5E9"
            },
            new SanPhamPOSDTO
            {
                MaSKU = "CUA-THIT-CM",
                TenSKU = "Cua thịt Cà Mau (Y5)",
                MaNhom = "NH02",
                TenNhom = "Cua - Ghẹ",
                NguongKgGiaSi = 5.000m,
                GiaBanLe = 420000m,
                GiaBanSi = 375000m,
                SoLuongTon = 11.750m,
                NguongTonToiThieu = 7.000m,
                KhoBeMacDinh = "Bể B1 - Cua biển",
                MauNhomHex = "#F97316"
            },
            new SanPhamPOSDTO
            {
                MaSKU = "GHE-XANH-L1",
                TenSKU = "Ghẹ xanh sống loại 1",
                MaNhom = "NH02",
                TenNhom = "Cua - Ghẹ",
                NguongKgGiaSi = 5.000m,
                GiaBanLe = 460000m,
                GiaBanSi = 415000m,
                SoLuongTon = 5.000m,
                NguongTonToiThieu = 5.000m,
                KhoBeMacDinh = "Bể B2 - Ghẹ oxy",
                MauNhomHex = "#F97316"
            },
            new SanPhamPOSDTO
            {
                MaSKU = "CA-MU-DO",
                TenSKU = "Cá mú đỏ sống (1.5-2kg/con)",
                MaNhom = "NH03",
                TenNhom = "Cá biển tươi",
                NguongKgGiaSi = 10.000m,
                GiaBanLe = 540000m,
                GiaBanSi = 490000m,
                SoLuongTon = 22.300m,
                NguongTonToiThieu = 8.000m,
                KhoBeMacDinh = "Bể C1 - Cá sống",
                MauNhomHex = "#10B981"
            },
            new SanPhamPOSDTO
            {
                MaSKU = "CA-THU-PHAN",
                TenSKU = "Cá thu phấn tươi nguyên con",
                MaNhom = "NH03",
                TenNhom = "Cá biển tươi",
                NguongKgGiaSi = 10.000m,
                GiaBanLe = 260000m,
                GiaBanSi = 230000m,
                SoLuongTon = 31.000m,
                NguongTonToiThieu = 12.000m,
                KhoBeMacDinh = "Kho lạnh K1",
                MauNhomHex = "#10B981"
            },
            new SanPhamPOSDTO
            {
                MaSKU = "CA-BOP-KHOANH",
                TenSKU = "Cá bớp biển cắt khoanh",
                MaNhom = "NH03",
                TenNhom = "Cá biển tươi",
                NguongKgGiaSi = 10.000m,
                GiaBanLe = 245000m,
                GiaBanSi = 215000m,
                SoLuongTon = 3.500m,
                NguongTonToiThieu = 6.000m,
                KhoBeMacDinh = "Kho lạnh K1",
                MauNhomHex = "#10B981"
            },
            new SanPhamPOSDTO
            {
                MaSKU = "MUC-LA-CAU",
                TenSKU = "Mực lá câu tươi sống",
                MaNhom = "NH04",
                TenNhom = "Mực - Bạch tuộc",
                NguongKgGiaSi = 5.000m,
                GiaBanLe = 350000m,
                GiaBanSi = 315000m,
                SoLuongTon = 2.800m,
                NguongTonToiThieu = 5.000m,
                KhoBeMacDinh = "Bể M1 - Đá vảy",
                MauNhomHex = "#8B5CF6"
            },
            new SanPhamPOSDTO
            {
                MaSKU = "BACH-TUOC-BB",
                TenSKU = "Bạch tuộc baby làm sạch",
                MaNhom = "NH04",
                TenNhom = "Mực - Bạch tuộc",
                NguongKgGiaSi = 5.000m,
                GiaBanLe = 220000m,
                GiaBanSi = 195000m,
                SoLuongTon = 15.200m,
                NguongTonToiThieu = 5.000m,
                KhoBeMacDinh = "Kho lạnh K2",
                MauNhomHex = "#8B5CF6"
            },
            new SanPhamPOSDTO
            {
                MaSKU = "TOM-HUM-BONG",
                TenSKU = "Tôm hùm bông sống",
                MaNhom = "NH05",
                TenNhom = "Hàng cao cấp (chỉ bán lẻ)",
                NguongKgGiaSi = null,
                GiaBanLe = 1450000m,
                GiaBanSi = 1450000m,
                SoLuongTon = 6.400m,
                NguongTonToiThieu = 3.000m,
                KhoBeMacDinh = "Bể VIP1 - Lọc tuần hoàn",
                MauNhomHex = "#EC4899"
            },
            new SanPhamPOSDTO
            {
                MaSKU = "BAO-NGU-HQ",
                TenSKU = "Bào ngư Hàn Quốc sống",
                MaNhom = "NH05",
                TenNhom = "Hàng cao cấp (chỉ bán lẻ)",
                NguongKgGiaSi = null,
                GiaBanLe = 980000m,
                GiaBanSi = 980000m,
                SoLuongTon = 1.900m,
                NguongTonToiThieu = 2.500m,
                KhoBeMacDinh = "Bể VIP2 - Nước lạnh",
                MauNhomHex = "#EC4899"
            }
        ];
    }

    public static List<ChoDuyetHoanHangDTO> TaoDuLieuMauHoanHang()
    {
        return
        [
            new ChoDuyetHoanHangDTO
            {
                MaHoaDon = "HBS-20261208-004",
                TenKhachHang = "Nhà hàng Biển Đông",
                NgayGui = new DateTime(2026, 12, 8, 17, 25, 0),
                SoLuongHoanKg = 4.500m,
                GiaTriDuKien = 1867500m,
                ChiTietSanPham = "Ghẹ xanh sống loại 1 (4.500 kg)",
                LyDoHoan = "Khách báo 4.5kg ghẹ yếu khi giao tới bếp, đề nghị hoàn.",
                TrangThai = 2
            },
            new ChoDuyetHoanHangDTO
            {
                MaHoaDon = "HBS-20261208-007",
                TenKhachHang = "Quán Hải Sản 68",
                NgayGui = new DateTime(2026, 12, 8, 19, 10, 0),
                SoLuongHoanKg = 3.250m,
                GiaTriDuKien = 601250m,
                ChiTietSanPham = "Tôm thẻ chân trắng (3.250 kg)",
                LyDoHoan = "Giao dư so với đơn đặt ban đầu của bếp.",
                TrangThai = 2
            },
            new ChoDuyetHoanHangDTO
            {
                MaHoaDon = "HBS-20261208-009",
                TenKhachHang = "Bếp Ăn Khách Sạn Cửu Long",
                NgayGui = new DateTime(2026, 12, 8, 20, 5, 0),
                SoLuongHoanKg = 2.000m,
                GiaTriDuKien = 630000m,
                ChiTietSanPham = "Mực lá câu tươi sống (2.000 kg)",
                LyDoHoan = "Sai quy cách kích cỡ khách yêu cầu.",
                TrangThai = 2
            },
            new ChoDuyetHoanHangDTO
            {
                MaHoaDon = "HBS-20261208-001",
                TenKhachHang = "Nhà hàng Sông Xanh",
                NgayGui = new DateTime(2026, 12, 8, 11, 15, 0),
                SoLuongHoanKg = 1.500m,
                GiaTriDuKien = 510000m,
                ChiTietSanPham = "Tôm sú sống (1.500 kg)",
                LyDoHoan = "Đã thẩm định tái nhập bể.",
                TrangThai = 3
            }
        ];
    }
}

