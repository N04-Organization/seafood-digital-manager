using System.Data;
using Dapper;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public static class TvpBuilder
{
    public static SqlMapper.ICustomQueryParameter ToChiTietThuMuaTvp(IEnumerable<PhieuThuMuaItemRequest> items)
    {
        var table = new DataTable();
        table.Columns.Add("MaMH", typeof(int));
        table.Columns.Add("SoLuong", typeof(decimal));
        table.Columns.Add("DonGiaNhap", typeof(decimal));

        foreach (var item in items)
            table.Rows.Add(item.MaMH, item.SoLuong, item.DonGiaNhap);

        return table.AsTableValuedParameter("dbo.UDT_ChiTietThuMua");
    }

    public static SqlMapper.ICustomQueryParameter ToChiTietBanHangTvp(IEnumerable<HoaDonItemRequest> items)
    {
        var table = new DataTable();
        table.Columns.Add("MaMH", typeof(int));
        table.Columns.Add("SoLuong", typeof(decimal));

        foreach (var item in items)
            table.Rows.Add(item.MaMH, item.SoLuong);

        return table.AsTableValuedParameter("dbo.UDT_ChiTietBanHang");
    }

    public static SqlMapper.ICustomQueryParameter ToNghiemThuTvp(IEnumerable<NghiemThuItemRequest> items)
    {
        var table = new DataTable();
        table.Columns.Add("MaCTHD", typeof(long));
        table.Columns.Add("SoLuongThucNhan", typeof(decimal));

        foreach (var item in items)
            table.Rows.Add(item.MaCTHD, item.SoLuongThucNhan);

        return table.AsTableValuedParameter("dbo.UDT_NghiemThuChiTiet");
    }

    public static SqlMapper.ICustomQueryParameter ToXuLyHangHoanTvp(IEnumerable<XuLyHangHoanItemRequest> items)
    {
        var table = new DataTable();
        table.Columns.Add("MaCTHD", typeof(long));
        table.Columns.Add("SoLuong", typeof(decimal));
        table.Columns.Add("HuongXuLy", typeof(byte));
        table.Columns.Add("MaMHDich", typeof(int));
        table.Columns.Add("GhiChu", typeof(string));

        foreach (var item in items)
            table.Rows.Add(
                item.MaCTHD,
                item.SoLuong,
                item.HuongXuLy,
                item.MaMHDich.HasValue ? item.MaMHDich.Value : DBNull.Value,
                (object?)item.GhiChu ?? DBNull.Value);

        return table.AsTableValuedParameter("dbo.UDT_XuLyHangHoan");
    }

    public static SqlMapper.ICustomQueryParameter ToDieuChinhTonTvp(IEnumerable<DieuChinhTonItemRequest> items)
    {
        var table = new DataTable();
        table.Columns.Add("MaMH", typeof(int));
        table.Columns.Add("SoLuongBienDong", typeof(decimal));
        table.Columns.Add("DonGiaVon", typeof(decimal));

        foreach (var item in items)
            table.Rows.Add(
                item.MaMH,
                item.SoLuongBienDong,
                item.DonGiaVon.HasValue ? item.DonGiaVon.Value : DBNull.Value);

        return table.AsTableValuedParameter("dbo.UDT_DieuChinhTon");
    }
}
