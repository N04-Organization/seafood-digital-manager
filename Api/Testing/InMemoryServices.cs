using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Seafood.Api.Common;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Testing;

public sealed class InMemoryAuthService : IAuthService
{
    private readonly InMemoryTestStore _store;
    private readonly IConfiguration _config;

    public InMemoryAuthService(InMemoryTestStore store, IConfiguration config)
    {
        _store = store;
        _config = config;
    }

    public Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.TenDangNhap) || string.IsNullOrWhiteSpace(request.MatKhau))
        {
            throw new BusinessException("INVALID_CREDENTIALS", "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.", 400);
        }

        lock (_store.SyncRoot)
        {
            var user = _store.Users.FirstOrDefault(u =>
                string.Equals(u.TenDangNhap, request.TenDangNhap.Trim(), StringComparison.OrdinalIgnoreCase));

            if (user is null)
            {
                throw new BusinessException("INVALID_CREDENTIALS", "Tên đăng nhập hoặc mật khẩu không đúng.", 401);
            }

            if (!user.TrangThai)
            {
                throw new BusinessException("ACCOUNT_DISABLED", "Tài khoản đã bị vô hiệu hóa.", 403);
            }

            if (!string.Equals(user.MatKhauPlain, request.MatKhau, StringComparison.Ordinal))
            {
                throw new BusinessException("INVALID_CREDENTIALS", "Tên đăng nhập hoặc mật khẩu không đúng.", 401);
            }

            var (token, expiresAt) = GenerateJwtToken(user);
            return Task.FromResult(new LoginResponse(
                token,
                expiresAt,
                new CurrentUserDto(user.MaND, user.TenDangNhap, user.HoTen, user.VaiTro),
                user.BatBuocDoiMatKhau));
        }
    }

    public Task ChangePasswordAsync(int maND, string username, ChangePasswordRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.MatKhauMoi) || request.MatKhauMoi.Length < 6)
        {
            throw new BusinessException("WEAK_PASSWORD", "Mật khẩu mới phải có ít nhất 6 ký tự.", 400);
        }

        lock (_store.SyncRoot)
        {
            var user = _store.Users.FirstOrDefault(u => u.MaND == maND && u.TrangThai);
            if (user is null)
            {
                throw new BusinessException("RESOURCE_NOT_FOUND", "Tài khoản không tồn tại hoặc đã bị khóa.", 404);
            }

            if (!string.Equals(user.MatKhauPlain, request.MatKhauHienTai, StringComparison.Ordinal))
            {
                throw new BusinessException("WRONG_CURRENT_PASSWORD", "Mật khẩu hiện tại không chính xác.", 400);
            }

            user.MatKhauPlain = request.MatKhauMoi;
            user.BatBuocDoiMatKhau = false;
            return Task.CompletedTask;
        }
    }

    public Task<bool> IsUserActiveAsync(int maND, CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            var user = _store.Users.FirstOrDefault(u => u.MaND == maND);
            return Task.FromResult(user is not null && user.TrangThai);
        }
    }

    private (string Token, DateTime ExpiresAtUtc) GenerateJwtToken(InMemoryTestStore.UserRecord user)
    {
        var jwtSection = _config.GetSection("Jwt");
        var key = Environment.GetEnvironmentVariable("SEAFOOD_JWT_KEY");
        if (string.IsNullOrWhiteSpace(key))
            key = jwtSection["Key"] ?? throw new InvalidOperationException("Thiếu cấu hình Jwt:Key.");
        var issuer = jwtSection["Issuer"] ?? "SeafoodDigitalManager.Api";
        var audience = jwtSection["Audience"] ?? "SeafoodDigitalManager.Clients";
        var expireMinutes = int.TryParse(jwtSection["ExpireMinutes"], out var mins) ? mins : 480;

        var expiresAt = DateTime.UtcNow.AddMinutes(expireMinutes);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.MaND.ToString()),
            new Claim(JwtRegisteredClaimNames.Sub, user.MaND.ToString()),
            new Claim(ClaimTypes.Name, user.TenDangNhap),
            new Claim(ClaimTypes.Role, user.VaiTro),
            new Claim("full_name", user.HoTen)
        };

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var creds = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expiresAt,
            signingCredentials: creds);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}

public sealed class InMemoryCatalogService : ICatalogService
{
    private readonly InMemoryTestStore _store;

    public InMemoryCatalogService(InMemoryTestStore store) => _store = store;

    private void EnsureOwner(int maChuSoHuu, string msg)
    {
        bool ok = _store.Users.Any(u => u.MaND == maChuSoHuu && u.VaiTro == UserRoles.ChuSoHuu && u.TrangThai);
        if (!ok) throw new BusinessException("FORBIDDEN_ACTION", msg, 403);
    }

