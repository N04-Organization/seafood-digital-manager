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

    public static decimal TinhTienDong(decimal soLuongKg, decimal donGiaApDung)
        => Math.Round(soLuongKg * donGiaApDung, 0, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Đồng bộ quy tắc định giá phía Backend:
    /// - Khách sỉ (Đại lý / Nhà hàng): áp GiaBanSi.
    /// - Khách lẻ: áp GiaBanLe.
    /// </summary>
    public static void TinhLaiGiaTheoNhom(IList<DongGioHangDTO> gioHang, bool laKhachSi = false)
    {
        for (int i = 0; i < gioHang.Count; i++)
        {
            DongGioHangDTO dong = gioHang[i];
            dong.STT = i + 1;
            dong.DangApGiaSi = laKhachSi;
            dong.DonGiaApDung = laKhachSi ? dong.GiaBanSi : dong.GiaBanLe;
            dong.ThanhTien = TinhTienDong(dong.SoLuongKg, dong.DonGiaApDung);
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
