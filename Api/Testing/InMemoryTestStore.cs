using Seafood.Shared.Contracts;

namespace Seafood.Api.Testing;

/// <summary>
/// Kho dữ liệu mẫu trên RAM (In-Memory) dùng để test độc lập phần nghiệp vụ Backend
/// (Ctrl + 2 Hàng hóa &amp; Giá, F10 Bán hàng POS) khi ngắt hoàn toàn kết nối SQL Server.
/// </summary>
public sealed class InMemoryTestStore
{
    public sealed class UserRecord
    {
        public int MaND { get; set; }
        public string TenDangNhap { get; set; } = string.Empty;
        public string MatKhauPlain { get; set; } = string.Empty;
        public string HoTen { get; set; } = string.Empty;
        public string? SoDienThoai { get; set; }
        public string VaiTro { get; set; } = UserRoles.NhanVien;
        public bool TrangThai { get; set; } = true;
        public bool BatBuocDoiMatKhau { get; set; }
        public DateTime NgayTao { get; set; } = DateTime.Now;
    }

    public sealed class OrderRecord
    {
        public HoaDonSummaryDto Header { get; set; } = new();
        public List<ChiTietHoaDonDto> Items { get; set; } = new();
        public List<LichSuNghiemThuDto> History { get; set; } = new();
        public List<XuLyHangHoanDto> Returns { get; set; } = new();
    }

    public object SyncRoot { get; } = new();

    public List<UserRecord> Users { get; } = new();
    public List<KhoBeDto> KhoBes { get; } = new();
    public List<NhomHangDto> NhomHangs { get; } = new();
    public List<MatHangAdminDto> MatHangs { get; } = new();
    public List<LichSuBangGiaDto> LichSuGias { get; } = new();
    public List<KhachHangDto> KhachHangs { get; } = new();
    public List<NhaCungCapDto> NhaCungCaps { get; } = new();
    public List<OrderRecord> Orders { get; } = new();
    public List<TheKhoDto> TheKhos { get; } = new();
    public List<PhieuThuDto> PhieuThus { get; } = new();
    public List<PhieuChiDto> PhieuChis { get; } = new();
    public List<SoCongNoDto> SoCongNos { get; } = new();
    public List<AuditLogDto> AuditLogs { get; } = new();

    private readonly Dictionary<string, int> _voucherCounters = new(StringComparer.OrdinalIgnoreCase);

    private int _nextUserId = 1;
    private int _nextKhoBeId = 1;
    private int _nextNhomHangId = 1;
    private int _nextMatHangId = 1;
    private long _nextLichSuGiaId = 1;
    private int _nextKhachHangId = 1;
    private int _nextNccId = 1;
    private long _nextHoaDonId = 1;
    private long _nextCthdId = 1;
    private long _nextTheKhoId = 1;
    private long _nextPhieuThuId = 1;
    private long _nextSoCongNoId = 1;
    private long _nextAuditLogId = 1;

    public InMemoryTestStore()
    {
        SeedSampleData();
    }

    public int NextUserId() => _nextUserId++;
    public int NextKhoBeId() => _nextKhoBeId++;
    public int NextNhomHangId() => _nextNhomHangId++;
    public int NextMatHangId() => _nextMatHangId++;
    public long NextLichSuGiaId() => _nextLichSuGiaId++;
    public int NextKhachHangId() => _nextKhachHangId++;
    public int NextNccId() => _nextNccId++;
    public long NextHoaDonId() => _nextHoaDonId++;
    public long NextCthdId() => _nextCthdId++;
    public long NextTheKhoId() => _nextTheKhoId++;
    public long NextPhieuThuId() => _nextPhieuThuId++;
    public long NextSoCongNoId() => _nextSoCongNoId++;
    public long NextAuditLogId() => _nextAuditLogId++;

    public string NextVoucherNumber(string loaiChungTu)
    {
        DateTime today = DateTime.Today;
        string key = $"{loaiChungTu}:{today:yyyyMMdd}";
        int seq = _voucherCounters.TryGetValue(key, out int current) ? current + 1 : 1;
        _voucherCounters[key] = seq;
        string suffix = seq < 10000 ? seq.ToString("D4") : seq.ToString();
        return $"{loaiChungTu}{today:yyyyMMdd}-{suffix}";
    }

    public string GetUserName(int maND) =>
        Users.FirstOrDefault(u => u.MaND == maND)?.HoTen ?? $"ND #{maND}";