    public Task<IReadOnlyList<KhoBeDto>> GetKhoBeAsync(CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            IReadOnlyList<KhoBeDto> list = _store.KhoBes.OrderBy(k => k.MaBe).ToList();
            return Task.FromResult(list);
        }
    }

    public Task<int> SaveKhoBeAsync(int maChuSoHuu, SaveKhoBeRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.TenBe))
            throw new BusinessException("INVALID_TANK_NAME", "Tên kho bể không được để trống.", 400);

        lock (_store.SyncRoot)
        {
            EnsureOwner(maChuSoHuu, "Chỉ Chủ sở hữu mới có quyền quản lý danh mục bể chứa.");

            string tenBe = request.TenBe.Trim();
            string? moTa = string.IsNullOrWhiteSpace(request.MoTa) ? null : request.MoTa.Trim();

            if (_store.KhoBes.Any(k => k.MaBe != request.MaBe && string.Equals(k.TenBe, tenBe, StringComparison.OrdinalIgnoreCase)))
                throw new BusinessException("DUPLICATE_DATA", "Tên kho bể đã tồn tại.", 409);

            if (request.MaBe is null)
            {
                int id = _store.NextKhoBeId();
                _store.KhoBes.Add(new KhoBeDto { MaBe = id, TenBe = tenBe, MoTa = moTa, TrangThai = request.TrangThai });
                return Task.FromResult(id);
            }

            var existing = _store.KhoBes.FirstOrDefault(k => k.MaBe == request.MaBe.Value)
                ?? throw new BusinessException("RESOURCE_NOT_FOUND", "Kho bể không tồn tại.", 404);

            existing.TenBe = tenBe;
            existing.MoTa = moTa;
            existing.TrangThai = request.TrangThai;

            foreach (var mh in _store.MatHangs.Where(m => m.MaBe == existing.MaBe))
                mh.TenBe = tenBe;

            return Task.FromResult(existing.MaBe);
        }
    }

    public Task<IReadOnlyList<NhomHangDto>> GetNhomHangAsync(CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            IReadOnlyList<NhomHangDto> list = _store.NhomHangs.OrderBy(n => n.MaNhom).ToList();
            return Task.FromResult(list);
        }
    }

    public Task<int> SaveNhomHangAsync(int maChuSoHuu, SaveNhomHangRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.TenNhom))
            throw new BusinessException("INVALID_CATEGORY_NAME", "Tên nhóm hàng không được để trống.", 400);

        if (request.NguongKgGiaSi is <= 0)
            throw new BusinessException("INVALID_WHOLESALE_THRESHOLD", "Ngưỡng giảm (kg) phải lớn hơn 0 (hoặc để trống).", 400);

        if (request.PhanTramGiamGia < 0m || request.PhanTramGiamGia > 100m)
            throw new BusinessException("INVALID_DISCOUNT_PERCENT", "Phần trăm giảm giá của nhóm hàng phải nằm trong khoảng từ 0% đến 100%.", 400);

        lock (_store.SyncRoot)
        {
            EnsureOwner(maChuSoHuu, "Chỉ Chủ sở hữu mới có quyền quản lý nhóm hàng.");

            string tenNhom = request.TenNhom.Trim();
            string? moTa = string.IsNullOrWhiteSpace(request.MoTa) ? null : request.MoTa.Trim();
            decimal phanTramGiamGia = Math.Round(request.PhanTramGiamGia, 2, MidpointRounding.AwayFromZero);

            if (_store.NhomHangs.Any(n => n.MaNhom != request.MaNhom && string.Equals(n.TenNhom, tenNhom, StringComparison.OrdinalIgnoreCase)))
                throw new BusinessException("DUPLICATE_DATA", "Tên nhóm hàng đã tồn tại.", 409);

            if (request.MaNhom is null)
            {
                int id = _store.NextNhomHangId();
                _store.NhomHangs.Add(new NhomHangDto
                {
                    MaNhom = id,
                    TenNhom = tenNhom,
                    NguongKgGiaSi = request.NguongKgGiaSi,
                    PhanTramGiamGia = phanTramGiamGia,
                    MoTa = moTa,
                    TrangThai = request.TrangThai
                });
                return Task.FromResult(id);
            }

            var existing = _store.NhomHangs.FirstOrDefault(n => n.MaNhom == request.MaNhom.Value)
                ?? throw new BusinessException("RESOURCE_NOT_FOUND", "Nhóm hàng không tồn tại.", 404);

            existing.TenNhom = tenNhom;
            existing.NguongKgGiaSi = request.NguongKgGiaSi;
            existing.PhanTramGiamGia = phanTramGiamGia;
            existing.MoTa = moTa;
            existing.TrangThai = request.TrangThai;

            foreach (var mh in _store.MatHangs.Where(m => m.MaNhom == existing.MaNhom))
                mh.TenNhom = tenNhom;

            return Task.FromResult(existing.MaNhom);
        }
    }

    public Task<IReadOnlyList<MatHangPosDto>> GetMatHangPosAsync(string? keyword, int? maNhom, CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            string? kw = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim();
            IReadOnlyList<MatHangPosDto> list = _store.MatHangs
                .Where(m => m.TrangThai)
                .Where(m => !maNhom.HasValue || m.MaNhom == maNhom.Value)
                .Where(m => kw is null
                    || m.TenMH.Contains(kw, StringComparison.OrdinalIgnoreCase)
                    || m.MaSKU.Contains(kw, StringComparison.OrdinalIgnoreCase))
                .OrderBy(m => m.MaNhom).ThenBy(m => m.MaSKU)
                .Select(m =>
                {
                    var nhom = _store.NhomHangs.FirstOrDefault(n => n.MaNhom == m.MaNhom);
                    return new MatHangPosDto
                    {
                        MaMH = m.MaMH,
                        MaSKU = m.MaSKU,
                        TenMH = m.TenMH,
                        MaNhom = m.MaNhom,
                        TenNhom = nhom?.TenNhom ?? m.TenNhom,
                        NguongKgGiaSi = nhom?.NguongKgGiaSi,
                        PhanTramGiamGia = nhom?.PhanTramGiamGia ?? 0m,
                        MaBe = m.MaBe,
                        TenBe = m.TenBe,
                        SoLuongTon = m.SoLuongTon,
                        NguongTonToiThieu = m.NguongTonToiThieu,
                        GiaBanSi = m.GiaBanSi,
                        GiaBanLe = m.GiaBanLe,
                        CanhBaoSapHet = m.SoLuongTon <= m.NguongTonToiThieu
                    };
                })
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<IReadOnlyList<MatHangAdminDto>> GetMatHangAdminAsync(string? keyword, int? maNhom, bool? trangThai, CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            string? kw = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim();
            IReadOnlyList<MatHangAdminDto> list = _store.MatHangs
                .Where(m => !maNhom.HasValue || m.MaNhom == maNhom.Value)
                .Where(m => !trangThai.HasValue || m.TrangThai == trangThai.Value)
                .Where(m => kw is null
                    || m.TenMH.Contains(kw, StringComparison.OrdinalIgnoreCase)
                    || m.MaSKU.Contains(kw, StringComparison.OrdinalIgnoreCase))
                .OrderBy(m => m.MaNhom).ThenBy(m => m.MaSKU)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<int> CreateMatHangAsync(int maChuSoHuu, CreateMatHangRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.MaSKU) || string.IsNullOrWhiteSpace(request.TenMH))
            throw new BusinessException("BUSINESS_RULE_50112", "Mã SKU và tên mặt hàng không được để trống.", 400);

        if (request.NguongTonToiThieu < 0)
            throw new BusinessException("BUSINESS_RULE_50111", "Ngưỡng tồn tối thiểu không được âm.", 400);

        if (request.GiaThuMua < 0 || request.GiaBanSi <= 0 || request.GiaBanLe <= 0)
            throw new BusinessException("BUSINESS_RULE_50014", "Giá bán sỉ/lẻ phải > 0 và giá thu mua không được âm.", 400);

        lock (_store.SyncRoot)
        {
            EnsureOwner(maChuSoHuu, "Chỉ Chủ sở hữu mới có quyền tạo mặt hàng mới.");

            string sku = request.MaSKU.Trim();
            string ten = request.TenMH.Trim();

            if (_store.MatHangs.Any(m => string.Equals(m.MaSKU, sku, StringComparison.OrdinalIgnoreCase)))
                throw new BusinessException("DUPLICATE_DATA", "Mã SKU đã tồn tại.", 409);

            var nhom = _store.NhomHangs.FirstOrDefault(n => n.MaNhom == request.MaNhom)
                ?? throw new BusinessException("BUSINESS_RULE_50114", "Nhóm hàng không tồn tại.", 400);

            KhoBeDto? be = null;
            if (request.MaBe.HasValue)
            {
                be = _store.KhoBes.FirstOrDefault(b => b.MaBe == request.MaBe.Value)
                    ?? throw new BusinessException("BUSINESS_RULE_50115", "Kho bể không tồn tại.", 400);
            }

            int maMH = _store.NextMatHangId();
            _store.MatHangs.Add(new MatHangAdminDto
            {
                MaMH = maMH,
                MaSKU = sku,
                TenMH = ten,
                MaNhom = nhom.MaNhom,
                TenNhom = nhom.TenNhom,
                MaBe = be?.MaBe,
                TenBe = be?.TenBe,
                SoLuongTon = 0m,
                NguongTonToiThieu = request.NguongTonToiThieu,
                GiaThuMua = request.GiaThuMua,
                GiaBanSi = request.GiaBanSi,
                GiaBanLe = request.GiaBanLe,
                GiaVonBinhQuan = 0m,
                TrangThai = true
            });

            _store.LichSuGias.Add(new LichSuBangGiaDto
            {
                MaLSG = _store.NextLichSuGiaId(),
                MaMH = maMH,
                GiaThuMua = request.GiaThuMua,
                GiaBanSi = request.GiaBanSi,
                GiaBanLe = request.GiaBanLe,
                NgayApDung = DateTime.Now,
                NguoiCapNhat = maChuSoHuu,
                TenNguoiCapNhat = _store.GetUserName(maChuSoHuu)
            });

            return Task.FromResult(maMH);
        }
    }

    public Task UpdateMatHangAsync(int maChuSoHuu, int maMH, UpdateMatHangRequest request, CancellationToken ct = default)
    {
        if (request.NguongTonToiThieu < 0)
            throw new BusinessException("BUSINESS_RULE_50111", "Ngưỡng tồn tối thiểu không được âm.", 400);

        if (string.IsNullOrWhiteSpace(request.MaSKU) || string.IsNullOrWhiteSpace(request.TenMH))
            throw new BusinessException("BUSINESS_RULE_50112", "Mã SKU và tên mặt hàng không được để trống.", 400);

        lock (_store.SyncRoot)
        {
            EnsureOwner(maChuSoHuu, "Chỉ Chủ sở hữu mới có quyền cập nhật thông tin mặt hàng.");

            string sku = request.MaSKU.Trim();
            string ten = request.TenMH.Trim();

            if (_store.MatHangs.Any(m => m.MaMH != maMH && string.Equals(m.MaSKU, sku, StringComparison.OrdinalIgnoreCase)))
                throw new BusinessException("DUPLICATE_DATA", "Mã SKU đã tồn tại.", 409);

            var nhom = _store.NhomHangs.FirstOrDefault(n => n.MaNhom == request.MaNhom && (!request.TrangThai || n.TrangThai))
                ?? throw new BusinessException("BUSINESS_RULE_50114", "Nhóm hàng không tồn tại hoặc đã ngưng sử dụng.", 400);

            KhoBeDto? be = null;
            if (request.MaBe.HasValue)
            {
                be = _store.KhoBes.FirstOrDefault(b => b.MaBe == request.MaBe.Value && (!request.TrangThai || b.TrangThai))
                    ?? throw new BusinessException("BUSINESS_RULE_50115", "Kho bể không tồn tại hoặc đã ngưng sử dụng.", 400);
            }

            var mh = _store.MatHangs.FirstOrDefault(m => m.MaMH == maMH)
                ?? throw new BusinessException("RESOURCE_NOT_FOUND", "Mặt hàng không tồn tại.", 404);

            mh.MaSKU = sku;
            mh.TenMH = ten;
            mh.MaNhom = nhom.MaNhom;
            mh.TenNhom = nhom.TenNhom;
            mh.MaBe = be?.MaBe;
            mh.TenBe = be?.TenBe;
            mh.NguongTonToiThieu = request.NguongTonToiThieu;
            mh.TrangThai = request.TrangThai;

            return Task.CompletedTask;
        }
    }

    public Task UpdatePriceAsync(int maChuSoHuu, int maMH, UpdatePriceRequest request, CancellationToken ct = default)
    {
        if (request.GiaThuMua < 0 || request.GiaBanSi <= 0 || request.GiaBanLe <= 0)
            throw new BusinessException("BUSINESS_RULE_50016", "Giá bán sỉ/lẻ phải > 0 và giá thu mua không được âm.", 400);

        lock (_store.SyncRoot)
        {
            EnsureOwner(maChuSoHuu, "Chỉ Chủ sở hữu mới có quyền cập nhật bảng giá.");

            var mh = _store.MatHangs.FirstOrDefault(m => m.MaMH == maMH)
                ?? throw new BusinessException("RESOURCE_NOT_FOUND", "Mặt hàng không tồn tại.", 404);

            mh.GiaThuMua = request.GiaThuMua;
            mh.GiaBanSi = request.GiaBanSi;
            mh.GiaBanLe = request.GiaBanLe;

            _store.LichSuGias.Add(new LichSuBangGiaDto
            {
                MaLSG = _store.NextLichSuGiaId(),
                MaMH = maMH,
                GiaThuMua = request.GiaThuMua,
                GiaBanSi = request.GiaBanSi,
                GiaBanLe = request.GiaBanLe,
                NgayApDung = DateTime.Now,
                NguoiCapNhat = maChuSoHuu,
                TenNguoiCapNhat = _store.GetUserName(maChuSoHuu)
            });

            return Task.CompletedTask;
        }
    }

    public Task<IReadOnlyList<LichSuBangGiaDto>> GetLichSuBangGiaAsync(int maMH, CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            IReadOnlyList<LichSuBangGiaDto> list = _store.LichSuGias
                .Where(x => x.MaMH == maMH)
                .OrderByDescending(x => x.NgayApDung).ThenByDescending(x => x.MaLSG)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<IReadOnlyList<NguoiDungDto>> GetNguoiDungAsync(CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            IReadOnlyList<NguoiDungDto> list = _store.Users.Select(u => new NguoiDungDto
            {
                MaND = u.MaND,
                TenDangNhap = u.TenDangNhap,
                HoTen = u.HoTen,
                SoDienThoai = u.SoDienThoai,
                VaiTro = u.VaiTro,
                BatBuocDoiMatKhau = u.BatBuocDoiMatKhau,
                TrangThai = u.TrangThai,
                NgayTao = u.NgayTao
            }).ToList();
            return Task.FromResult(list);
        }
    }

    public Task<int> SaveNguoiDungAsync(int maChuSoHuu, SaveNguoiDungRequest request, CancellationToken ct = default)
    {
        throw new BusinessException("TEST_MODE_SCOPE", "Chế độ In-Memory Test tập trung cho Ctrl+2 (Hàng hóa & Giá) và F10 (POS).", 400);
    }
}

