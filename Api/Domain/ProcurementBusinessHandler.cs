using Dapper;
using Microsoft.Data.SqlClient;
using Seafood.Api.Common;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Domain;

/// <summary>
/// Xử lý logic nghiệp vụ C# cho phân hệ Thu mua (Lập phiếu &amp; Hủy phiếu thu mua).
/// Thứ tự khóa nhất quán toàn hệ thống để triệt tiêu AB-BA deadlock (SQL 1205):
///   MatHang (MaMH tăng dần) -&gt; NhaCungCap -&gt; BoDemChungTu.
/// </summary>
public static class ProcurementBusinessHandler
{
    private sealed class ProductStockRow
    {
        public int MaMH { get; set; }
        public decimal SoLuongTon { get; set; }
        public decimal GiaVonBinhQuan { get; set; }
    }

    private sealed class SupplierLockRow
    {
        public decimal DuNoPhaiTra { get; set; }
        public bool TrangThai { get; set; }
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

    public static async Task<CreatedVoucherResponse> CreateAsync(
        SqlConnection conn,
        int maNV,
        CreatePhieuThuMuaRequest request,
        CancellationToken ct = default)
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

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            await VoucherAndLedgerHelper.EnsureUserActiveAsync(
                conn, tx, maNV,
                "Tài khoản người lập phiếu thu mua không hợp lệ hoặc đã bị khóa.", ct);

            DateTime serverNow = await conn.ExecuteScalarAsync<DateTime>(new CommandDefinition(
                "SELECT SYSDATETIME();", transaction: tx, cancellationToken: ct));

            DateTime ngayNhapChot = request.NgayNhap ?? serverNow;
            if (ngayNhapChot.Date > serverNow.Date)
                throw new BusinessException("BUSINESS_RULE_50025",
                    "Ngày nhập phiếu thu mua không được lớn hơn ngày hiện tại.", 400);

            // BƯỚC 1: Khóa MatHang TRƯỚC theo thứ tự MaMH tăng dần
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

            // BƯỚC 2: Khóa NhaCungCap TIẾP THEO
            var supplier = await conn.QuerySingleOrDefaultAsync<SupplierLockRow>(new CommandDefinition(
                "SELECT DuNoPhaiTra, TrangThai FROM dbo.NhaCungCap WITH (UPDLOCK, ROWLOCK) WHERE MaNCC = @MaNCC;",
                new { request.MaNCC }, transaction: tx, cancellationToken: ct));

            if (supplier is null || !supplier.TrangThai)
                throw new BusinessException("RESOURCE_NOT_FOUND",
                    "Nhà cung cấp không tồn tại hoặc đã ngưng hoạt động.", 404);

            // BƯỚC 3: Sinh số chứng từ PTM trên BoDemChungTu SAU CÙNG (tránh AB-BA deadlock)
            string soPhieu = await VoucherAndLedgerHelper.SinhSoChungTuAsync(conn, tx, "PTM", ct);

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

            // Cập nhật tồn kho, giá vốn bình quân gia quyền & ghi TheKho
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
                    (@MaMH, 'NHAP_MUA', @SoChungTu, @TonTruoc, @SoLuongBienDong, @TonSau, @GiaVonTruoc, @GiaVonSau, @NguoiThucHien, @GhiChu);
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

            // Cập nhật công nợ phải trả NhaCungCap, sinh PhieuChi (nếu trả ngay) & ghi SoCongNo
            decimal conNo = tongTien - request.DaThanhToan;
            decimal duNoCu = supplier.DuNoPhaiTra;

            await conn.ExecuteAsync(new CommandDefinition(
                "UPDATE dbo.NhaCungCap SET DuNoPhaiTra = DuNoPhaiTra + @ConNo WHERE MaNCC = @MaNCC;",
                new { request.MaNCC, ConNo = conNo }, transaction: tx, cancellationToken: ct));

            const string insertDebtLedgerSql = """
                INSERT INTO dbo.SoCongNo
                    (MaKH, MaNCC, LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu)
                VALUES
                    (NULL, @MaNCC, @LoaiGiaoDich, @SoChungTu, @DuNoTruoc, @PhatSinhTang, @PhatSinhGiam, @DuNoSau, @NguoiThucHien, @GhiChu);
                """;

            await conn.ExecuteAsync(new CommandDefinition(
                insertDebtLedgerSql,
                new
                {
                    request.MaNCC,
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
                string soPC = await VoucherAndLedgerHelper.SinhSoChungTuAsync(conn, tx, "PC", ct);
                string ghiChuPC = $"Thanh toán ngay theo {soPhieu}";

                const string insertPhieuChiSql = """
                    INSERT INTO dbo.PhieuChi (SoPhieuChi, MaNCC, MaPTM, MaNV, SoTien, HinhThucTT, GhiChu, TrangThai)
                    VALUES (@SoPhieuChi, @MaNCC, @MaPTM, @MaNV, @SoTien, @HinhThucTT, @GhiChu, 1);
                    """;

                await conn.ExecuteAsync(new CommandDefinition(
                    insertPhieuChiSql,
                    new
                    {
                        SoPhieuChi = soPC,
                        request.MaNCC,
                        MaPTM = maPTM,
                        MaNV = maNV,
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

    public static async Task CancelAsync(
        SqlConnection conn,
        int maChuSoHuu,
        long maPTM,
        CancelVoucherRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.LyDoHuy))
            throw new BusinessException("BUSINESS_RULE_50027", "Vui lòng nhập lý do hủy phiếu thu mua.", 400);

        string lyDoHuy = request.LyDoHuy.Trim();

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            await VoucherAndLedgerHelper.EnsureOwnerActiveAsync(
                conn, tx, maChuSoHuu,
                "Chỉ Chủ sở hữu mới có quyền hủy phiếu thu mua.", ct);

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
    }

    private static decimal RoundVnd(decimal value)
        => Math.Round(value, 0, MidpointRounding.AwayFromZero);
}