    private void SeedSampleData()
    {
        DateTime seedTime = DateTime.Now.AddHours(-2);

        // 1. Tài khoản mẫu
        Users.AddRange(new[]
        {
            new UserRecord { MaND = NextUserId(), TenDangNhap = "admin", MatKhauPlain = "Admin@123", HoTen = "Chủ vựa Hải Sản (Test)", SoDienThoai = "0901000001", VaiTro = UserRoles.ChuSoHuu, TrangThai = true, NgayTao = seedTime },
            new UserRecord { MaND = NextUserId(), TenDangNhap = "nv_banhang1", MatKhauPlain = "Staff@123", HoTen = "Nguyễn Văn An (POS)", SoDienThoai = "0901000002", VaiTro = UserRoles.NhanVien, TrangThai = true, NgayTao = seedTime },
            new UserRecord { MaND = NextUserId(), TenDangNhap = "nv_nghiviec", MatKhauPlain = "Staff@123", HoTen = "Trần Văn Cũ (Đã khóa)", SoDienThoai = "0901000003", VaiTro = UserRoles.NhanVien, TrangThai = false, NgayTao = seedTime }
        });

        // 2. Kho bể mẫu
        KhoBes.AddRange(new[]
        {
            new KhoBeDto { MaBe = NextKhoBeId(), TenBe = "Bể 1 - Cua gạch & Y lớn", MoTa = "Nước mặn 25‰, sục oxy mạnh", TrangThai = true },
            new KhoBeDto { MaBe = NextKhoBeId(), TenBe = "Bể 2 - Cua thịt & Cua tứ", MoTa = "Bể phân loại hàng bán chạy", TrangThai = true },
            new KhoBeDto { MaBe = NextKhoBeId(), TenBe = "Bể 3 - Tôm hùm & Ghẹ xanh", MoTa = "Bể lạnh 18–20°C", TrangThai = true },
            new KhoBeDto { MaBe = NextKhoBeId(), TenBe = "Bể 4 - Hàng thanh lý / Cua ngộp", MoTa = "Ưu tiên xuất nhanh trong ngày", TrangThai = true }
        });

        // 3. Nhóm hàng mẫu (có ngưỡng kg giảm giá % cho khách lẻ, mặc định 0%)
        NhomHangs.AddRange(new[]
        {
            new NhomHangDto { MaNhom = NextNhomHangId(), TenNhom = "Cua biển Cà Mau", NguongKgGiaSi = 5m, PhanTramGiamGia = 0m, MoTa = "Đạt ngưỡng 5kg áp dụng % giảm giá theo cấu hình nhóm", TrangThai = true },
            new NhomHangDto { MaNhom = NextNhomHangId(), TenNhom = "Ghẹ xanh sống", NguongKgGiaSi = 5m, PhanTramGiamGia = 0m, MoTa = "Đạt ngưỡng 5kg áp dụng % giảm giá theo cấu hình nhóm", TrangThai = true },
            new NhomHangDto { MaNhom = NextNhomHangId(), TenNhom = "Tôm hùm bông", NguongKgGiaSi = 3m, PhanTramGiamGia = 0m, MoTa = "Đạt ngưỡng 3kg áp dụng % giảm giá theo cấu hình nhóm", TrangThai = true },
            new NhomHangDto { MaNhom = NextNhomHangId(), TenNhom = "Hàng thanh lý", NguongKgGiaSi = null, PhanTramGiamGia = 0m, MoTa = "Không áp giảm tự động theo ngưỡng kg", TrangThai = true }
        });

        // 4. Mặt hàng mẫu (đủ hàng tồn cao, hàng dưới ngưỡng cảnh báo, hàng thanh lý)
        AddSeedProduct("CUA-GACH-Y5", "Cua gạch son Y5 Cà Mau", 1, 1, 25.0m, 5.0m, 520000m, 620000m, 690000m, 530000m, seedTime);
        AddSeedProduct("CUA-THIT-Y3", "Cua thịt Y3 loại 1", 1, 2, 30.0m, 8.0m, 340000m, 410000m, 470000m, 350000m, seedTime);
        AddSeedProduct("CUA-TU", "Cua tứ (3–4 con/kg)", 1, 2, 18.0m, 5.0m, 240000m, 300000m, 350000m, 245000m, seedTime);
        AddSeedProduct("GHE-XANH-L1", "Ghẹ xanh sống loại 1", 2, 3, 4.0m, 5.0m, 430000m, 510000m, 580000m, 435000m, seedTime);
        AddSeedProduct("TOM-HUM-BONG", "Tôm hùm bông sống (0.8–1.2kg)", 3, 3, 12.0m, 3.0m, 1250000m, 1450000m, 1650000m, 1280000m, seedTime);
        AddSeedProduct("CUA-NGOP-TL", "Cua ngộp thanh lý", 4, 4, 6.0m, 0.0m, 120000m, 180000m, 200000m, 150000m, seedTime);

        // 5. Khách hàng mẫu (Lẻ mặc định, Lẻ quen, Nhà hàng, Đại lý, Khách bị khóa)
        KhachHangs.AddRange(new[]
        {
            new KhachHangDto { MaKH = NextKhachHangId(), TenKH = "Khách lẻ vãng lai", LoaiKhachHang = CustomerTypes.KhachLe, SoDienThoai = null, DiaChi = null, DuNoPhaiThu = 0m, LaMacDinh = true, TrangThai = true },
            new KhachHangDto { MaKH = NextKhachHangId(), TenKH = "Chị Lan (Khách lẻ quen)", LoaiKhachHang = CustomerTypes.KhachLe, SoDienThoai = "0909111222", DiaChi = "Quận Bình Thạnh, TP.HCM", DuNoPhaiThu = 0m, LaMacDinh = false, TrangThai = true },
            new KhachHangDto { MaKH = NextKhachHangId(), TenKH = "Nhà hàng Hải Sản Biển Đông", LoaiKhachHang = CustomerTypes.NhaHang, SoDienThoai = "0918222333", DiaChi = "Quận 1, TP.HCM", DuNoPhaiThu = 2500000m, LaMacDinh = false, TrangThai = true },
            new KhachHangDto { MaKH = NextKhachHangId(), TenKH = "Đại lý Hải Sản Minh Phát", LoaiKhachHang = CustomerTypes.DaiLy, SoDienThoai = "0933444555", DiaChi = "TP. Thủ Đức, TP.HCM", DuNoPhaiThu = 0m, LaMacDinh = false, TrangThai = true },
            new KhachHangDto { MaKH = NextKhachHangId(), TenKH = "Nhà hàng Phố Biển (Ngưng HĐ)", LoaiKhachHang = CustomerTypes.NhaHang, SoDienThoai = "0977888999", DiaChi = "Quận 7, TP.HCM", DuNoPhaiThu = 0m, LaMacDinh = false, TrangThai = false }
        });

        // 6. Nhà cung cấp mẫu
        NhaCungCaps.AddRange(new[]
        {
            new NhaCungCapDto { MaNCC = NextNccId(), TenNCC = "Vựa Cua Năm Căn - Chú Bảy", LoaiNCC = "ThuongLai", SoDienThoai = "0912345678", DiaChi = "Năm Căn, Cà Mau", DuNoPhaiTra = 0m, TrangThai = true },
            new NhaCungCapDto { MaNCC = NextNccId(), TenNCC = "Hộ nuôi Tôm Hùm Cam Ranh", LoaiNCC = "HoNuoi", SoDienThoai = "0987654321", DiaChi = "Cam Ranh, Khánh Hòa", DuNoPhaiTra = 0m, TrangThai = true }
        });
    }

