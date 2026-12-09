using GUI.DTO;
using GUI.Services;
using Seafood.Shared.Contracts;

namespace GUI.BLL;

/// <summary>
/// Trạm đồng bộ dữ liệu tập trung giữa Seafood.Api (SQL Server V3) và các màn hình WPF.
/// </summary>
public static class KhoDuLieuChung
{
    private static readonly string[] BangMauNhom = ["#0070F4", "#0EA5E9", "#10B981", "#8B5CF6", "#F97316", "#EC4899"];
    private static readonly string[] BangMauNen = ["#DBEAFE", "#E0F2FE", "#D1FAE5", "#EDE9FE", "#FFEDD5", "#FCE7F3"];

    public static List<NhomHangDTO> DsNhomHang { get; private set; } = new();
    public static List<KhoBeDTO> DsKhoBe { get; private set; } = new();
    public static List<MatHangDTO> DsMatHang { get; private set; } = new();
    public static List<KhachHangDto> DsKhachHang { get; private set; } = new();
    public static List<NhaCungCapDto> DsNhaCungCap { get; private set; } = new();
    public static List<ChoDuyetHoanHangDTO> DsHoanHang { get; private set; } = new();
    public static List<CanhBaoTonKhoDTO> DsCanhBaoTon { get; private set; } = new();
    public static List<ChungTuGanNhatDTO> DsHoaDonDaTao { get; private set; } = new();

    public static decimal DoanhThuHomNay { get; private set; }
    public static int SoDonBanLeHomNay { get; private set; }
    public static int SoDonBanSiHomNay { get; private set; }
    public static int SoDonSiDangGiao { get; private set; }
    public static int PhienBanDuLieu { get; private set; }

    public static event Action? DuLieuThayDoi;

    public static void XoaTrangDuLieu()
    {
        DsNhomHang = new();
        DsKhoBe = new();
        DsMatHang = new();
        DsKhachHang = new();
        DsNhaCungCap = new();
        DsHoanHang = new();
        DsCanhBaoTon = new();
        DsHoaDonDaTao = new();
        DoanhThuHomNay = 0m;
        SoDonBanLeHomNay = 0;
        SoDonBanSiHomNay = 0;
        SoDonSiDangGiao = 0;
        PhienBanDuLieu++;
        DuLieuThayDoi?.Invoke();
    }

