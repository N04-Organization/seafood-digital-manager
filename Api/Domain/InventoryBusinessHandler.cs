using Dapper;
using Microsoft.Data.SqlClient;
using Seafood.Api.Common;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Domain;

/// <summary>
/// Xử lý logic nghiệp vụ C# cho phân hệ Tồn kho &amp; Chuyển mã thanh lý.
/// Thay thế 2 Stored Procedures cuối cùng:
/// dbo.usp_DieuChinhTonKho_ChuSoHuu và dbo.usp_ChuyenMaThanhLy_ChuSoHuu.
/// </summary>
public static class InventoryBusinessHandler
{
    private sealed class ProductInventoryRow
    {
        public int MaMH { get; set; }
        public decimal SoLuongTon { get; set; }
        public decimal GiaVonBinhQuan { get; set; }
        public decimal GiaThuMua { get; set; }
        public bool TrangThai { get; set; }
        public string TenNhom { get; set; } = string.Empty;
    }

    private static bool LaNhomThanhLy(string? tenNhom) =>
        !string.IsNullOrWhiteSpace(tenNhom)
        && (tenNhom.Contains("Thanh lý", StringComparison.CurrentCultureIgnoreCase)
            || tenNhom.Contains("Ngộp", StringComparison.CurrentCultureIgnoreCase));

