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

    /// <summary>
    /// Đồng bộ 100% quy tắc định giá phía SQL Server (usp_LapHoaDonBanHang):
    /// - Khách sỉ (Đại lý / Nhà hàng): luôn áp GiaBanSi từ kg đầu tiên.
    /// - Khách lẻ: gom tổng kg theo MaNhom, nếu đạt NguongKgGiaSi thì tự động áp GiaBanSi cho cả nhóm.
    /// </summary>
    public static void TinhLaiGiaTheoNhom(IList<DongGioHangDTO> gioHang, bool laKhachSi = false)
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
            bool datGiaSi = laKhachSi || (dong.NguongKgGiaSi.HasValue && tongNhom >= dong.NguongKgGiaSi.Value);

            dong.DangApGiaSi = datGiaSi;
            dong.DonGiaApDung = datGiaSi ? dong.GiaBanSi : dong.GiaBanLe;
            dong.ThanhTien = Math.Round(dong.SoLuongKg * dong.DonGiaApDung, 0, MidpointRounding.AwayFromZero);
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
