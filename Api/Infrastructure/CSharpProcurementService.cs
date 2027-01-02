using Dapper;
using Microsoft.Data.SqlClient;
using Seafood.Api.Common;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

/// <summary>
/// Triển khai nghiệp vụ Thu mua (Lập phiếu & Hủy phiếu thu mua) thuần C# + Dapper,
/// thay thế hoàn toàn các Stored Procedure: usp_LapPhieuThuMua, usp_HuyPhieuThuMua_ChuSoHuu,
/// usp_Internal_SinhSoChungTu và usp_Internal_NhapKhoVaTheKho (nhánh thu mua).
/// </summary>
public sealed class CSharpProcurementService : IProcurementService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly IAuditLogService _audit;

    public CSharpProcurementService(IDbConnectionFactory dbFactory, IAuditLogService audit)
    {
        _dbFactory = dbFactory;
        _audit = audit;
    }

    public async Task<IReadOnlyList<PhieuThuMuaSummaryDto>> GetListAsync(DateTime? fromDate, DateTime? toDate, int? maNCC, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT ptm.MaPTM, ptm.SoPhieu, ptm.MaNCC, ncc.TenNCC,
                   ptm.MaNV, nd.HoTen AS TenNV, ptm.NgayNhap,
                   ptm.TongTien, ptm.DaThanhToan, ptm.ConNo,
                   ptm.HinhThucTT, ptm.GhiChu, ptm.TrangThai, ptm.LyDoHuy
            FROM dbo.PhieuThuMua ptm
            INNER JOIN dbo.NhaCungCap ncc ON ptm.MaNCC = ncc.MaNCC
            INNER JOIN dbo.NguoiDung  nd  ON ptm.MaNV  = nd.MaND
            WHERE (@MaNCC IS NULL OR ptm.MaNCC = @MaNCC)
              AND (@FromDate IS NULL OR CAST(ptm.NgayNhap AS DATE) >= CAST(@FromDate AS DATE))
              AND (@ToDate   IS NULL OR CAST(ptm.NgayNhap AS DATE) <= CAST(@ToDate   AS DATE))
            ORDER BY ptm.NgayNhap DESC, ptm.MaPTM DESC;
            """;
        var rows = await conn.QueryAsync<PhieuThuMuaSummaryDto>(new CommandDefinition(
            sql, new { MaNCC = maNCC, FromDate = fromDate, ToDate = toDate }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<PhieuThuMuaDetailDto?> GetDetailAsync(long maPTM, CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT ptm.MaPTM, ptm.SoPhieu, ptm.MaNCC, ncc.TenNCC,
                   ptm.MaNV, nd.HoTen AS TenNV, ptm.NgayNhap,
                   ptm.TongTien, ptm.DaThanhToan, ptm.ConNo,
                   ptm.HinhThucTT, ptm.GhiChu, ptm.TrangThai, ptm.LyDoHuy
            FROM dbo.PhieuThuMua ptm
            INNER JOIN dbo.NhaCungCap ncc ON ptm.MaNCC = ncc.MaNCC
            INNER JOIN dbo.NguoiDung  nd  ON ptm.MaNV  = nd.MaND
            WHERE ptm.MaPTM = @MaPTM;

            SELECT ct.MaCTTM, ct.MaPTM, ct.MaMH, mh.MaSKU, mh.TenMH,
                   ct.SoLuong, ct.DonGiaNhap, ct.ThanhTien
            FROM dbo.ChiTietThuMua ct
            INNER JOIN dbo.MatHang mh ON ct.MaMH = mh.MaMH
            WHERE ct.MaPTM = @MaPTM
            ORDER BY ct.MaCTTM;
            """;
        await using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, new { MaPTM = maPTM }, cancellationToken: ct));
        var header = await multi.ReadSingleOrDefaultAsync<PhieuThuMuaSummaryDto>();
        if (header is null) return null;
        var items = (await multi.ReadAsync<ChiTietThuMuaDto>()).AsList();
        return new PhieuThuMuaDetailDto(header, items);
    }

    /// <summary>
    /// Chuyển đổi từ dbo.usp_LapPhieuThuMua (+ usp_Internal_SinhSoChungTu & usp_Internal_NhapKhoVaTheKho).
    /// Thứ tự khóa nhất quán: MatHang (MaMH ASC) -> NhaCungCap để triệt tiêu deadlock.
    /// </summary>
    public async Task<CreatedVoucherResponse> CreateAsync(int maNV, CreatePhieuThuMuaRequest request, CancellationToken ct = default)
    {
        if (request.ChiTiet is null || request.ChiTiet.Count == 0)
            throw new BusinessException("BUSINESS_RULE_50020", "Phiếu thu mua phải có ít nhất 1 mặt hàng.", 400);

        if (request.ChiTiet.Any(x => x.SoLuong <= 0 || x.DonGiaNhap <= 0))
            throw new BusinessException("BUSINESS_RULE_50021", "Trọng lượng nhập và đơn giá thu mua phải lớn hơn 0.", 400);

        if (request.ChiTiet.GroupBy(x => x.MaMH).Any(g => g.Count() > 1))
            throw new BusinessException("BUSINESS_RULE_50022", "Phiếu thu mua có mã mặt hàng bị trùng dòng.", 400);

        decimal tongTien = request.ChiTiet.Sum(x => RoundVnd(x.SoLuong * x.DonGiaNhap));
        if (tongTien <= 0)
            throw new BusinessException("BUSINESS_RULE_50021", "Tổng tiền phiếu thu mua phải lớn hơn 0.", 400);

        if (request.DaThanhToan < 0 || request.DaThanhToan > tongTien)
            throw new BusinessException("BUSINESS_RULE_50024", "Số tiền thanh toán không hợp lệ.", 400);

        string hinhThucTT = request.HinhThucTT?.Trim() ?? string.Empty;
        bool validPayment = hinhThucTT switch
        {
            PaymentMethods.GhiNo => request.DaThanhToan == 0,
            PaymentMethods.TienMat or PaymentMethods.ChuyenKhoan => request.DaThanhToan > 0,
            _ => false
        };
        if (!validPayment)
            throw new BusinessException("BUSINESS_RULE_50026", "Hình thức thanh toán không khớp với số tiền thanh toán ngay.", 400);

        await using var conn = _dbFactory.CreateConnection();
        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            bool staffValid = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM dbo.NguoiDung WHERE MaND = @MaNV AND TrangThai = 1;",
                new { MaNV = maNV }, transaction: tx, cancellationToken: ct)) > 0;
            if (!staffValid)
                throw new BusinessException("BUSINESS_RULE_50116",
                    "Tài khoản người lập phiếu thu mua không hợp lệ hoặc đã bị khóa.", 400);

            bool supplierValid = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM dbo.NhaCungCap WHERE MaNCC = @MaNCC AND TrangThai = 1;",
                new { request.MaNCC }, transaction: tx, cancellationToken: ct)) > 0;
            if (!supplierValid)
                throw new BusinessException("RESOURCE_NOT_FOUND",
                    "Nhà cung cấp không tồn tại hoặc đã ngưng hoạt động.", 404);

            DateTime serverNow = await conn.ExecuteScalarAsync<DateTime>(new CommandDefinition(
                "SELECT SYSDATETIME();", transaction: tx, cancellationToken: ct));

            DateTime ngayNhapChot = request.NgayNhap ?? serverNow;
            if (ngayNhapChot.Date > serverNow.Date)
                throw new BusinessException("BUSINESS_RULE_50025",
                    "Ngày nhập phiếu thu mua không được lớn hơn ngày hiện tại.", 400);

            string soPhieu = await GenerateVoucherNumberAsync(conn, tx, "PTM", ct);

            const string insertPtmSql = """
                INSERT INTO dbo.PhieuThuMua (SoPhieu, MaNCC, MaNV, NgayNhap, TongTien, DaThanhToan, HinhThucTT, GhiChu, TrangThai)
                VALUES (@SoPhieu, @MaNCC, @MaNV, @NgayNhap, @TongTien, @DaThanhToan, @HinhThucTT, @GhiChu, 1);
                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);
                """;

            long maPTM = await conn.ExecuteScalarAsync<long>(new CommandDefinition(
                insertPtmSql,
                new
                {
                    SoPhieu = soPhieu,
                    request.MaNCC,
                    MaNV = maNV,
                    NgayNhap = ngayNhapChot,
                    TongTien = tongTien,
                    request.DaThanhToan,
                    HinhThucTT = hinhThucTT,
                    request.GhiChu
                },
                transaction: tx,
                cancellationToken: ct));

            const string insertDetailSql = """
                INSERT INTO dbo.ChiTietThuMua (MaPTM, MaMH, SoLuong, DonGiaNhap)
                VALUES (@MaPTM, @MaMH, @SoLuong, @DonGiaNhap);
                """;

            foreach (var item in request.ChiTiet)
            {
                await conn.ExecuteAsync(new CommandDefinition(
                    insertDetailSql,
                    new { MaPTM = maPTM, item.MaMH, item.SoLuong, item.DonGiaNhap },
                    transaction: tx,
                    cancellationToken: ct));
            }

            // 1. Khóa MatHang (theo thứ tự MaMH tăng dần), tính lại Giá vốn bình quân gia quyền & ghi TheKho
            var orderedItems = request.ChiTiet.OrderBy(x => x.MaMH).ToList();
            int[] maMHs = orderedItems.Select(x => x.MaMH).ToArray();

            const string lockItemsSql = """
                SELECT MaMH, SoLuongTon, GiaVonBinhQuan
                FROM dbo.MatHang WITH (UPDLOCK, ROWLOCK)
                WHERE MaMH IN @MaMHs AND TrangThai = 1
                ORDER BY MaMH;
                """;

            var lockedProducts = (await conn.QueryAsync<ProductStockRow>(new CommandDefinition(
                lockItemsSql, new { MaMHs = maMHs }, transaction: tx, cancellationToken: ct)))
                .ToDictionary(x => x.MaMH);

            if (lockedProducts.Count < orderedItems.Count)
                throw new BusinessException("RESOURCE_NOT_FOUND",
                    "Một hoặc nhiều mặt hàng không tồn tại hoặc đã ngừng kinh doanh.", 404);

            const string updateStockSql = """
                UPDATE dbo.MatHang
                SET SoLuongTon = @TonSau,
                    GiaVonBinhQuan = @GiaVonSau
                WHERE MaMH = @MaMH;
                """;

            const string insertTheKhoSql = """
                INSERT INTO dbo.TheKho
                    (MaMH, NgayGhiNhan, LoaiGiaoDich, SoChungTu, TonTruoc, SoLuongBienDong, TonSau, GiaVonTruoc, GiaVonSau, NguoiThucHien, GhiChu)
                VALUES
                    (@MaMH, @NgayGhiNhan, 'NHAP_MUA', @SoChungTu, @TonTruoc, @SoLuongBienDong, @TonSau, @GiaVonTruoc, @GiaVonSau, @NguoiThucHien, @GhiChu);
                """;

            foreach (var item in orderedItems)
            {
                var mh = lockedProducts[item.MaMH];
                decimal thanhTien = RoundVnd(item.SoLuong * item.DonGiaNhap);
                decimal tonTruoc = mh.SoLuongTon;
                decimal gvTruoc = mh.GiaVonBinhQuan;
                decimal tonSau = tonTruoc + item.SoLuong;
                decimal gvSau = RoundVnd(((tonTruoc * gvTruoc) + thanhTien) / tonSau);

                await conn.ExecuteAsync(new CommandDefinition(
                    updateStockSql,
                    new { item.MaMH, TonSau = tonSau, GiaVonSau = gvSau },
                    transaction: tx,
                    cancellationToken: ct));

                await conn.ExecuteAsync(new CommandDefinition(
                    insertTheKhoSql,
                    new
                    {
                        item.MaMH,
                        NgayGhiNhan = ngayNhapChot,
                        SoChungTu = soPhieu,
                        TonTruoc = tonTruoc,
                        SoLuongBienDong = item.SoLuong,
                        TonSau = tonSau,
                        GiaVonTruoc = gvTruoc,
                        GiaVonSau = gvSau,
                        NguoiThucHien = maNV,
                        request.GhiChu
                    },
                    transaction: tx,
                    cancellationToken: ct));
            }

            // 2. Khóa & cập nhật công nợ phải trả NhaCungCap, sinh PhieuChi (nếu trả ngay) & ghi SoCongNo
            decimal conNo = tongTien - request.DaThanhToan;

            decimal duNoCu = await conn.ExecuteScalarAsync<decimal>(new CommandDefinition(
                "SELECT DuNoPhaiTra FROM dbo.NhaCungCap WITH (UPDLOCK, ROWLOCK) WHERE MaNCC = @MaNCC;",
                new { request.MaNCC }, transaction: tx, cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition(
                "UPDATE dbo.NhaCungCap SET DuNoPhaiTra = DuNoPhaiTra + @ConNo WHERE MaNCC = @MaNCC;",
                new { request.MaNCC, ConNo = conNo }, transaction: tx, cancellationToken: ct));

            const string insertDebtLedgerSql = """
                INSERT INTO dbo.SoCongNo
                    (MaKH, MaNCC, NgayGhiNhan, LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu)
                VALUES
                    (NULL, @MaNCC, @NgayGhiNhan, @LoaiGiaoDich, @SoChungTu, @DuNoTruoc, @PhatSinhTang, @PhatSinhGiam, @DuNoSau, @NguoiThucHien, @GhiChu);
                """;

            await conn.ExecuteAsync(new CommandDefinition(
                insertDebtLedgerSql,
                new
                {
                    request.MaNCC,
                    NgayGhiNhan = ngayNhapChot,
                    LoaiGiaoDich = "PHIEU_THU_MUA",
                    SoChungTu = soPhieu,
                    DuNoTruoc = duNoCu,
                    PhatSinhTang = tongTien,
                    PhatSinhGiam = 0m,
                    DuNoSau = duNoCu + tongTien,
                    NguoiThucHien = maNV,
                    GhiChu = (string?)null
                },
                transaction: tx,
                cancellationToken: ct));

            if (request.DaThanhToan > 0)
            {
                string soPC = await GenerateVoucherNumberAsync(conn, tx, "PC", ct);
                string ghiChuPC = $"Thanh toán ngay theo {soPhieu}";

                const string insertPhieuChiSql = """
                    INSERT INTO dbo.PhieuChi (SoPhieuChi, MaNCC, MaPTM, MaNV, NgayChi, SoTien, HinhThucTT, GhiChu, TrangThai)
                    VALUES (@SoPhieuChi, @MaNCC, @MaPTM, @MaNV, @NgayChi, @SoTien, @HinhThucTT, @GhiChu, 1);
                    """;

                await conn.ExecuteAsync(new CommandDefinition(
                    insertPhieuChiSql,
                    new
                    {
                        SoPhieuChi = soPC,
                        request.MaNCC,
                        MaPTM = maPTM,
                        MaNV = maNV,
                        NgayChi = ngayNhapChot,
                        SoTien = request.DaThanhToan,
                        HinhThucTT = hinhThucTT,
                        GhiChu = ghiChuPC
                    },
                    transaction: tx,
                    cancellationToken: ct));

                await conn.ExecuteAsync(new CommandDefinition(
                    insertDebtLedgerSql,
                    new
                    {
                        request.MaNCC,
                        NgayGhiNhan = ngayNhapChot,
                        LoaiGiaoDich = "PHIEU_CHI",
                        SoChungTu = soPC,
                        DuNoTruoc = duNoCu + tongTien,
                        PhatSinhTang = 0m,
                        PhatSinhGiam = request.DaThanhToan,
                        DuNoSau = duNoCu + conNo,
                        NguoiThucHien = maNV,
                        GhiChu = (string?)null
                    },
                    transaction: tx,
                    cancellationToken: ct));
            }

            await tx.CommitAsync(ct);
            return new CreatedVoucherResponse(maPTM, soPhieu);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>
    /// Chuyển đổi từ dbo.usp_HuyPhieuThuMua_ChuSoHuu:
    /// Chỉ Chủ sở hữu được hủy phiếu thu mua. Thứ tự khóa nhất quán: MatHang (MaMH ASC) -> NhaCungCap.
    /// </summary>
    public async Task CancelAsync(int maChuSoHuu, long maPTM, CancelVoucherRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.LyDoHuy))
            throw new BusinessException("BUSINESS_RULE_50027", "Vui lòng nhập lý do hủy phiếu thu mua.", 400);

        string lyDoHuy = request.LyDoHuy.Trim();

        await using var conn = _dbFactory.CreateConnection();
        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            bool isOwnerActive = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM dbo.NguoiDung WHERE MaND = @MaChuSoHuu AND VaiTro = 'ChuSoHuu' AND TrangThai = 1;",
                new { MaChuSoHuu = maChuSoHuu }, transaction: tx, cancellationToken: ct)) > 0;
            if (!isOwnerActive)
                throw new BusinessException("FORBIDDEN_ACTION", "Chỉ Chủ sở hữu mới có quyền hủy phiếu thu mua.", 403);

            const string selectPtmSql = """
                SELECT TrangThai, MaNCC, SoPhieu, TongTien, DaThanhToan, ConNo
                FROM dbo.PhieuThuMua WITH (UPDLOCK, ROWLOCK)
                WHERE MaPTM = @MaPTM;
                """;

            var ptm = await conn.QuerySingleOrDefaultAsync<ProcurementHeaderRow>(new CommandDefinition(
                selectPtmSql, new { MaPTM = maPTM }, transaction: tx, cancellationToken: ct));

            if (ptm is null || ptm.TrangThai == 2)
                throw new BusinessException("RESOURCE_NOT_FOUND", "Phiếu thu mua không tồn tại hoặc đã bị hủy.", 404);

            // 1. Khóa & hoàn trừ MatHang trước (theo thứ tự MaMH tăng dần)
            const string selectDetailsSql = """
                SELECT MaMH, SoLuong, ThanhTien
                FROM dbo.ChiTietThuMua
                WHERE MaPTM = @MaPTM
                ORDER BY MaMH;
                """;

            var details = (await conn.QueryAsync<ProcurementDetailRow>(new CommandDefinition(
                selectDetailsSql, new { MaPTM = maPTM }, transaction: tx, cancellationToken: ct))).AsList();

            int[] maMHs = details.Select(x => x.MaMH).ToArray();
            const string lockItemsSql = """
                SELECT MaMH, SoLuongTon, GiaVonBinhQuan
                FROM dbo.MatHang WITH (UPDLOCK, ROWLOCK)
                WHERE MaMH IN @MaMHs
                ORDER BY MaMH;
                """;

            var lockedProducts = (await conn.QueryAsync<ProductStockRow>(new CommandDefinition(
                lockItemsSql, new { MaMHs = maMHs }, transaction: tx, cancellationToken: ct)))
                .ToDictionary(x => x.MaMH);

            foreach (var ctRow in details)
            {
                if (!lockedProducts.TryGetValue(ctRow.MaMH, out var mh) || mh.SoLuongTon < ctRow.SoLuong)
                {
                    throw new BusinessException("INSUFFICIENT_STOCK_FOR_CANCEL",
                        "Không thể hủy phiếu thu mua vì một phần hàng hóa đã xuất bán, tồn kho không đủ để hoàn trừ.", 409);
                }
            }

            const string updateStockSql = """
                UPDATE dbo.MatHang
                SET SoLuongTon = @TonSau,
                    GiaVonBinhQuan = @GiaVonSau
                WHERE MaMH = @MaMH;
                """;

            const string insertTheKhoSql = """
                INSERT INTO dbo.TheKho
                    (MaMH, LoaiGiaoDich, SoChungTu, TonTruoc, SoLuongBienDong, TonSau, GiaVonTruoc, GiaVonSau, NguoiThucHien, GhiChu)
                VALUES
                    (@MaMH, 'HUY_NHAP_MUA', @SoChungTu, @TonTruoc, @SoLuongBienDong, @TonSau, @GiaVonTruoc, @GiaVonSau, @NguoiThucHien, @GhiChu);
                """;

            foreach (var ctRow in details)
            {
                var mh = lockedProducts[ctRow.MaMH];
                decimal tonTruoc = mh.SoLuongTon;
                decimal gvTruoc = mh.GiaVonBinhQuan;
                decimal tonSau = tonTruoc - ctRow.SoLuong;
                decimal gvSau;

                if (tonSau == 0)
                {
                    gvSau = 0;
                }
                else
                {
                    decimal giaTriConLai = (tonTruoc * gvTruoc) - ctRow.ThanhTien;
                    gvSau = giaTriConLai < 0
                        ? gvTruoc
                        : RoundVnd(giaTriConLai / tonSau);
                }

                await conn.ExecuteAsync(new CommandDefinition(
                    updateStockSql,
                    new { ctRow.MaMH, TonSau = tonSau, GiaVonSau = gvSau },
                    transaction: tx,
                    cancellationToken: ct));

                await conn.ExecuteAsync(new CommandDefinition(
                    insertTheKhoSql,
                    new
                    {
                        ctRow.MaMH,
                        SoChungTu = ptm.SoPhieu,
                        TonTruoc = tonTruoc,
                        SoLuongBienDong = -ctRow.SoLuong,
                        TonSau = tonSau,
                        GiaVonTruoc = gvTruoc,
                        GiaVonSau = gvSau,
                        NguoiThucHien = maChuSoHuu,
                        GhiChu = lyDoHuy
                    },
                    transaction: tx,
                    cancellationToken: ct));
            }

            // 2. Khóa & hoàn trừ công nợ NhaCungCap sau
            decimal duNoCu = await conn.ExecuteScalarAsync<decimal>(new CommandDefinition(
                "SELECT DuNoPhaiTra FROM dbo.NhaCungCap WITH (UPDLOCK, ROWLOCK) WHERE MaNCC = @MaNCC;",
                new { ptm.MaNCC }, transaction: tx, cancellationToken: ct));

            if (duNoCu < ptm.ConNo)
            {
                throw new BusinessException("DEBT_ALREADY_SETTLED",
                    "Công nợ của phiếu này đã được chi trả bằng phiếu chi khác. Vui lòng hủy phiếu chi liên quan trước.", 409);
            }

            await conn.ExecuteAsync(new CommandDefinition(
                "UPDATE dbo.NhaCungCap SET DuNoPhaiTra = DuNoPhaiTra - @ConNo WHERE MaNCC = @MaNCC;",
                new { ptm.MaNCC, ptm.ConNo }, transaction: tx, cancellationToken: ct));

            string? soPCLienQuan = await conn.QueryFirstOrDefaultAsync<string?>(new CommandDefinition(
                "SELECT TOP 1 SoPhieuChi FROM dbo.PhieuChi WHERE MaPTM = @MaPTM AND TrangThai = 1;",
                new { MaPTM = maPTM }, transaction: tx, cancellationToken: ct));

            const string insertDebtLedgerSql = """
                INSERT INTO dbo.SoCongNo
                    (MaKH, MaNCC, LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu)
                VALUES
                    (NULL, @MaNCC, @LoaiGiaoDich, @SoChungTu, @DuNoTruoc, @PhatSinhTang, @PhatSinhGiam, @DuNoSau, @NguoiThucHien, @GhiChu);
                """;

            if (soPCLienQuan is not null)
            {
                string lyDoHuyPC = $"Hủy tự động do hủy {ptm.SoPhieu}: {lyDoHuy}";
                if (lyDoHuyPC.Length > 300)
                    lyDoHuyPC = lyDoHuyPC[..300];

                await conn.ExecuteAsync(new CommandDefinition(
                    """
                    UPDATE dbo.PhieuChi
                    SET TrangThai = 2,
                        NguoiHuy = @MaChuSoHuu,
                        NgayHuy = SYSDATETIME(),
                        LyDoHuy = @LyDoHuyPC
                    WHERE MaPTM = @MaPTM AND TrangThai = 1;
                    """,
                    new { MaPTM = maPTM, MaChuSoHuu = maChuSoHuu, LyDoHuyPC = lyDoHuyPC },
                    transaction: tx,
                    cancellationToken: ct));

                await conn.ExecuteAsync(new CommandDefinition(
                    insertDebtLedgerSql,
                    new
                    {
                        ptm.MaNCC,
                        LoaiGiaoDich = "HUY_PHIEU_CHI",
                        SoChungTu = soPCLienQuan,
                        DuNoTruoc = duNoCu,
                        PhatSinhTang = ptm.DaThanhToan,
                        PhatSinhGiam = 0m,
                        DuNoSau = duNoCu + ptm.DaThanhToan,
                        NguoiThucHien = maChuSoHuu,
                        GhiChu = lyDoHuy
                    },
                    transaction: tx,
                    cancellationToken: ct));
            }

            await conn.ExecuteAsync(new CommandDefinition(
                insertDebtLedgerSql,
                new
                {
                    ptm.MaNCC,
                    LoaiGiaoDich = "HUY_PTM",
                    SoChungTu = ptm.SoPhieu,
                    DuNoTruoc = duNoCu + ptm.DaThanhToan,
                    PhatSinhTang = 0m,
                    PhatSinhGiam = ptm.TongTien,
                    DuNoSau = duNoCu - ptm.ConNo,
                    NguoiThucHien = maChuSoHuu,
                    GhiChu = lyDoHuy
                },
                transaction: tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition(
                """
                UPDATE dbo.PhieuThuMua
                SET TrangThai = 2,
                    NguoiHuy = @MaChuSoHuu,
                    NgayHuy = SYSDATETIME(),
                    LyDoHuy = @LyDoHuy
                WHERE MaPTM = @MaPTM;
                """,
                new { MaPTM = maPTM, MaChuSoHuu = maChuSoHuu, LyDoHuy = lyDoHuy },
                transaction: tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }

        await _audit.WriteAsync(
            maChuSoHuu, null, null, AuditModules.ThuMua, "HUY_PHIEU_THU_MUA", $"PTM-{maPTM}",
            $"Hủy phiếu thu mua #{maPTM}. Lý do: {request.LyDoHuy}",
            AuditLevels.Warn, ct);
    }

    /// <summary>
    /// Chuyển đổi từ dbo.usp_Internal_SinhSoChungTu:
    /// Tăng bộ đếm nguyên tử theo ngày trên BoDemChungTu với HOLDLOCK (không quay vòng nếu vượt 9999).
    /// </summary>
    private static async Task<string> GenerateVoucherNumberAsync(
        SqlConnection conn,
        SqlTransaction tx,
        string loaiChungTu,
        CancellationToken ct)
    {
        const string sql = """
            DECLARE @HomNay DATE = CAST(SYSDATETIME() AS DATE);

            MERGE dbo.BoDemChungTu WITH (HOLDLOCK) AS target
            USING (SELECT @LoaiChungTu AS LoaiChungTu, @HomNay AS Ngay) AS src
               ON target.LoaiChungTu = src.LoaiChungTu AND target.Ngay = src.Ngay
            WHEN MATCHED THEN
                UPDATE SET SoHienTai = target.SoHienTai + 1
            WHEN NOT MATCHED THEN
                INSERT (LoaiChungTu, Ngay, SoHienTai) VALUES (src.LoaiChungTu, src.Ngay, 1)
            OUTPUT inserted.SoHienTai AS SoMoi, inserted.Ngay AS Ngay;
            """;

        var row = await conn.QuerySingleAsync<VoucherCounterRow>(new CommandDefinition(
            sql, new { LoaiChungTu = loaiChungTu }, transaction: tx, cancellationToken: ct));

        string chuoiSo = row.SoMoi < 10000
            ? row.SoMoi.ToString("D4")
            : row.SoMoi.ToString();

        return $"{loaiChungTu}{row.Ngay:yyyyMMdd}-{chuoiSo}";
    }

    private static decimal RoundVnd(decimal value)
        => Math.Round(value, 0, MidpointRounding.AwayFromZero);

    private sealed class VoucherCounterRow
    {
        public int SoMoi { get; set; }
        public DateTime Ngay { get; set; }
    }

    private sealed class ProductStockRow
    {
        public int MaMH { get; set; }
        public decimal SoLuongTon { get; set; }
        public decimal GiaVonBinhQuan { get; set; }
    }

    private sealed class ProcurementHeaderRow
    {
        public byte TrangThai { get; set; }
        public int MaNCC { get; set; }
        public string SoPhieu { get; set; } = string.Empty;
        public decimal TongTien { get; set; }
        public decimal DaThanhToan { get; set; }
        public decimal ConNo { get; set; }
    }

    private sealed class ProcurementDetailRow
    {
        public int MaMH { get; set; }
        public decimal SoLuong { get; set; }
        public decimal ThanhTien { get; set; }
    }
}