    public static async Task<string> AdjustStockAsync(
        SqlConnection conn,
        int maChuSoHuu,
        DieuChinhTonRequest request,
        CancellationToken ct = default)
    {
        string loai = request.LoaiDieuChinh?.Trim() ?? string.Empty;
        if (loai is not ("TonDauKy" or "KiemKe"))
        {
            throw new BusinessException(
                "BUSINESS_RULE_50071",
                "Loại điều chỉnh chỉ chấp nhận TonDauKy hoặc KiemKe.",
                400);
        }

        if (string.IsNullOrWhiteSpace(request.LyDo) || request.ChiTiet is null || request.ChiTiet.Count == 0)
        {
            throw new BusinessException(
                "BUSINESS_RULE_50072",
                "Vui lòng nhập đầy đủ lý do và danh sách mặt hàng điều chỉnh.",
                400);
        }

        if (request.ChiTiet.Any(x => x.SoLuongBienDong == 0))
        {
            throw new BusinessException(
                "BUSINESS_RULE_50073",
                "Số lượng biến động điều chỉnh không được bằng 0.",
                400);
        }

        if (request.ChiTiet.Select(x => x.MaMH).Distinct().Count() != request.ChiTiet.Count)
        {
            throw new BusinessException(
                "BUSINESS_RULE_50074",
                "Danh sách điều chỉnh có mã mặt hàng bị trùng.",
                400);
        }

        if (loai == "TonDauKy" && request.ChiTiet.Any(x => x.SoLuongBienDong <= 0 || (x.DonGiaVon ?? 0m) <= 0m))
        {
            throw new BusinessException(
                "BUSINESS_RULE_50075",
                "Tồn đầu kỳ bắt buộc có số lượng > 0 và đơn giá vốn > 0.",
                400);
        }

        string lyDo = request.LyDo.Trim();
        int[] maMHs = request.ChiTiet.Select(x => x.MaMH).OrderBy(id => id).ToArray();

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            await VoucherAndLedgerHelper.EnsureOwnerActiveAsync(
                conn, tx, maChuSoHuu,
                "Chỉ Chủ sở hữu mới có quyền điều chỉnh tồn kho.", ct);

            const string lockProductsSql = """
                SELECT MaMH, SoLuongTon, GiaVonBinhQuan, GiaThuMua, TrangThai
                FROM dbo.MatHang WITH (UPDLOCK, HOLDLOCK)
                WHERE MaMH IN @MaMHs
                ORDER BY MaMH;
                """;

            var productMap = (await conn.QueryAsync<ProductInventoryRow>(new CommandDefinition(
                lockProductsSql, new { MaMHs = maMHs }, transaction: tx, cancellationToken: ct)))
                .ToDictionary(p => p.MaMH);

            if (productMap.Count < request.ChiTiet.Count)
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50079",
                    "Số lượng điều chỉnh giảm vượt quá tồn kho hiện tại hoặc mặt hàng không tồn tại.",
                    400);
            }

            if (loai == "TonDauKy")
            {
                int ledgerCount = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(1) FROM dbo.TheKho WHERE MaMH IN @MaMHs;",
                    new { MaMHs = maMHs }, transaction: tx, cancellationToken: ct));

                if (ledgerCount > 0)
                {
                    throw new BusinessException(
                        "BUSINESS_RULE_50077",
                        "Không thể nhập Tồn đầu kỳ cho mặt hàng đã có lịch sử giao dịch trong Thẻ kho.",
                        400);
                }
            }

            var adjustments = new List<(
                ProductInventoryRow Product,
                decimal BienDong,
                decimal TonTruoc,
                decimal TonSau,
                decimal GvTruoc,
                decimal GvSau,
                decimal GiaVonGhiNhan,
                decimal ThietHai)>(request.ChiTiet.Count);

            foreach (DieuChinhTonItemRequest item in request.ChiTiet.OrderBy(x => x.MaMH))
            {
                ProductInventoryRow prod = productMap[item.MaMH];

                if (loai == "KiemKe" && item.SoLuongBienDong > 0 && prod.GiaVonBinhQuan == 0 && (item.DonGiaVon ?? 0m) <= 0m)
                {
                    throw new BusinessException(
                        "BUSINESS_RULE_50078",
                        "Mặt hàng kiểm kê tăng đang có giá vốn bằng 0. Vui lòng nhập đơn giá vốn ước tính (> 0).",
                        400);
                }

                decimal tonTruoc = prod.SoLuongTon;
                decimal tonSau = tonTruoc + item.SoLuongBienDong;
                if (tonSau < 0)
                {
                    throw new BusinessException(
                        "BUSINESS_RULE_50079",
                        "Số lượng điều chỉnh giảm vượt quá tồn kho hiện tại hoặc mặt hàng không tồn tại.",
                        400);
                }

                decimal gvTruoc = prod.GiaVonBinhQuan;
                decimal giaVonGhiNhan = (loai == "TonDauKy" || (loai == "KiemKe" && item.SoLuongBienDong > 0 && gvTruoc == 0))
                    ? item.DonGiaVon!.Value
                    : gvTruoc;
                decimal gvSau = giaVonGhiNhan;
                decimal thietHai = (loai == "KiemKe" && item.SoLuongBienDong < 0)
                    ? Math.Round(Math.Abs(item.SoLuongBienDong) * gvTruoc, 0, MidpointRounding.AwayFromZero)
                    : 0m;

                adjustments.Add((prod, item.SoLuongBienDong, tonTruoc, tonSau, gvTruoc, gvSau, giaVonGhiNhan, thietHai));
            }

            string soPhieu = await VoucherAndLedgerHelper.SinhSoChungTuAsync(conn, tx, "DCT", ct);
            decimal tongThietHai = adjustments.Sum(a => a.ThietHai);

            const string insertHeaderSql = """
                INSERT INTO dbo.PhieuDieuChinhTon (SoPhieu, LoaiDieuChinh, NguoiThucHien, LyDo, TongThietHai)
                VALUES (@SoPhieu, @LoaiDieuChinh, @NguoiThucHien, @LyDo, @TongThietHai);
                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);
                """;

            long maPDCT = await conn.ExecuteScalarAsync<long>(new CommandDefinition(
                insertHeaderSql,
                new { SoPhieu = soPhieu, LoaiDieuChinh = loai, NguoiThucHien = maChuSoHuu, LyDo = lyDo, TongThietHai = tongThietHai },
                transaction: tx,
                cancellationToken: ct));

            const string updateProductSql = """
                UPDATE dbo.MatHang
                SET SoLuongTon = @TonSau, GiaVonBinhQuan = @GiaVonSau
                WHERE MaMH = @MaMH;
                """;

            const string insertDetailSql = """
                INSERT INTO dbo.ChiTietDieuChinhTon (MaPDCT, MaMH, MaMHDich, SoLuongBienDong, DonGiaVon, GiaTriThietHai)
                VALUES (@MaPDCT, @MaMH, NULL, @SoLuongBienDong, @DonGiaVon, @GiaTriThietHai);
                """;

            const string insertTheKhoSql = """
                INSERT INTO dbo.TheKho (
                    MaMH, LoaiGiaoDich, SoChungTu, TonTruoc, SoLuongBienDong,
                    TonSau, GiaVonTruoc, GiaVonSau, NguoiThucHien, GhiChu
                )
                VALUES (
                    @MaMH, @LoaiGiaoDich, @SoChungTu, @TonTruoc, @SoLuongBienDong,
                    @TonSau, @GiaVonTruoc, @GiaVonSau, @NguoiThucHien, @GhiChu
                );
                """;

            string loaiTheKho = loai == "TonDauKy" ? "TON_DAU_KY" : "KIEM_KE";

            foreach (var adj in adjustments)
            {
                await conn.ExecuteAsync(new CommandDefinition(
                    updateProductSql,
                    new { adj.Product.MaMH, adj.TonSau, GiaVonSau = adj.GvSau },
                    transaction: tx,
                    cancellationToken: ct));

                await conn.ExecuteAsync(new CommandDefinition(
                    insertDetailSql,
                    new
                    {
                        MaPDCT = maPDCT,
                        adj.Product.MaMH,
                        SoLuongBienDong = adj.BienDong,
                        DonGiaVon = adj.GiaVonGhiNhan,
                        GiaTriThietHai = adj.ThietHai
                    },
                    transaction: tx,
                    cancellationToken: ct));

                await conn.ExecuteAsync(new CommandDefinition(
                    insertTheKhoSql,
                    new
                    {
                        adj.Product.MaMH,
                        LoaiGiaoDich = loaiTheKho,
                        SoChungTu = soPhieu,
                        adj.TonTruoc,
                        SoLuongBienDong = adj.BienDong,
                        adj.TonSau,
                        GiaVonTruoc = adj.GvTruoc,
                        GiaVonSau = adj.GvSau,
                        NguoiThucHien = maChuSoHuu,
                        GhiChu = lyDo
                    },
                    transaction: tx,
                    cancellationToken: ct));
            }

            await tx.CommitAsync(ct);
            return soPhieu;
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public static async Task<string> TransferToLiquidationAsync(
        SqlConnection conn,
        int maChuSoHuu,
        ChuyenMaThanhLyRequest request,
        CancellationToken ct = default)
    {
        if (request.SoLuong <= 0 || request.MaMHGoc == request.MaMHDich || string.IsNullOrWhiteSpace(request.LyDo))
        {
            throw new BusinessException(
                "BUSINESS_RULE_50080",
                "Thông tin chuyển mã không hợp lệ (số lượng > 0, mã gốc khác mã đích, có lý do).",
                400);
        }

        string lyDo = request.LyDo.Trim();
        int[] maMHs = new[] { request.MaMHGoc, request.MaMHDich }.OrderBy(id => id).ToArray();

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            await VoucherAndLedgerHelper.EnsureOwnerActiveAsync(
                conn, tx, maChuSoHuu,
                "Chỉ Chủ sở hữu mới có quyền chuyển mã thanh lý.", ct);

            const string lockProductsSql = """
                SELECT mh.MaMH, mh.SoLuongTon, mh.GiaVonBinhQuan, mh.GiaThuMua, mh.TrangThai,
                       ISNULL(nh.TenNhom, N'') AS TenNhom
                FROM dbo.MatHang mh WITH (UPDLOCK, HOLDLOCK)
                LEFT JOIN dbo.NhomHang nh ON nh.MaNhom = mh.MaNhom
                WHERE mh.MaMH IN @MaMHs
                ORDER BY mh.MaMH;
                """;

            var productMap = (await conn.QueryAsync<ProductInventoryRow>(new CommandDefinition(
                lockProductsSql, new { MaMHs = maMHs }, transaction: tx, cancellationToken: ct)))
                .ToDictionary(p => p.MaMH);

            if (!productMap.TryGetValue(request.MaMHDich, out ProductInventoryRow? mhDich)
                || !mhDich.TrangThai
                || mhDich.GiaThuMua <= 0)
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50082",
                    "Mã thanh lý đích không tồn tại hoặc chưa thiết lập Giá thu mua (> 0).",
                    400);
            }

            if (!productMap.TryGetValue(request.MaMHGoc, out ProductInventoryRow? mhGoc)
                || mhGoc.SoLuongTon < request.SoLuong)
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50083",
                    "Tồn kho mặt hàng gốc không đủ để chuyển mã thanh lý.",
                    400);
            }

            if (LaNhomThanhLy(mhGoc.TenNhom))
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50084",
                    "Mặt hàng gốc phải là hàng tươi sống, không thể chuyển từ mã thanh lý.",
                    400);
            }

            if (!LaNhomThanhLy(mhDich.TenNhom))
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50085",
                    "Mặt hàng đích bắt buộc phải thuộc nhóm thanh lý / cua ngộp.",
                    400);
            }

            string soPhieu = await VoucherAndLedgerHelper.SinhSoChungTuAsync(conn, tx, "DCT", ct);

            // 1. Xuất từ mã gốc
            decimal tonTruocGoc = mhGoc.SoLuongTon;
            decimal tonSauGoc = tonTruocGoc - request.SoLuong;
            decimal giaVonGoc = mhGoc.GiaVonBinhQuan;

            await conn.ExecuteAsync(new CommandDefinition(
                "UPDATE dbo.MatHang SET SoLuongTon = @TonSau WHERE MaMH = @MaMH;",
                new { MaMH = mhGoc.MaMH, TonSau = tonSauGoc },
                transaction: tx,
                cancellationToken: ct));

            const string insertTheKhoSql = """
                INSERT INTO dbo.TheKho (
                    MaMH, LoaiGiaoDich, SoChungTu, TonTruoc, SoLuongBienDong,
                    TonSau, GiaVonTruoc, GiaVonSau, NguoiThucHien, GhiChu
                )
                VALUES (
                    @MaMH, @LoaiGiaoDich, @SoChungTu, @TonTruoc, @SoLuongBienDong,
                    @TonSau, @GiaVonTruoc, @GiaVonSau, @NguoiThucHien, @GhiChu
                );
                """;

            await conn.ExecuteAsync(new CommandDefinition(
                insertTheKhoSql,
                new
                {
                    MaMH = mhGoc.MaMH,
                    LoaiGiaoDich = "CHUYEN_MA_XUAT",
                    SoChungTu = soPhieu,
                    TonTruoc = tonTruocGoc,
                    SoLuongBienDong = -request.SoLuong,
                    TonSau = tonSauGoc,
                    GiaVonTruoc = giaVonGoc,
                    GiaVonSau = giaVonGoc,
                    NguoiThucHien = maChuSoHuu,
                    GhiChu = lyDo
                },
                transaction: tx,
                cancellationToken: ct));

            // 2. Nhập vào mã đích (tính lại giá vốn bình quân gia quyền)
            decimal giaNhapDich = Math.Min(giaVonGoc, mhDich.GiaThuMua);
            decimal thietHai = Math.Round(request.SoLuong * (giaVonGoc - giaNhapDich), 0, MidpointRounding.AwayFromZero);

            decimal tonTruocDich = mhDich.SoLuongTon;
            decimal gvTruocDich = mhDich.GiaVonBinhQuan;
            decimal tonSauDich = tonTruocDich + request.SoLuong;
            decimal tongGiaTriNhap = Math.Round(request.SoLuong * giaNhapDich, 0, MidpointRounding.AwayFromZero);
            decimal gvSauDich = Math.Round(((tonTruocDich * gvTruocDich) + tongGiaTriNhap) / tonSauDich, 0, MidpointRounding.AwayFromZero);

            await conn.ExecuteAsync(new CommandDefinition(
                "UPDATE dbo.MatHang SET SoLuongTon = @TonSau, GiaVonBinhQuan = @GiaVonSau WHERE MaMH = @MaMH;",
                new { MaMH = mhDich.MaMH, TonSau = tonSauDich, GiaVonSau = gvSauDich },
                transaction: tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition(
                insertTheKhoSql,
                new
                {
                    MaMH = mhDich.MaMH,
                    LoaiGiaoDich = "CHUYEN_MA_NHAP",
                    SoChungTu = soPhieu,
                    TonTruoc = tonTruocDich,
                    SoLuongBienDong = request.SoLuong,
                    TonSau = tonSauDich,
                    GiaVonTruoc = gvTruocDich,
                    GiaVonSau = gvSauDich,
                    NguoiThucHien = maChuSoHuu,
                    GhiChu = lyDo
                },
                transaction: tx,
                cancellationToken: ct));

            // 3. Lưu phiếu điều chỉnh & chi tiết
            const string insertHeaderSql = """
                INSERT INTO dbo.PhieuDieuChinhTon (SoPhieu, LoaiDieuChinh, NguoiThucHien, LyDo, TongThietHai)
                VALUES (@SoPhieu, 'ChuyenMaThanhLy', @NguoiThucHien, @LyDo, @TongThietHai);
                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);
                """;

            long maPDCT = await conn.ExecuteScalarAsync<long>(new CommandDefinition(
                insertHeaderSql,
                new { SoPhieu = soPhieu, NguoiThucHien = maChuSoHuu, LyDo = lyDo, TongThietHai = thietHai },
                transaction: tx,
                cancellationToken: ct));

            const string insertDetailSql = """
                INSERT INTO dbo.ChiTietDieuChinhTon (MaPDCT, MaMH, MaMHDich, SoLuongBienDong, DonGiaVon, GiaTriThietHai)
                VALUES (@MaPDCT, @MaMH, @MaMHDich, @SoLuongBienDong, @DonGiaVon, @GiaTriThietHai);
                """;

            await conn.ExecuteAsync(new CommandDefinition(
                insertDetailSql,
                new
                {
                    MaPDCT = maPDCT,
                    MaMH = request.MaMHGoc,
                    MaMHDich = request.MaMHDich,
                    SoLuongBienDong = request.SoLuong,
                    DonGiaVon = giaVonGoc,
                    GiaTriThietHai = thietHai
                },
                transaction: tx,
                cancellationToken: ct));

            await tx.CommitAsync(ct);
            return soPhieu;
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