    /// <summary>Nạp toàn bộ danh mục, tồn kho, khách hàng, nhà cung cấp & số liệu điều hành từ Seafood.Api.</summary>
    public static async Task NapTuApiAsync(CancellationToken ct = default)
    {
        if (!SessionContext.IsAuthenticated)
        {
            return;
        }

        ApiClient api = ApiClient.Instance;
        DateTime homNay = DateTime.Today;

        Task<List<NhomHangDto>> tNhom = api.GetCategoriesAsync(ct);
        Task<List<KhoBeDto>> tKho = api.GetTanksAsync(ct);
        Task<List<KhachHangDto>> tKh = api.GetCustomersAsync(loai: null, onlyActive: true, ct: ct);
        Task<List<NhaCungCapDto>> tNcc = api.GetSuppliersAsync(onlyActive: true, ct: ct);
        Task<List<HoaDonChoXuLyDto>> tPending = api.GetPendingOrdersAsync(ct);
        Task<List<CanhBaoTonKhoDto>> tAlerts = api.GetLowStockAlertsAsync(ct);
        Task<List<HoaDonSummaryDto>> tOrdersToday = api.GetOrdersAsync(homNay, homNay, ct);

        if (SessionContext.IsOwner)
        {
            Task<List<MatHangAdminDto>> tAdminProducts = api.GetAdminProductsAsync(ct);
            await Task.WhenAll(tNhom, tKho, tKh, tNcc, tPending, tAlerts, tOrdersToday, tAdminProducts);

            CapNhatNhomVaKho(tNhom.Result, tKho.Result);
            DsMatHang = tAdminProducts.Result.Select(p => new MatHangDTO
            {
                MaMH = p.MaMH,
                MaSKU = p.MaSKU,
                TenMH = p.TenMH,
                MaNhomId = p.MaNhom,
                MaNhom = $"NH-{p.MaNhom:D2}",
                TenNhom = p.TenNhom,
                MaBeId = p.MaBe,
                MaKhoBe = p.MaBe.HasValue ? $"BE-{p.MaBe.Value:D2}" : null,
                TenKhoBe = p.TenBe ?? "Chưa gán",
                SoLuongTon = p.SoLuongTon,
                NguongTonToiThieu = p.NguongTonToiThieu,
                GiaNhapGanNhat = p.GiaThuMua,
                GiaVonBinhQuan = p.GiaVonBinhQuan,
                GiaBanSi = p.GiaBanSi,
                GiaBanLe = p.GiaBanLe,
                PhanLoaiHang = p.TenNhom.Contains("Thanh lý", StringComparison.OrdinalIgnoreCase) ? "Ngộp / Thanh lý" : "Tươi sống",
                DangKinhDoanh = p.TrangThai
            }).ToList();
        }
        else
        {
            Task<List<MatHangPosDto>> tPosProducts = api.GetPosProductsAsync(ct);
            await Task.WhenAll(tNhom, tKho, tKh, tNcc, tPending, tAlerts, tOrdersToday, tPosProducts);

            CapNhatNhomVaKho(tNhom.Result, tKho.Result);
            DsMatHang = tPosProducts.Result.Select(p => new MatHangDTO
            {
                MaMH = p.MaMH,
                MaSKU = p.MaSKU,
                TenMH = p.TenMH,
                MaNhomId = p.MaNhom,
                MaNhom = $"NH-{p.MaNhom:D2}",
                TenNhom = p.TenNhom,
                NguongKgGiaSi = p.NguongKgGiaSi,
                MaBeId = p.MaBe,
                MaKhoBe = p.MaBe.HasValue ? $"BE-{p.MaBe.Value:D2}" : null,
                TenKhoBe = p.TenBe ?? "Chưa gán",
                SoLuongTon = p.SoLuongTon,
                NguongTonToiThieu = p.NguongTonToiThieu,
                GiaNhapGanNhat = 0m,
                GiaVonBinhQuan = 0m,
                GiaBanSi = p.GiaBanSi,
                GiaBanLe = p.GiaBanLe,
                PhanLoaiHang = p.TenNhom.Contains("Thanh lý", StringComparison.OrdinalIgnoreCase) ? "Ngộp / Thanh lý" : "Tươi sống",
                DangKinhDoanh = true
            }).ToList();
        }

        HangHoaGiaBLL.DongBoThongKeNhomVaKhoBe(DsNhomHang, DsKhoBe, DsMatHang);

        DsKhachHang = tKh.Result;
        DsNhaCungCap = tNcc.Result;

        DsCanhBaoTon = tAlerts.Result.Select(a => new CanhBaoTonKhoDTO
        {
            MaMH = a.MaMH,
            MaSKU = a.MaSKU,
            TenSKU = a.TenMH,
            KhoBeMacDinh = a.TenBe ?? "Chưa gán",
            SoLuongTon = a.SoLuongTon,
            NguongTonToiThieu = a.NguongTonToiThieu
        }).ToList();

        List<HoaDonChoXuLyDto> pending = tPending.Result;
        SoDonSiDangGiao = pending.Count(x => x.TrangThai == 1);

        DsHoanHang = pending
            .Where(x => x.TrangThai == 2)
            .Select(x => new ChoDuyetHoanHangDTO
            {
                MaHD = x.MaHD,
                MaHoaDon = x.SoHoaDon,
                TenKhachHang = x.TenKH,
                NgayGui = x.NgayLap,
                SoLuongHoanKg = x.TongKgHoan,
                GiaTriDuKien = x.TongTien,
                ChiTietSanPham = $"Xuất {x.TongKgXuat:0.###} kg • Thực nhận {x.TongKgThucNhan:0.###} kg • Hoàn {x.TongKgHoan:0.###} kg",
                LyDoHoan = string.IsNullOrWhiteSpace(x.NguoiNghiemThu)
                    ? "Đơn sỉ có hàng hoàn đang chờ Chủ sở hữu thẩm định."
                    : $"Nghiệm thu bởi: {x.NguoiNghiemThu} • Tạm thu: {x.TienTamThu:N0} đ",
                TrangThai = x.TrangThai
            })
            .ToList();

        List<HoaDonSummaryDto> ordersToday = tOrdersToday.Result.Where(x => x.TrangThai != 4).ToList();
        DoanhThuHomNay = ordersToday.Where(x => x.TrangThai == 3).Sum(x => x.TongTien);
        SoDonBanLeHomNay = ordersToday.Count(x => x.LoaiDon == "BanLe");
        SoDonBanSiHomNay = ordersToday.Count(x => x.LoaiDon == "BanSi");

        PhienBanDuLieu++;
        DuLieuThayDoi?.Invoke();
    }

