using Dapper;
using Microsoft.Data.SqlClient;
using Seafood.Api.Common;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Domain;

/// <summary>
/// Xử lý logic nghiệp vụ C# cho phân hệ Công nợ, Thu/Chi và Đối soát sao kê VietQR.
/// Thứ tự khóa nhất quán: KhachHang / NhaCungCap TRƯỚC -&gt; BoDemChungTu SAU.
/// </summary>
public static class FinanceLedgerHandler
{
    private sealed class DebtDeltaRow
    {
        public decimal DuNoTruoc { get; set; }
        public decimal DuNoSau { get; set; }
    }

    private sealed class ReceiptCancelRow
    {
        public byte TrangThai { get; set; }
        public int MaKH { get; set; }
        public long? MaHD { get; set; }
        public decimal SoTien { get; set; }
        public string SoPhieuThu { get; set; } = string.Empty;
    }

    private sealed class PaymentCancelRow
    {
        public byte TrangThai { get; set; }
        public int MaNCC { get; set; }
        public long? MaPTM { get; set; }
        public decimal SoTien { get; set; }
        public string SoPhieuChi { get; set; } = string.Empty;
    }

    public static async Task<CreatedVoucherResponse> CollectCustomerDebtAsync(
        SqlConnection conn,
        int maNV,
        LapPhieuThuNoRequest request,
        CancellationToken ct = default)
    {
        if (request.SoTien <= 0)
        {
            throw new BusinessException("BUSINESS_RULE_50090", "Số tiền thu nợ phải lớn hơn 0.", 400);
        }

        string hinhThucTT = (request.HinhThucTT ?? string.Empty).Trim();
        if (hinhThucTT is not ("TienMat" or "VietQR"))
        {
            throw new BusinessException("BUSINESS_RULE_50091", "Hình thức thu nợ phải là Tiền mặt hoặc Chuyển khoản.", 400);
        }

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            await VoucherAndLedgerHelper.EnsureUserActiveAsync(
                conn, tx, maNV,
                "Tài khoản người lập phiếu thu nợ không hợp lệ hoặc đã bị khóa.", ct);

            // Khóa & cập nhật KhachHang TRƯỚC -> BoDemChungTu ('PT') SAU
            DebtDeltaRow? debtDelta = await conn.QuerySingleOrDefaultAsync<DebtDeltaRow>(new CommandDefinition(
                """
                DECLARE @LogNo TABLE (DuNoTruoc DECIMAL(18,0), DuNoSau DECIMAL(18,0));

                UPDATE dbo.KhachHang
                SET DuNoPhaiThu = DuNoPhaiThu - @SoTien
                OUTPUT deleted.DuNoPhaiThu, inserted.DuNoPhaiThu INTO @LogNo
                WHERE MaKH = @MaKH
                  AND LoaiKhachHang IN ('DaiLy', 'NhaHang')
                  AND DuNoPhaiThu >= @SoTien;

                SELECT TOP 1 DuNoTruoc, DuNoSau FROM @LogNo;
                """,
                new { request.MaKH, request.SoTien },
                transaction: tx,
                cancellationToken: ct));

            if (debtDelta is null)
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50092",
                    "Khách hàng không hợp lệ hoặc số tiền thu vượt quá dư nợ hiện tại.",
                    400);
            }

            string soPhieuThu = await VoucherAndLedgerHelper.SinhSoChungTuAsync(conn, tx, "PT", ct);

            long maPT = await conn.ExecuteScalarAsync<long>(new CommandDefinition(
                """
                INSERT INTO dbo.PhieuThu (SoPhieuThu, MaKH, MaHD, MaNV, SoTien, HinhThucTT, GhiChu, TrangThai)
                VALUES (@SoPhieuThu, @MaKH, NULL, @MaNV, @SoTien, @HinhThucTT, @GhiChu, 1);
                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);
                """,
                new
                {
                    SoPhieuThu = soPhieuThu,
                    request.MaKH,
                    MaNV = maNV,
                    request.SoTien,
                    HinhThucTT = hinhThucTT,
                    request.GhiChu
                },
                transaction: tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO dbo.SoCongNo (
                    MaKH, MaNCC, LoaiGiaoDich, SoChungTu,
                    DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu
                )
                VALUES (
                    @MaKH, NULL, 'PHIEU_THU', @SoChungTu,
                    @DuNoTruoc, 0, @PhatSinhGiam, @DuNoSau, @NguoiThucHien, @GhiChu
                );
                """,
                new
                {
                    request.MaKH,
                    SoChungTu = soPhieuThu,
                    debtDelta.DuNoTruoc,
                    PhatSinhGiam = request.SoTien,
                    debtDelta.DuNoSau,
                    NguoiThucHien = maNV,
                    request.GhiChu
                },
                transaction: tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
            return new CreatedVoucherResponse(maPT, soPhieuThu);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public static async Task<CreatedVoucherResponse> PaySupplierDebtAsync(
        SqlConnection conn,
        int maNV,
        LapPhieuChiTraNoRequest request,
        CancellationToken ct = default)
    {
        if (request.SoTien <= 0)
        {
            throw new BusinessException("BUSINESS_RULE_50093", "Số tiền chi trả nợ phải lớn hơn 0.", 400);
        }

        string hinhThucTT = (request.HinhThucTT ?? string.Empty).Trim();
        if (hinhThucTT is not ("TienMat" or "ChuyenKhoan"))
        {
            throw new BusinessException("BUSINESS_RULE_50094", "Hình thức chi trả nợ phải là Tiền mặt hoặc Chuyển khoản.", 400);
        }

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            await VoucherAndLedgerHelper.EnsureUserActiveAsync(
                conn, tx, maNV,
                "Tài khoản người lập phiếu chi trả nợ không hợp lệ hoặc đã bị khóa.", ct);

            // Khóa & cập nhật NhaCungCap TRƯỚC -> BoDemChungTu ('PC') SAU
            DebtDeltaRow? debtDelta = await conn.QuerySingleOrDefaultAsync<DebtDeltaRow>(new CommandDefinition(
                """
                DECLARE @LogNo TABLE (DuNoTruoc DECIMAL(18,0), DuNoSau DECIMAL(18,0));

                UPDATE dbo.NhaCungCap
                SET DuNoPhaiTra = DuNoPhaiTra - @SoTien
                OUTPUT deleted.DuNoPhaiTra, inserted.DuNoPhaiTra INTO @LogNo
                WHERE MaNCC = @MaNCC AND DuNoPhaiTra >= @SoTien;

                SELECT TOP 1 DuNoTruoc, DuNoSau FROM @LogNo;
                """,
                new { request.MaNCC, request.SoTien },
                transaction: tx,
                cancellationToken: ct));

            if (debtDelta is null)
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50095",
                    "Nhà cung cấp không tồn tại hoặc số tiền chi vượt quá dư nợ phải trả.",
                    400);
            }

            string soPhieuChi = await VoucherAndLedgerHelper.SinhSoChungTuAsync(conn, tx, "PC", ct);

            long maPC = await conn.ExecuteScalarAsync<long>(new CommandDefinition(
                """
                INSERT INTO dbo.PhieuChi (SoPhieuChi, MaNCC, MaPTM, MaNV, SoTien, HinhThucTT, GhiChu, TrangThai)
                VALUES (@SoPhieuChi, @MaNCC, NULL, @MaNV, @SoTien, @HinhThucTT, @GhiChu, 1);
                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);
                """,
                new
                {
                    SoPhieuChi = soPhieuChi,
                    request.MaNCC,
                    MaNV = maNV,
                    request.SoTien,
                    HinhThucTT = hinhThucTT,
                    request.GhiChu
                },
                transaction: tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO dbo.SoCongNo (
                    MaKH, MaNCC, LoaiGiaoDich, SoChungTu,
                    DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu
                )
                VALUES (
                    NULL, @MaNCC, 'PHIEU_CHI', @SoChungTu,
                    @DuNoTruoc, 0, @PhatSinhGiam, @DuNoSau, @NguoiThucHien, @GhiChu
                );
                """,
                new
                {
                    request.MaNCC,
                    SoChungTu = soPhieuChi,
                    debtDelta.DuNoTruoc,
                    PhatSinhGiam = request.SoTien,
                    debtDelta.DuNoSau,
                    NguoiThucHien = maNV,
                    request.GhiChu
                },
                transaction: tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
            return new CreatedVoucherResponse(maPC, soPhieuChi);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public static async Task CancelCashVoucherAsync(
        SqlConnection conn,
        int maChuSoHuu,
        HuyPhieuThuChiRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.LyDoHuy))
        {
            throw new BusinessException("BUSINESS_RULE_50096", "Vui lòng nhập lý do hủy phiếu.", 400);
        }

        string lyDoHuy = request.LyDoHuy.Trim();
        string loaiPhieu = (request.LoaiPhieu ?? string.Empty).Trim();

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            await VoucherAndLedgerHelper.EnsureOwnerActiveAsync(
                conn, tx, maChuSoHuu,
                "Chỉ Chủ sở hữu mới có quyền hủy phiếu thu/chi.", ct);

            if (string.Equals(loaiPhieu, "PhieuThu", StringComparison.Ordinal))
            {
                ReceiptCancelRow? pt = await conn.QuerySingleOrDefaultAsync<ReceiptCancelRow>(new CommandDefinition(
                    """
                    SELECT TrangThai, MaKH, MaHD, SoTien, SoPhieuThu
                    FROM dbo.PhieuThu WITH (UPDLOCK, HOLDLOCK)
                    WHERE MaPT = @MaPhieu;
                    """,
                    new { request.MaPhieu },
                    transaction: tx,
                    cancellationToken: ct));

                if (pt is null || pt.TrangThai == 2)
                {
                    throw new BusinessException("RESOURCE_NOT_FOUND", "Phiếu thu không tồn tại hoặc đã hủy.", 404);
                }

                if (pt.MaHD.HasValue)
                {
                    throw new BusinessException(
                        "BUSINESS_RULE_50100",
                        "Phiếu thu này gắn với Hóa đơn. Vui lòng hủy Hóa đơn gốc.",
                        400);
                }

                DebtDeltaRow debtDelta = await conn.QuerySingleAsync<DebtDeltaRow>(new CommandDefinition(
                    """
                    DECLARE @LogNo TABLE (DuNoTruoc DECIMAL(18,0), DuNoSau DECIMAL(18,0));

                    UPDATE dbo.KhachHang
                    SET DuNoPhaiThu = DuNoPhaiThu + @SoTien
                    OUTPUT deleted.DuNoPhaiThu, inserted.DuNoPhaiThu INTO @LogNo
                    WHERE MaKH = @MaKH;

                    SELECT TOP 1 DuNoTruoc, DuNoSau FROM @LogNo;
                    """,
                    new { pt.MaKH, pt.SoTien },
                    transaction: tx,
                    cancellationToken: ct));

                await conn.ExecuteAsync(new CommandDefinition(
                    """
                    UPDATE dbo.PhieuThu
                    SET TrangThai = 2,
                        NguoiHuy  = @MaChuSoHuu,
                        NgayHuy   = SYSDATETIME(),
                        LyDoHuy   = @LyDoHuy
                    WHERE MaPT = @MaPhieu;
                    """,
                    new { request.MaPhieu, MaChuSoHuu = maChuSoHuu, LyDoHuy = lyDoHuy },
                    transaction: tx,
                    cancellationToken: ct));

                await conn.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO dbo.SoCongNo (
                        MaKH, MaNCC, LoaiGiaoDich, SoChungTu,
                        DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu
                    )
                    VALUES (
                        @MaKH, NULL, 'HUY_PHIEU_THU', @SoChungTu,
                        @DuNoTruoc, @PhatSinhTang, 0, @DuNoSau, @NguoiThucHien, @GhiChu
                    );
                    """,
                    new
                    {
                        pt.MaKH,
                        SoChungTu = pt.SoPhieuThu,
                        debtDelta.DuNoTruoc,
                        PhatSinhTang = pt.SoTien,
                        debtDelta.DuNoSau,
                        NguoiThucHien = maChuSoHuu,
                        GhiChu = lyDoHuy
                    },
                    transaction: tx,
                    cancellationToken: ct));
            }
            else if (string.Equals(loaiPhieu, "PhieuChi", StringComparison.Ordinal))
            {
                PaymentCancelRow? pc = await conn.QuerySingleOrDefaultAsync<PaymentCancelRow>(new CommandDefinition(
                    """
                    SELECT TrangThai, MaNCC, MaPTM, SoTien, SoPhieuChi
                    FROM dbo.PhieuChi WITH (UPDLOCK, HOLDLOCK)
                    WHERE MaPC = @MaPhieu;
                    """,
                    new { request.MaPhieu },
                    transaction: tx,
                    cancellationToken: ct));

                if (pc is null || pc.TrangThai == 2)
                {
                    throw new BusinessException("RESOURCE_NOT_FOUND", "Phiếu chi không tồn tại hoặc đã hủy.", 404);
                }

                if (pc.MaPTM.HasValue)
                {
                    throw new BusinessException(
                        "BUSINESS_RULE_50102",
                        "Phiếu chi này gắn với Phiếu thu mua. Vui lòng hủy Phiếu thu mua gốc.",
                        400);
                }

                DebtDeltaRow debtDelta = await conn.QuerySingleAsync<DebtDeltaRow>(new CommandDefinition(
                    """
                    DECLARE @LogNo TABLE (DuNoTruoc DECIMAL(18,0), DuNoSau DECIMAL(18,0));

                    UPDATE dbo.NhaCungCap
                    SET DuNoPhaiTra = DuNoPhaiTra + @SoTien
                    OUTPUT deleted.DuNoPhaiTra, inserted.DuNoPhaiTra INTO @LogNo
                    WHERE MaNCC = @MaNCC;

                    SELECT TOP 1 DuNoTruoc, DuNoSau FROM @LogNo;
                    """,
                    new { pc.MaNCC, pc.SoTien },
                    transaction: tx,
                    cancellationToken: ct));

                await conn.ExecuteAsync(new CommandDefinition(
                    """
                    UPDATE dbo.PhieuChi
                    SET TrangThai = 2,
                        NguoiHuy  = @MaChuSoHuu,
                        NgayHuy   = SYSDATETIME(),
                        LyDoHuy   = @LyDoHuy
                    WHERE MaPC = @MaPhieu;
                    """,
                    new { request.MaPhieu, MaChuSoHuu = maChuSoHuu, LyDoHuy = lyDoHuy },
                    transaction: tx,
                    cancellationToken: ct));

                await conn.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO dbo.SoCongNo (
                        MaKH, MaNCC, LoaiGiaoDich, SoChungTu,
                        DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu
                    )
                    VALUES (
                        NULL, @MaNCC, 'HUY_PHIEU_CHI', @SoChungTu,
                        @DuNoTruoc, @PhatSinhTang, 0, @DuNoSau, @NguoiThucHien, @GhiChu
                    );
                    """,
                    new
                    {
                        pc.MaNCC,
                        SoChungTu = pc.SoPhieuChi,
                        debtDelta.DuNoTruoc,
                        PhatSinhTang = pc.SoTien,
                        debtDelta.DuNoSau,
                        NguoiThucHien = maChuSoHuu,
                        GhiChu = lyDoHuy
                    },
                    transaction: tx,
                    cancellationToken: ct));
            }
            else
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50103",
                    "Loại phiếu không hợp lệ (chỉ nhận PhieuThu hoặc PhieuChi).",
                    400);
            }

            await tx.CommitAsync(ct);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public static async Task ConfirmVietQrStatementAsync(
        SqlConnection conn,
        int maChuSoHuu,
        long maPT,
        CancellationToken ct = default)
    {
        await conn.OpenAsync(ct);

        await VoucherAndLedgerHelper.EnsureOwnerActiveAsync(
            conn, null, maChuSoHuu,
            "Chỉ Chủ sở hữu mới có quyền xác nhận sao kê ngân hàng.", ct);

        int rows = await conn.ExecuteAsync(new CommandDefinition(
            """
            UPDATE dbo.PhieuThu
            SET DaXacNhanSaoKe    = 1,
                NguoiXacNhanSaoKe = @MaChuSoHuu,
                NgayXacNhanSaoKe  = SYSDATETIME()
            WHERE MaPT = @MaPT
              AND HinhThucTT = 'VietQR'
              AND TrangThai = 1
              AND DaXacNhanSaoKe = 0;
            """,
            new { MaPT = maPT, MaChuSoHuu = maChuSoHuu },
            cancellationToken: ct));

        if (rows == 0)
        {
            throw new BusinessException(
                "RESOURCE_NOT_FOUND",
                "Phiếu thu chuyển khoản không tồn tại, đã hủy hoặc đã được xác nhận sao kê trước đó.",
                404);
        }
    }
}