    private void AddSeedProduct(
        string sku, string ten, int maNhom, int? maBe, decimal ton, decimal nguong,
        decimal giaMua, decimal giaSi, decimal giaLe, decimal giaVon, DateTime seedTime)
    {
        int maMH = NextMatHangId();
        string tenNhom = NhomHangs.First(n => n.MaNhom == maNhom).TenNhom;
        string? tenBe = maBe.HasValue ? KhoBes.FirstOrDefault(b => b.MaBe == maBe.Value)?.TenBe : null;

        MatHangs.Add(new MatHangAdminDto
        {
            MaMH = maMH,
            MaSKU = sku,
            TenMH = ten,
            MaNhom = maNhom,
            TenNhom = tenNhom,
            MaBe = maBe,
            TenBe = tenBe,
            SoLuongTon = ton,
            NguongTonToiThieu = nguong,
            GiaThuMua = giaMua,
            GiaBanSi = giaSi,
            GiaBanLe = giaLe,
            GiaVonBinhQuan = giaVon,
            TrangThai = true
        });

        LichSuGias.Add(new LichSuBangGiaDto
        {
            MaLSG = NextLichSuGiaId(),
            MaMH = maMH,
            GiaThuMua = giaMua,
            GiaBanSi = giaSi,
            GiaBanLe = giaLe,
            NgayApDung = seedTime,
            NguoiCapNhat = 1,
            TenNguoiCapNhat = GetUserName(1)
        });

        if (ton > 0)
        {
            TheKhos.Add(new TheKhoDto
            {
                MaTK = NextTheKhoId(),
                MaMH = maMH,
                MaSKU = sku,
                TenMH = ten,
                NgayGhiNhan = seedTime,
                LoaiGiaoDich = "TON_DAU_KY",
                SoChungTu = "DCT-SEED-0001",
                TonTruoc = 0m,
                SoLuongBienDong = ton,
                TonSau = ton,
                GiaVonTruoc = 0m,
                GiaVonSau = giaVon,
                NguoiThucHien = 1,
                TenNguoiThucHien = GetUserName(1),
                GhiChu = "Dữ liệu mẫu tồn đầu kỳ (In-Memory)"
            });
        }
    }
}