    private static void CapNhatNhomVaKho(List<NhomHangDto> nhomApi, List<KhoBeDto> khoApi)
    {
        DsNhomHang = nhomApi.Where(x => x.TrangThai).Select(n => new NhomHangDTO
        {
            MaNhomId = n.MaNhom,
            MaNhom = $"NH-{n.MaNhom:D2}",
            TenNhom = n.TenNhom,
            NguongKgGiaSi = n.NguongKgGiaSi,
            MoTa = n.MoTa ?? string.Empty
        }).ToList();

        DsKhoBe = khoApi.Where(x => x.TrangThai).Select(k =>
        {
            (string loai, decimal sucChua) = HangHoaGiaBLL.GiaiMaMoTaKhoBe(k.MoTa);
            return new KhoBeDTO
            {
                MaBeId = k.MaBe,
                MaKhoBe = $"BE-{k.MaBe:D2}",
                TenKhoBe = k.TenBe,
                LoaiKhoBe = loai,
                SucChuaKg = sucChua
            };
        }).ToList();
    }

    public static List<SanPhamPOSDTO> LayDanhSachSanPhamPOS()
    {
        return DsMatHang
            .Where(m => m.DangKinhDoanh)
            .Select(m =>
            {
                int colorIdx = Math.Abs(m.MaNhomId) % BangMauNhom.Length;
                return new SanPhamPOSDTO
                {
                    MaMH = m.MaMH,
                    MaSKU = m.MaSKU,
                    TenSKU = m.TenMH,
                    MaNhomId = m.MaNhomId,
                    MaNhom = m.MaNhom,
                    TenNhom = m.TenNhom,
                    NguongKgGiaSi = m.NguongKgGiaSi,
                    GiaThuMua = m.GiaNhapGanNhat,
                    GiaBanLe = m.GiaBanLe,
                    GiaBanSi = m.GiaBanSi,
                    SoLuongTon = m.SoLuongTon,
                    NguongTonToiThieu = m.NguongTonToiThieu,
                    KhoBeMacDinh = m.TenKhoBe,
                    MauNhomHex = BangMauNhom[colorIdx]
                };
            })
            .ToList();
    }

    public static List<CanhBaoTonKhoDTO> LayDanhSachCanhBaoTonKho() => DsCanhBaoTon.ToList();

    public static List<ChoDuyetHoanHangDTO> LayDanhSachChoDuyetHoanHang()
        => TinhGiaPOSBLL.LocChoDuyetHoanHang(DsHoanHang);

    public static int TinhTongSoCanhBao()
        => DsCanhBaoTon.Count + LayDanhSachChoDuyetHoanHang().Count;

    /// <summary>Biểu đồ giá trị tồn bể / cơ cấu theo nhóm hàng từ dữ liệu thực SQL Server.</summary>
    public static List<DoanhThuNhomDTO> LayThongKeDoanhThuTheoNhom()
    {
        List<(NhomHangDTO Nhom, decimal TongGiaTri, decimal TongKg)> nhomStats = DsNhomHang.Select(nhom =>
        {
            var spNhom = DsMatHang.Where(m => m.MaNhomId == nhom.MaNhomId && m.DangKinhDoanh).ToList();
            decimal tongKg = spNhom.Sum(m => m.SoLuongTon);
            decimal tongGiaTri = spNhom.Sum(m => Math.Round(m.SoLuongTon * m.GiaBanSi, 0));
            return (nhom, tongGiaTri, tongKg);
        }).ToList();

        decimal maxVal = Math.Max(1m, nhomStats.Select(x => x.TongGiaTri).DefaultIfEmpty(1m).Max());
        List<DoanhThuNhomDTO> ketQua = new();

        foreach (var (nhom, giaTri, kg) in nhomStats)
        {
            int idx = Math.Abs(nhom.MaNhomId) % BangMauNhom.Length;
            double width = giaTri <= 0m ? 0d : Math.Max(12d, (double)(giaTri / maxVal) * 260d);

            ketQua.Add(new DoanhThuNhomDTO
            {
                MaNhom = nhom.MaNhom,
                TenNhom = nhom.TenNhom,
                DoanhThu = giaTri,
                TongKgDaBan = kg,
                ChieuRongThanh = Math.Round(width, 1),
                MauHex = BangMauNhom[idx],
                MauNenBadgeHex = BangMauNen[idx]
            });
        }

        return ketQua.OrderByDescending(x => x.DoanhThu).ToList();
    }
}
