using System.Globalization;
using GUI.DTO;

namespace GUI.BLL;

public static class TinhGiaPOSBLL
{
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

    public static bool LaChuoiNhapKgTrongGioiHan(string text, decimal tonToiDa)
    {
        if (!LaChuoiNhapKgHopLe(text))
        {
            return false;
        }

        if (string.IsNullOrEmpty(text))
        {
            return true;
        }

        string chuanHoa = text.Trim().Replace(',', '.');
        if (chuanHoa == ".")
        {
            return true;
        }

        return decimal.TryParse(chuanHoa, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal giaTri)
            && giaTri <= tonToiDa;
    }

    public static decimal TinhSoLuongSauKhiTang(decimal soLuongHienTai, decimal buocTang, decimal tonToiDa)
    {
        if (tonToiDa <= 0m || soLuongHienTai >= tonToiDa)
        {
            return Math.Min(soLuongHienTai, Math.Max(0m, tonToiDa));
        }

        return Math.Min(tonToiDa, Math.Round(soLuongHienTai + buocTang, 3));
    }

    public static bool LaChuoiNhapPhanTramHopLe(string text)
    {
        if (string.IsNullOrEmpty(text)) return true;

        string chuanHoa = text.Replace(',', '.');
        int soDauCham = 0;
        foreach (char c in chuanHoa)
        {
            if (c == '.')
            {
                soDauCham++;
                if (soDauCham > 1) return false;
            }
            else if (c < '0' || c > '9')
            {
                return false;
            }
        }

        string[] phan = chuanHoa.Split('.');
        string phanNguyen = phan[0];
        string phanThapPhan = phan.Length > 1 ? phan[1] : string.Empty;
        return phanNguyen.Length <= 3 && phanThapPhan.Length <= 2;
    }

    public static bool TryParsePhanTramGiamGia(string? text, out decimal phanTram)
    {
        phanTram = 0m;
        if (string.IsNullOrWhiteSpace(text)) return true;

        string chuanHoa = text.Trim().Replace(',', '.');
        if (chuanHoa == "." || !LaChuoiNhapPhanTramHopLe(chuanHoa)) return false;

        if (!decimal.TryParse(chuanHoa, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal giaTri))
            return false;

        if (giaTri < 0m || giaTri > 100m) return false;

        phanTram = Math.Round(giaTri, 2, MidpointRounding.AwayFromZero);
        return true;
    }

    public static (decimal ThanhTienGoc, decimal TienGiamGia, decimal ThanhTien) TinhTienDong(
        decimal soLuongKg,
        decimal donGiaApDung,
        decimal phanTramGiamGia)
    {
        decimal phanTram = Math.Round(Math.Clamp(phanTramGiamGia, 0m, 100m), 2, MidpointRounding.AwayFromZero);
        decimal thanhTienGoc = Math.Round(soLuongKg * donGiaApDung, 0, MidpointRounding.AwayFromZero);
        decimal tienGiam = Math.Round(thanhTienGoc * phanTram / 100m, 0, MidpointRounding.AwayFromZero);
        return (thanhTienGoc, tienGiam, thanhTienGoc - tienGiam);
    }

    /// <summary>
    /// Đồng bộ 100% quy tắc định giá phía Backend / SQL Server:
    /// - Khách sỉ (Đại lý / Nhà hàng): luôn áp GiaBanSi, không giảm giá % từng dòng.
    /// - Khách lẻ: luôn giữ nguyên GiaBanLe; gom tổng kg theo MaNhom, nếu đạt NguongKgGiaSi
    ///   và nhóm có PhanTramGiamGia > 0 thì tự động giảm % trên thành tiền từng dòng (Chủ sở hữu có thể ghi đè tay).
    /// </summary>
    public static void TinhLaiGiaTheoNhom(IList<DongGioHangDTO> gioHang, bool laKhachSi = false, bool laChuSoHuu = false)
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
            dong.LaCheDoBanSi = laKhachSi;
            dong.ChoPhepSuaGiamGia = laChuSoHuu && !laKhachSi;
            dong.DangApGiaSi = laKhachSi;
            dong.DonGiaApDung = laKhachSi ? dong.GiaBanSi : dong.GiaBanLe;

            decimal tongNhom = tongKgTheoNhom[dong.MaNhom];
            decimal phanTramTuDong = (!laKhachSi
                && dong.NguongKgGiaSi.HasValue
                && tongNhom >= dong.NguongKgGiaSi.Value
                && dong.PhanTramGiamGiaNhom > 0m)
                ? Math.Round(Math.Clamp(dong.PhanTramGiamGiaNhom, 0m, 100m), 2, MidpointRounding.AwayFromZero)
                : 0m;
            dong.PhanTramGiamTuDong = phanTramTuDong;

            if (laKhachSi)
            {
                dong.DaChinhTayGiamGia = false;
                dong.PhanTramGiamGia = 0m;
            }
            else if (!laChuSoHuu || !dong.DaChinhTayGiamGia)
            {
                dong.DaChinhTayGiamGia = false;
                dong.PhanTramGiamGia = phanTramTuDong;
            }

            (decimal thanhTienGoc, _, decimal thanhTienSauGiam) = TinhTienDong(
                dong.SoLuongKg,
                dong.DonGiaApDung,
                dong.PhanTramGiamGia);
            dong.ThanhTienGoc = thanhTienGoc;
            dong.ThanhTien = thanhTienSauGiam;
        }
    }

    public static List<CanhBaoTonKhoDTO> LocCanhBaoTonKho(IEnumerable<SanPhamPOSDTO> dsSanPham)
    {
        return dsSanPham
            .Where(sp => sp.NguongTonToiThieu > 0m && sp.SoLuongTon <= sp.NguongTonToiThieu)
            .OrderBy(sp => sp.SoLuongTon)
            .Select(sp => new CanhBaoTonKhoDTO
            {
                MaMH = sp.MaMH,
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

    public static List<SanPhamPOSDTO> LayDanhSachSanPhamChung()
        => KhoDuLieuChung.LayDanhSachSanPhamPOS();
}