public sealed class InMemoryOrderService : IOrderService
{
    private readonly InMemoryTestStore _store;

    public InMemoryOrderService(InMemoryTestStore store) => _store = store;

    public Task<IReadOnlyList<HoaDonChoXuLyDto>> GetPendingQueueAsync(CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            IReadOnlyList<HoaDonChoXuLyDto> list = _store.Orders
                .Where(o => o.Header.TrangThai is 1 or 2)
                .OrderByDescending(o => o.Header.TrangThai).ThenByDescending(o => o.Header.NgayLap)
                .Select(o => new HoaDonChoXuLyDto
                {
                    MaHD = o.Header.MaHD,
                    SoHoaDon = o.Header.SoHoaDon,
                    NgayLap = o.Header.NgayLap,
                    TrangThai = o.Header.TrangThai,
                    TenTrangThai = o.Header.TrangThai == 1 ? "Đang giao" : "Chờ duyệt hoàn",
                    MaKH = o.Header.MaKH,
                    TenKH = o.Header.TenKH,
                    SoDienThoai = _store.KhachHangs.FirstOrDefault(k => k.MaKH == o.Header.MaKH)?.SoDienThoai,
                    NguoiGiaoHang = o.Header.NguoiGiaoHang,
                    NguoiLap = o.Header.TenNV,
                    TongTien = o.Header.TongTien,
                    TienTamThu = o.Header.TienTamThu,
                    HinhThucTT = o.Header.HinhThucTT,
                    TongKgXuat = o.Items.Sum(i => i.SoLuongXuat),
                    TongKgThucNhan = o.Items.Sum(i => i.SoLuongThucNhan),
                    TongKgHoan = o.Items.Sum(i => i.SoLuongHoan)
                }).ToList();
            return Task.FromResult(list);
        }
    }

    public Task<IReadOnlyList<HoaDonSummaryDto>> GetListAsync(DateTime? fromDate, DateTime? toDate, int? maKH, byte? trangThai, CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            IReadOnlyList<HoaDonSummaryDto> list = _store.Orders
                .Select(o => o.Header)
                .Where(h => !maKH.HasValue || h.MaKH == maKH.Value)
                .Where(h => !trangThai.HasValue || h.TrangThai == trangThai.Value)
                .Where(h => !fromDate.HasValue || h.NgayLap.Date >= fromDate.Value.Date)
                .Where(h => !toDate.HasValue || h.NgayLap.Date <= toDate.Value.Date)
                .OrderByDescending(h => h.NgayLap).ThenByDescending(h => h.MaHD)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<HoaDonDetailDto?> GetDetailAsync(long maHD, bool includeCostPrice, CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            var order = _store.Orders.FirstOrDefault(o => o.Header.MaHD == maHD);
            if (order is null) return Task.FromResult<HoaDonDetailDto?>(null);

            var items = order.Items.Select(i => new ChiTietHoaDonDto
            {
                MaCTHD = i.MaCTHD,
                MaHD = i.MaHD,
                MaMH = i.MaMH,
                MaSKU = i.MaSKU,
                TenMH = i.TenMH,
                SoLuongXuat = i.SoLuongXuat,
                SoLuongThucNhan = i.SoLuongThucNhan,
                SoLuongHoan = i.SoLuongHoan,
                DonGiaBan = i.DonGiaBan,
                LoaiGiaApDung = i.LoaiGiaApDung,
                PhanTramGiamGia = i.PhanTramGiamGia,
                GiaVonLucBan = includeCostPrice ? i.GiaVonLucBan : null,
                ThanhTienThucTe = i.ThanhTienThucTe
            }).ToList();

            return Task.FromResult<HoaDonDetailDto?>(new HoaDonDetailDto(order.Header, items, order.History, order.Returns));
        }
    }

    public Task<CreatedVoucherResponse> CreateAsync(int maNV, CreateHoaDonRequest request, CancellationToken ct = default)
    {
        if (request.ChiTiet is null || request.ChiTiet.Count == 0)
            throw new BusinessException("BUSINESS_RULE_50040", "Hóa đơn phải có ít nhất 1 mặt hàng.", 400);

        if (request.ChiTiet.Any(x => x.SoLuong <= 0))
            throw new BusinessException("BUSINESS_RULE_50041", "Trọng lượng bán phải lớn hơn 0.", 400);

        if (request.ChiTiet.Any(x => x.PhanTramGiamGia is < 0m or > 100m))
            throw new BusinessException("INVALID_DISCOUNT_PERCENT", "Phần trăm giảm giá từng dòng phải nằm trong khoảng từ 0% đến 100%.", 400);

        if (request.ChiTiet.Select(x => x.MaMH).Distinct().Count() != request.ChiTiet.Count)
            throw new BusinessException("BUSINESS_RULE_50042", "Giỏ hàng có mã mặt hàng bị trùng dòng.", 400);

        lock (_store.SyncRoot)
        {
            var user = _store.Users.FirstOrDefault(u => u.MaND == maNV && u.TrangThai)
                ?? throw new BusinessException("BUSINESS_RULE_50043", "Tài khoản người lập hóa đơn không hợp lệ hoặc đã bị khóa.", 400);
            bool isOwner = string.Equals(user.VaiTro, UserRoles.ChuSoHuu, StringComparison.Ordinal);

            var kh = _store.KhachHangs.FirstOrDefault(k => k.MaKH == request.MaKH && k.TrangThai)
                ?? throw new BusinessException("RESOURCE_NOT_FOUND", "Khách hàng không tồn tại hoặc đã bị vô hiệu hóa.", 404);

            if (kh.LoaiKhachHang == CustomerTypes.KhachLe && !request.GiaoNgayTaiQuay)
                throw new BusinessException("BUSINESS_RULE_50045", "Luồng xuất đi giao nghiệm thu sau chỉ áp dụng cho Đại lý / Nhà hàng.", 400);

            bool laKhachSi = kh.LoaiKhachHang is CustomerTypes.DaiLy or CustomerTypes.NhaHang;
            string loaiDon = laKhachSi ? "BanSi" : "BanLe";
            byte trangThai = (laKhachSi && !request.GiaoNgayTaiQuay) ? (byte)1 : (byte)3;

            if (trangThai == 1 && string.IsNullOrWhiteSpace(request.NguoiGiaoHang))
                throw new BusinessException("BUSINESS_RULE_50046", "Đơn xuất đi giao bắt buộc nhập tên Người giao hàng để kiểm soát nghiệm thu.", 400);

            var products = new Dictionary<int, MatHangAdminDto>();
            foreach (var item in request.ChiTiet)
            {
                var prod = _store.MatHangs.FirstOrDefault(m => m.MaMH == item.MaMH)
                    ?? throw new BusinessException("RESOURCE_NOT_FOUND", "Một hoặc nhiều mặt hàng không tồn tại trong hệ thống.", 404);
                products[item.MaMH] = prod;
            }

            var tongKgTheoNhom = request.ChiTiet
                .GroupBy(i => products[i.MaMH].MaNhom)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.SoLuong));

            var priced = new List<(MatHangAdminDto Prod, decimal Sl, decimal Gia, string LoaiGia, decimal PhanTramGiamGia, decimal ThanhTien)>();
            foreach (var item in request.ChiTiet.OrderBy(x => x.MaMH))
            {
                var prod = products[item.MaMH];
                var nhom = _store.NhomHangs.First(n => n.MaNhom == prod.MaNhom);
                bool apGiaSi = laKhachSi;
                decimal donGia = apGiaSi ? prod.GiaBanSi : prod.GiaBanLe;
                string loaiGia = apGiaSi ? "GiaSi" : "GiaLe";

                if (donGia <= 0)
                    throw new BusinessException("BUSINESS_RULE_50048", "Có mặt hàng chưa được thiết lập đơn giá bán (> 0).", 400);

                decimal phanTramTuDong = (!laKhachSi
                    && nhom.NguongKgGiaSi.HasValue
                    && tongKgTheoNhom[prod.MaNhom] >= nhom.NguongKgGiaSi.Value
                    && nhom.PhanTramGiamGia > 0m)
                    ? Math.Round(nhom.PhanTramGiamGia, 2, MidpointRounding.AwayFromZero)
                    : 0m;

                decimal phanTramGiam;
                if (laKhachSi)
                {
                    if (item.PhanTramGiamGia is > 0m)
                        throw new BusinessException("DISCOUNT_NOT_ALLOWED_WHOLESALE", "Đơn bán sỉ đã áp dụng giá sỉ riêng, không hỗ trợ giảm giá % từng dòng.", 400);
                    phanTramGiam = 0m;
                }
                else if (item.PhanTramGiamGia.HasValue)
                {
                    decimal reqPct = Math.Round(item.PhanTramGiamGia.Value, 2, MidpointRounding.AwayFromZero);
                    if (!isOwner && reqPct != phanTramTuDong)
                        throw new BusinessException("FORBIDDEN_DISCOUNT_OVERRIDE", "Chỉ Chủ sở hữu mới có quyền chỉnh sửa tay phần trăm giảm giá.", 403);
                    phanTramGiam = reqPct;
                }
                else
                {
                    phanTramGiam = phanTramTuDong;
                }

                decimal thanhTienGoc = Math.Round(item.SoLuong * donGia, 0, MidpointRounding.AwayFromZero);
                decimal tienGiam = Math.Round(thanhTienGoc * phanTramGiam / 100m, 0, MidpointRounding.AwayFromZero);
                decimal thanhTien = thanhTienGoc - tienGiam;
                priced.Add((prod, item.SoLuong, donGia, loaiGia, phanTramGiam, thanhTien));
            }

            decimal tongTien = priced.Sum(x => x.ThanhTien);
            decimal daThanhToan = trangThai == 1 ? 0m : request.DaThanhToan;
            string? hinhThucTT = trangThai == 1 ? null : request.HinhThucTT;

            if (trangThai == 3)
            {
                if (daThanhToan < 0 || daThanhToan > tongTien)
                    throw new BusinessException("BUSINESS_RULE_50049", "Số tiền thanh toán không hợp lệ.", 400);

                if (kh.LoaiKhachHang == CustomerTypes.KhachLe && daThanhToan < tongTien)
                    throw new BusinessException("BUSINESS_RULE_50050", "Khách lẻ bắt buộc thanh toán đủ 100%, không được phép ghi nợ.", 400);

                if (tongTien == 0m)
                {
                    daThanhToan = 0m;
                    hinhThucTT = null;
                }
                else
                {
                    string httt = hinhThucTT ?? string.Empty;
                    bool hopLe = (httt == PaymentMethods.GhiNo && daThanhToan == 0)
                        || ((httt is PaymentMethods.TienMat or PaymentMethods.VietQR) && daThanhToan > 0);
                    if (!hopLe)
                        throw new BusinessException("BUSINESS_RULE_50051", "Hình thức thanh toán không khớp với số tiền thanh toán ngay.", 400);
                }
            }

            foreach (var line in priced)
            {
                if (!line.Prod.TrangThai)
                    throw new BusinessException("INSUFFICIENT_STOCK", $"Mặt hàng \"{line.Prod.TenMH}\" đã ngừng kinh doanh.", 409);

                if (line.Prod.SoLuongTon < line.Sl)
                {
                    string tonStr = line.Prod.SoLuongTon.ToString("0.###", CultureInfo.InvariantCulture);
                    string xuatStr = line.Sl.ToString("0.###", CultureInfo.InvariantCulture);
                    throw new BusinessException("INSUFFICIENT_STOCK", $"Mặt hàng \"{line.Prod.TenMH}\" chỉ còn {tonStr} kg, không đủ xuất {xuatStr} kg.", 409);
                }
            }

            DateTime now = DateTime.Now;
            string soHoaDon = _store.NextVoucherNumber("HD");
            long maHD = _store.NextHoaDonId();

            var orderItems = new List<ChiTietHoaDonDto>();
            foreach (var line in priced)
            {
                decimal tonTruoc = line.Prod.SoLuongTon;
                line.Prod.SoLuongTon -= line.Sl;

                _store.TheKhos.Add(new TheKhoDto
                {
                    MaTK = _store.NextTheKhoId(),
                    MaMH = line.Prod.MaMH,
                    MaSKU = line.Prod.MaSKU,
                    TenMH = line.Prod.TenMH,
                    NgayGhiNhan = now,
                    LoaiGiaoDich = "XUAT_BAN",
                    SoChungTu = soHoaDon,
                    TonTruoc = tonTruoc,
                    SoLuongBienDong = -line.Sl,
                    TonSau = line.Prod.SoLuongTon,
                    GiaVonTruoc = line.Prod.GiaVonBinhQuan,
                    GiaVonSau = line.Prod.GiaVonBinhQuan,
                    NguoiThucHien = maNV,
                    TenNguoiThucHien = user.HoTen
                });

                orderItems.Add(new ChiTietHoaDonDto
                {
                    MaCTHD = _store.NextCthdId(),
                    MaHD = maHD,
                    MaMH = line.Prod.MaMH,
                    MaSKU = line.Prod.MaSKU,
                    TenMH = line.Prod.TenMH,
                    SoLuongXuat = line.Sl,
                    SoLuongThucNhan = line.Sl,
                    SoLuongHoan = 0m,
                    DonGiaBan = line.Gia,
                    LoaiGiaApDung = line.LoaiGia,
                    PhanTramGiamGia = line.PhanTramGiamGia,
                    GiaVonLucBan = line.Prod.GiaVonBinhQuan,
                    ThanhTienThucTe = line.ThanhTien
                });
            }

            var header = new HoaDonSummaryDto
            {
                MaHD = maHD,
                SoHoaDon = soHoaDon,
                MaKH = kh.MaKH,
                TenKH = kh.TenKH,
                MaNV = maNV,
                TenNV = user.HoTen,
                LoaiDon = loaiDon,
                NguoiGiaoHang = trangThai == 1 ? request.NguoiGiaoHang!.Trim() : null,
                NgayLap = now,
                NgayHoanTat = trangThai == 3 ? now : null,
                TongTien = tongTien,
                TienTamThu = 0m,
                DaThanhToan = daThanhToan,
                ConNo = trangThai == 3 ? (tongTien - daThanhToan) : 0m,
                HinhThucTT = hinhThucTT,
                GhiChu = request.GhiChu,
                TrangThai = trangThai
            };

            _store.Orders.Add(new InMemoryTestStore.OrderRecord { Header = header, Items = orderItems });

            if (trangThai == 3 && tongTien > 0)
            {
                decimal conNo = tongTien - daThanhToan;
                decimal duNoCu = kh.DuNoPhaiThu;

                if (loaiDon == "BanSi")
                {
                    kh.DuNoPhaiThu += conNo;
                    _store.SoCongNos.Add(new SoCongNoDto
                    {
                        MaSCN = _store.NextSoCongNoId(),
                        MaKH = kh.MaKH,
                        LoaiDoiTuong = "KhachHang",
                        NgayGhiNhan = now,
                        LoaiGiaoDich = "HOA_DON",
                        SoChungTu = soHoaDon,
                        DuNoTruoc = duNoCu,
                        PhatSinhTang = tongTien,
                        PhatSinhGiam = 0m,
                        DuNoSau = duNoCu + tongTien,
                        NguoiThucHien = maNV,
                        TenDoiTuong = kh.TenKH,
                        TenNguoiThucHien = user.HoTen
                    });
                }

                if (daThanhToan > 0)
                {
                    string soPT = _store.NextVoucherNumber("PT");
                    _store.PhieuThus.Add(new PhieuThuDto
                    {
                        MaPT = _store.NextPhieuThuId(),
                        SoPhieuThu = soPT,
                        MaKH = kh.MaKH,
                        TenKH = kh.TenKH,
                        MaHD = maHD,
                        SoHoaDon = soHoaDon,
                        MaNV = maNV,
                        NguoiLap = user.HoTen,
                        NgayThu = now,
                        SoTien = daThanhToan,
                        HinhThucTT = hinhThucTT!,
                        DaXacNhanSaoKe = false,
                        GhiChu = $"Thu ngay theo {soHoaDon}",
                        TrangThai = 1
                    });

                    if (loaiDon == "BanSi")
                    {
                        _store.SoCongNos.Add(new SoCongNoDto
                        {
                            MaSCN = _store.NextSoCongNoId(),
                            MaKH = kh.MaKH,
                            LoaiDoiTuong = "KhachHang",
                            NgayGhiNhan = now,
                            LoaiGiaoDich = "PHIEU_THU",
                            SoChungTu = soPT,
                            DuNoTruoc = duNoCu + tongTien,
                            PhatSinhTang = 0m,
                            PhatSinhGiam = daThanhToan,
                            DuNoSau = duNoCu + conNo,
                            NguoiThucHien = maNV,
                            TenDoiTuong = kh.TenKH,
                            TenNguoiThucHien = user.HoTen
                        });
                    }
                }
            }

            return Task.FromResult(new CreatedVoucherResponse(maHD, soHoaDon));
        }
    }

    public Task InspectWholesaleAsync(int maNV, long maHD, NghiemThuRequest request, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Chế độ In-Memory Test tập trung cho Ctrl+2 và F10.", 400);

    public Task ApproveReturnAsync(int maChuSoHuu, long maHD, DuyetHoanHangRequest request, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Chế độ In-Memory Test tập trung cho Ctrl+2 và F10.", 400);

    public Task RejectInspectionAsync(int maChuSoHuu, long maHD, TuChoiNghiemThuRequest request, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Chế độ In-Memory Test tập trung cho Ctrl+2 và F10.", 400);

    public Task CancelAsync(int maChuSoHuu, long maHD, CancelVoucherRequest request, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Chế độ In-Memory Test tập trung cho Ctrl+2 và F10.", 400);
}

public sealed class InMemoryPartnerService : IPartnerService
{
    private readonly InMemoryTestStore _store;
    public InMemoryPartnerService(InMemoryTestStore store) => _store = store;

    public Task<IReadOnlyList<KhachHangDto>> GetKhachHangAsync(string? loai, string? keyword, bool onlyActive, CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            string? kw = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim();
            IReadOnlyList<KhachHangDto> list = _store.KhachHangs
                .Where(k => !onlyActive || k.TrangThai)
                .Where(k => string.IsNullOrWhiteSpace(loai) || string.Equals(k.LoaiKhachHang, loai, StringComparison.OrdinalIgnoreCase))
                .Where(k => kw is null
                    || k.TenKH.Contains(kw, StringComparison.OrdinalIgnoreCase)
                    || (k.SoDienThoai?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false))
                .OrderByDescending(k => k.LaMacDinh).ThenBy(k => k.MaKH)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<int> SaveKhachHangStaffAsync(SaveKhachHangRequest request, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Chế độ In-Memory Test tập trung cho Ctrl+2 và F10.", 400);

    public Task<int> SaveKhachHangOwnerAsync(int maChuSoHuu, SaveKhachHangRequest request, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Chế độ In-Memory Test tập trung cho Ctrl+2 và F10.", 400);

    public Task<IReadOnlyList<NhaCungCapDto>> GetNhaCungCapAsync(string? keyword, bool onlyActive, CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            string? kw = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim();
            IReadOnlyList<NhaCungCapDto> list = _store.NhaCungCaps
                .Where(n => !onlyActive || n.TrangThai)
                .Where(n => kw is null || n.TenNCC.Contains(kw, StringComparison.OrdinalIgnoreCase))
                .OrderBy(n => n.MaNCC)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<int> SaveNhaCungCapAsync(SaveNhaCungCapRequest request, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Chế độ In-Memory Test tập trung cho Ctrl+2 và F10.", 400);
}

public sealed class InMemoryInventoryService : IInventoryService
{
    private readonly InMemoryTestStore _store;
    public InMemoryInventoryService(InMemoryTestStore store) => _store = store;

    public Task<IReadOnlyList<CanhBaoTonKhoDto>> GetLowStockAlertsAsync(CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            IReadOnlyList<CanhBaoTonKhoDto> list = _store.MatHangs
                .Where(m => m.TrangThai && m.SoLuongTon <= m.NguongTonToiThieu)
                .Select(m => new CanhBaoTonKhoDto
                {
                    MaMH = m.MaMH,
                    MaSKU = m.MaSKU,
                    TenMH = m.TenMH,
                    TenNhom = m.TenNhom,
                    TenBe = m.TenBe,
                    SoLuongTon = m.SoLuongTon,
                    NguongTonToiThieu = m.NguongTonToiThieu,
                    SoKgThieuHut = Math.Max(0m, m.NguongTonToiThieu - m.SoLuongTon)
                }).ToList();
            return Task.FromResult(list);
        }
    }

    public Task<IReadOnlyList<TheKhoDto>> GetStockLedgerAsync(int? maMH, int top, CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            IReadOnlyList<TheKhoDto> list = _store.TheKhos
                .Where(t => !maMH.HasValue || t.MaMH == maMH.Value)
                .OrderByDescending(t => t.NgayGhiNhan).ThenByDescending(t => t.MaTK)
                .Take(Math.Clamp(top, 1, 500))
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<string> AdjustStockAsync(int maChuSoHuu, DieuChinhTonRequest request, CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            string soPhieu = _store.NextVoucherNumber("DCT");
            DateTime now = DateTime.Now;
            string tenND = _store.GetUserName(maChuSoHuu);

            foreach (var item in request.ChiTiet)
            {
                var mh = _store.MatHangs.FirstOrDefault(m => m.MaMH == item.MaMH)
                    ?? throw new BusinessException("RESOURCE_NOT_FOUND", "Mặt hàng không tồn tại.", 404);

                decimal tonTruoc = mh.SoLuongTon;
                decimal tonSau = tonTruoc + item.SoLuongBienDong;
                if (tonSau < 0)
                    throw new BusinessException("INSUFFICIENT_STOCK", $"Tồn kho của \"{mh.TenMH}\" không thể âm.", 409);

                decimal gvTruoc = mh.GiaVonBinhQuan;
                if (item.DonGiaVon.HasValue && item.DonGiaVon.Value >= 0 && item.SoLuongBienDong > 0 && tonSau > 0)
                {
                    mh.GiaVonBinhQuan = Math.Round(((tonTruoc * gvTruoc) + (item.SoLuongBienDong * item.DonGiaVon.Value)) / tonSau, 0, MidpointRounding.AwayFromZero);
                }

                mh.SoLuongTon = tonSau;

                _store.TheKhos.Add(new TheKhoDto
                {
                    MaTK = _store.NextTheKhoId(),
                    MaMH = mh.MaMH,
                    MaSKU = mh.MaSKU,
                    TenMH = mh.TenMH,
                    NgayGhiNhan = now,
                    LoaiGiaoDich = request.LoaiDieuChinh == "TonDauKy" ? "TON_DAU_KY" : "KIEM_KE",
                    SoChungTu = soPhieu,
                    TonTruoc = tonTruoc,
                    SoLuongBienDong = item.SoLuongBienDong,
                    TonSau = tonSau,
                    GiaVonTruoc = gvTruoc,
                    GiaVonSau = mh.GiaVonBinhQuan,
                    NguoiThucHien = maChuSoHuu,
                    TenNguoiThucHien = tenND,
                    GhiChu = request.LyDo
                });
            }

            return Task.FromResult(soPhieu);
        }
    }

    public Task<string> TransferToLiquidationAsync(int maChuSoHuu, ChuyenMaThanhLyRequest request, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Chế độ In-Memory Test tập trung cho Ctrl+2 và F10.", 400);
}

public sealed class InMemoryFinanceService : IFinanceService
{
    private readonly InMemoryTestStore _store;
    public InMemoryFinanceService(InMemoryTestStore store) => _store = store;

    public Task<CreatedVoucherResponse> CollectCustomerDebtAsync(int maNV, LapPhieuThuNoRequest request, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Chế độ In-Memory Test tập trung cho Ctrl+2 và F10.", 400);

    public Task<CreatedVoucherResponse> PaySupplierDebtAsync(int maNV, LapPhieuChiTraNoRequest request, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Chế độ In-Memory Test tập trung cho Ctrl+2 và F10.", 400);

    public Task CancelCashVoucherAsync(int maChuSoHuu, HuyPhieuThuChiRequest request, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Chế độ In-Memory Test tập trung cho Ctrl+2 và F10.", 400);

    public Task ConfirmVietQrStatementAsync(int maChuSoHuu, long maPT, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Chế độ In-Memory Test tập trung cho Ctrl+2 và F10.", 400);

    public Task<IReadOnlyList<SoQuyNgayDto>> GetDailyCashbookAsync(DateTime? fromDate, DateTime? toDate, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<SoQuyNgayDto>>(Array.Empty<SoQuyNgayDto>());

    public Task<IReadOnlyList<PhieuThuDto>> GetReceiptsAsync(DateTime? fromDate, DateTime? toDate, int? maKH, byte? trangThai, CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            IReadOnlyList<PhieuThuDto> list = _store.PhieuThus
                .Where(p => !maKH.HasValue || p.MaKH == maKH.Value)
                .Where(p => !trangThai.HasValue || p.TrangThai == trangThai.Value)
                .OrderByDescending(p => p.NgayThu)
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<IReadOnlyList<PhieuChiDto>> GetPaymentsAsync(DateTime? fromDate, DateTime? toDate, int? maNCC, byte? trangThai, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PhieuChiDto>>(Array.Empty<PhieuChiDto>());

    public Task<IReadOnlyList<VietQRChuaDoiSoatDto>> GetUnreconciledVietQrAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<VietQRChuaDoiSoatDto>>(Array.Empty<VietQRChuaDoiSoatDto>());

    public Task<IReadOnlyList<SoCongNoDto>> GetDebtLedgerAsync(int? maKH, int? maNCC, int top, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            IReadOnlyList<SoCongNoDto> list = _store.SoCongNos
                .Where(s => !maKH.HasValue || s.MaKH == maKH.Value)
                .Where(s => !maNCC.HasValue || s.MaNCC == maNCC.Value)
                .Where(s => !fromDate.HasValue || s.NgayGhiNhan.Date >= fromDate.Value.Date)
                .Where(s => !toDate.HasValue || s.NgayGhiNhan.Date <= toDate.Value.Date)
                .OrderByDescending(s => s.NgayGhiNhan).ThenByDescending(s => s.MaSCN)
                .Take(Math.Clamp(top, 1, 500))
                .ToList();
            return Task.FromResult(list);
        }
    }

    public Task<IReadOnlyList<LoiNhuanGopHoaDonDto>> GetGrossProfitByOrderAsync(DateTime? fromDate, DateTime? toDate, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<LoiNhuanGopHoaDonDto>>(Array.Empty<LoiNhuanGopHoaDonDto>());

    public Task<IReadOnlyList<BaoCaoPnLNgayDto>> GetDailyPnLAsync(DateTime? fromDate, DateTime? toDate, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<BaoCaoPnLNgayDto>>(Array.Empty<BaoCaoPnLNgayDto>());

    public Task<IReadOnlyList<TopMatHangBanChayDto>> GetTopProductsReportAsync(DateTime? fromDate, DateTime? toDate, int top, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<TopMatHangBanChayDto>>(Array.Empty<TopMatHangBanChayDto>());

    public Task<IReadOnlyList<KiemToanSoDuDto>> GetBalanceAuditAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<KiemToanSoDuDto>>(Array.Empty<KiemToanSoDuDto>());
}

public sealed class InMemoryProcurementService : IProcurementService
{
    public Task<IReadOnlyList<PhieuThuMuaSummaryDto>> GetListAsync(DateTime? fromDate, DateTime? toDate, int? maNCC, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PhieuThuMuaSummaryDto>>(Array.Empty<PhieuThuMuaSummaryDto>());

    public Task<PhieuThuMuaDetailDto?> GetDetailAsync(long maPTM, CancellationToken ct = default) =>
        Task.FromResult<PhieuThuMuaDetailDto?>(null);

    public Task<CreatedVoucherResponse> CreateAsync(int maNV, CreatePhieuThuMuaRequest request, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Chế độ In-Memory Test tập trung cho Ctrl+2 và F10.", 400);

    public Task CancelAsync(int maChuSoHuu, long maPTM, CancelVoucherRequest request, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Chế độ In-Memory Test tập trung cho Ctrl+2 và F10.", 400);
}

public sealed class InMemoryAuditLogService : IAuditLogService
{
    private readonly InMemoryTestStore _store;

    public InMemoryAuditLogService(InMemoryTestStore store) => _store = store;

    public Task WriteAsync(
        int? maND,
        string? tenDangNhap,
        string? hoTen,
        string phanHe,
        string hanhDong,
        string? doiTuong,
        string moTa,
        string mucDo = AuditLevels.Info,
        CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            _store.AuditLogs.Add(new AuditLogDto
            {
                MaNK = _store.NextAuditLogId(),
                ThoiGian = DateTime.Now,
                MaND = maND,
                TenDangNhap = tenDangNhap,
                HoTenNguoiThucHien = hoTen ?? (maND.HasValue ? _store.GetUserName(maND.Value) : null),
                PhanHe = phanHe,
                HanhDong = hanhDong,
                DoiTuong = doiTuong,
                MoTa = moTa,
                MucDo = mucDo
            });
        }
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AuditLogDto>> QueryAsync(
        DateTime? fromDate,
        DateTime? toDate,
        string? phanHe,
        string? mucDo,
        string? keyword,
        int top = 200,
        CancellationToken ct = default)
    {
        lock (_store.SyncRoot)
        {
            IEnumerable<AuditLogDto> q = _store.AuditLogs;
            if (fromDate.HasValue) q = q.Where(x => x.ThoiGian.Date >= fromDate.Value.Date);
            if (toDate.HasValue) q = q.Where(x => x.ThoiGian.Date <= toDate.Value.Date);
            if (!string.IsNullOrWhiteSpace(phanHe)) q = q.Where(x => string.Equals(x.PhanHe, phanHe.Trim(), StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(mucDo)) q = q.Where(x => string.Equals(x.MucDo, mucDo.Trim(), StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                string kw = keyword.Trim();
                q = q.Where(x =>
                    (x.TenDangNhap?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (x.HoTenNguoiThucHien?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)
                    || x.HanhDong.Contains(kw, StringComparison.OrdinalIgnoreCase)
                    || (x.DoiTuong?.Contains(kw, StringComparison.OrdinalIgnoreCase) ?? false)
                    || x.MoTa.Contains(kw, StringComparison.OrdinalIgnoreCase));
            }

            IReadOnlyList<AuditLogDto> list = q.OrderByDescending(x => x.ThoiGian).ThenByDescending(x => x.MaNK).Take(Math.Clamp(top, 1, 500)).ToList();
            return Task.FromResult(list);
        }
    }
}

public sealed class InMemorySystemMaintenanceService : ISystemMaintenanceService
{
    public Task<SystemInfoDto> GetSystemInfoAsync(CancellationToken ct = default) =>
        Task.FromResult(new SystemInfoDto
        {
            ServerName = "IN-MEMORY (RAM)",
            DatabaseName = "KhongKetNoiSQLServer_TestMode",
            SqlVersion = "In-Memory Test Mode — Ngắt kết nối SQL Server hoàn toàn",
            DatabaseSizeMb = 0m,
            BackupDirectory = "(Không áp dụng ở chế độ In-Memory)"
        });

    public Task<BackupDatabaseResponse> BackupDatabaseAsync(int maChuSoHuu, string username, BackupDatabaseRequest request, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Không khả dụng khi đang ngắt kết nối SQL Server.", 400);

    public Task RestoreDatabaseAsync(int maChuSoHuu, string username, RestoreDatabaseRequest request, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Không khả dụng khi đang ngắt kết nối SQL Server.", 400);

    public Task<(Stream FileStream, string FileName)> OpenBackupForDownloadAsync(string fileName, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Không khả dụng khi đang ngắt kết nối SQL Server.", 400);

    public Task<BackupFileDto> UploadBackupAsync(int maChuSoHuu, string username, string fileName, Stream content, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Không khả dụng khi đang ngắt kết nối SQL Server.", 400);

    public Task DeleteBackupAsync(int maChuSoHuu, string username, string fileName, CancellationToken ct = default) =>
        throw new BusinessException("TEST_MODE_SCOPE", "Không khả dụng khi đang ngắt kết nối SQL Server.", 400);
}
