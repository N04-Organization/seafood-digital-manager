using System.Globalization;
using GUI.DTO;
using Seafood.Shared.Contracts;

namespace GUI.BLL;

public static class HangHoaGiaBLL
{
    public static decimal TinhBienLaiPhanTram(decimal giaBan, decimal giaNhap)
    {
        if (giaBan <= 0m)
        {
            return 0m;
        }

        return Math.Round(((giaBan - giaNhap) / giaBan) * 100m, 1, MidpointRounding.AwayFromZero);
    }

    public static List<MatHangDTO> LocMatHang(
        IEnumerable<MatHangDTO> dsMatHang,
        string? tuKhoa,
        string? maNhom,
        string? maKhoBe,
        string? trangThai)
    {
        IEnumerable<MatHangDTO> query = dsMatHang;

        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            string kw = tuKhoa.Trim();
            query = query.Where(m =>
                m.MaSKU.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                m.TenMH.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(maNhom) && !string.Equals(maNhom, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(m => string.Equals(m.MaNhom, maNhom, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(maKhoBe) && !string.Equals(maKhoBe, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(m => string.Equals(m.MaKhoBe, maKhoBe, StringComparison.OrdinalIgnoreCase));
        }

        if (string.IsNullOrWhiteSpace(trangThai) || string.Equals(trangThai, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(m => m.DangKinhDoanh);
        }
        else
        {
            query = trangThai switch
            {
                "DangBan" => query.Where(m => m.DangKinhDoanh && !m.LaHangThanhLy),
                "DaKhoa" => query.Where(m => !m.DangKinhDoanh),
                "SapHetTon" => query.Where(m => m.DangKinhDoanh && m.LaCanhBaoTon),
                "ThanhLy" => query.Where(m => m.DangKinhDoanh && m.LaHangThanhLy),
                _ => query
            };
        }

        return query.ToList();
    }

    public static string? KiemTraHopLeMatHang(
        MatHangDTO mh,
        IEnumerable<MatHangDTO> dsHienCo,
        bool laThemMoi)
    {
        if (string.IsNullOrWhiteSpace(mh.MaSKU))
            return "Mã SKU không được để trống.";

        if (string.IsNullOrWhiteSpace(mh.TenMH))
            return "Tên mặt hàng không được để trống.";

        if (mh.MaNhomId <= 0)
            return "Vui lòng chọn nhóm hàng.";

        if (laThemMoi && dsHienCo.Any(x => string.Equals(x.MaSKU, mh.MaSKU.Trim(), StringComparison.OrdinalIgnoreCase)))
            return $"Mã SKU '{mh.MaSKU.Trim()}' đã tồn tại trong danh mục.";

        if (mh.GiaNhapGanNhat < 0m)
            return "Giá thu mua không được âm.";

        if (mh.GiaBanLe <= 0m || mh.GiaBanSi <= 0m)
            return "Giá bán lẻ và Giá bán sỉ đều phải lớn hơn 0.";

        if (mh.SoLuongTon < 0m || mh.NguongTonToiThieu < 0m)
            return "Số lượng tồn và ngưỡng tồn tối thiểu không được âm.";

        if (decimal.Round(mh.SoLuongTon, 3) != mh.SoLuongTon ||
            decimal.Round(mh.NguongTonToiThieu, 3) != mh.NguongTonToiThieu)
            return "Trọng lượng chỉ hỗ trợ tối đa 3 chữ số thập phân (DECIMAL 10,3).";

        return null;
    }

    public static void DongBoThongKeNhomVaKhoBe(
        IList<NhomHangDTO> dsNhom,
        IList<KhoBeDTO> dsKhoBe,
        IList<MatHangDTO> dsMatHang)
    {
        Dictionary<int, NhomHangDTO> mapNhom = dsNhom.ToDictionary(n => n.MaNhomId);
        Dictionary<int, KhoBeDTO> mapKho = dsKhoBe.ToDictionary(k => k.MaBeId);

        foreach (NhomHangDTO nhom in dsNhom) nhom.SoLuongSKU = 0;
        foreach (KhoBeDTO kho in dsKhoBe) kho.DangChuaKg = 0m;

        foreach (MatHangDTO mh in dsMatHang)
        {
            if (mapNhom.TryGetValue(mh.MaNhomId, out NhomHangDTO? nhom))
            {
                mh.MaNhom = nhom.MaNhom;
                mh.TenNhom = nhom.TenNhom;
                mh.NguongKgGiaSi = nhom.NguongKgGiaSi;
                nhom.SoLuongSKU++;
            }

            if (mh.MaBeId.HasValue && mapKho.TryGetValue(mh.MaBeId.Value, out KhoBeDTO? kho))
            {
                mh.MaKhoBe = kho.MaKhoBe;
                mh.TenKhoBe = kho.TenKhoBe;
                if (mh.DangKinhDoanh)
                {
                    kho.DangChuaKg += mh.SoLuongTon;
                }
            }
            else
            {
                mh.MaKhoBe = null;
                mh.TenKhoBe = "Chưa gán";
            }
        }
    }

    /// <summary>
    /// Quy ước lưu LoaiKhoBe & SucChuaKg gọn vào cột dbo.KhoBe.MoTa để giữ nguyên DB 100%.
    /// Định dạng: "Bể nước mặn | 80"
    /// </summary>
    public static string MaHoaMoTaKhoBe(string loaiKhoBe, decimal sucChuaKg)
        => $"{loaiKhoBe.Trim()} | {sucChuaKg.ToString("0.###", CultureInfo.InvariantCulture)}";

    public static (string LoaiKhoBe, decimal SucChuaKg) GiaiMaMoTaKhoBe(string? moTa)
    {
        if (string.IsNullOrWhiteSpace(moTa))
            return ("Bể nước mặn", 0m);

        string[] parts = moTa.Split('|', StringSplitOptions.TrimEntries);
        if (parts.Length >= 2
            && decimal.TryParse(parts[1].Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal kg)
            && kg >= 0m)
        {
            return (parts[0], kg);
        }

        string loai = moTa.Contains("đá", StringComparison.OrdinalIgnoreCase) || moTa.Contains("thanh lý", StringComparison.OrdinalIgnoreCase)
            ? "Kho lạnh / Đá vảy"
            : "Bể nước mặn";
        return (loai, 0m);
    }

    /// <summary>Chuyển danh sách LichSuBangGia từ API thành LichSuGiaDTO có sẵn Giá cũ & Chênh lệch.</summary>
    public static List<LichSuGiaDTO> ChuyenDoiLichSuGia(string maSKU, IReadOnlyList<LichSuBangGiaDto> apiRows)
    {
        // apiRows đã sắp giảm dần theo NgayApDung -> duyệt ngược từ cũ đến mới để gán GiaCu chính xác
        List<LichSuBangGiaDto> tangDan = apiRows.OrderBy(x => x.NgayApDung).ThenBy(x => x.MaLSG).ToList();
        List<LichSuGiaDTO> ketQua = new(tangDan.Count);

        decimal? leTruoc = null;
        decimal? siTruoc = null;

        foreach (LichSuBangGiaDto r in tangDan)
        {
            ketQua.Add(new LichSuGiaDTO
            {
                MaSKU = maSKU,
                NgayCapNhat = r.NgayApDung,
                GiaNhap = r.GiaThuMua,
                GiaBanLeCu = leTruoc ?? r.GiaBanLe,
                GiaBanLeMoi = r.GiaBanLe,
                GiaBanSiCu = siTruoc ?? r.GiaBanSi,
                GiaBanSiMoi = r.GiaBanSi,
                NguoiCapNhat = string.IsNullOrWhiteSpace(r.TenNguoiCapNhat) ? $"ND#{r.NguoiCapNhat}" : r.TenNguoiCapNhat,
                GhiChu = leTruoc is null ? "Khởi tạo bảng giá" : "Cập nhật bảng giá"
            });

            leTruoc = r.GiaBanLe;
            siTruoc = r.GiaBanSi;
        }

        ketQua.Reverse();
        return ketQua;
    }

    public static List<MatHangDTO> TaoDanhMucGoiYSKU(IEnumerable<MatHangDTO> dsHienCo)
        => dsHienCo.Select(m => new MatHangDTO
        {
            MaMH = m.MaMH,
            MaSKU = m.MaSKU,
            TenMH = m.TenMH,
            MaNhomId = m.MaNhomId,
            MaNhom = m.MaNhom
        }).ToList();
}
