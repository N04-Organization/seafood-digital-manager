using Dapper;
using Microsoft.Data.SqlClient;
using Seafood.Api.Common;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Domain;

/// <summary>
/// Xử lý logic nghiệp vụ C# cho phân hệ Đơn hàng (Maker–Checker nghiệm thu, duyệt hoàn, từ chối, hủy hóa đơn).
/// Thứ tự khóa nhất quán để chống AB-BA deadlock:
///   HoaDon -&gt; MatHang (tăng dần theo MaMH) -&gt; KhachHang -&gt; BoDemChungTu.
/// </summary>
public static class OrderWorkflowHandler
{
    private sealed record StockReturnItem(
        int MaMH,
        decimal SoLuong,
        decimal DonGiaVon,
        string LoaiGiaoDich);

    private sealed class LockedProductRow
    {
        public int MaMH { get; set; }
        public decimal SoLuongTon { get; set; }
        public decimal GiaVonBinhQuan { get; set; }
        public decimal GiaThuMua { get; set; }
        public bool TrangThai { get; set; }
    }

    private sealed class DebtDeltaRow
    {
        public decimal DuNoTruoc { get; set; }
        public decimal DuNoSau { get; set; }
    }

    private sealed class OrderInspectHeaderRow
    {
        public byte TrangThai { get; set; }
        public int MaKH { get; set; }
        public string SoHoaDon { get; set; } = string.Empty;
        public string LoaiDon { get; set; } = string.Empty;
    }

    private sealed class OrderApproveHeaderRow
    {
        public byte TrangThai { get; set; }
        public int MaKH { get; set; }
        public string LoaiDon { get; set; } = string.Empty;
        public string SoHoaDon { get; set; } = string.Empty;
        public decimal TongTien { get; set; }
        public decimal TienTamThu { get; set; }
        public string? HinhThucTT { get; set; }
    }

    private sealed class OrderRejectHeaderRow
    {
        public byte TrangThai { get; set; }
        public decimal TienTamThu { get; set; }
    }

    private sealed class OrderCancelHeaderRow
    {
        public byte TrangThai { get; set; }
        public int MaKH { get; set; }
        public string LoaiDon { get; set; } = string.Empty;
        public string SoHoaDon { get; set; } = string.Empty;
        public decimal TongTien { get; set; }
        public decimal DaThanhToan { get; set; }
        public decimal ConNo { get; set; }
    }

    private sealed class OrderItemInspectRow
    {
        public long MaCTHD { get; set; }
        public decimal SoLuongXuat { get; set; }
    }

    private sealed class OrderItemApproveRow
    {
        public long MaCTHD { get; set; }
        public int MaMH { get; set; }
        public decimal SoLuongThucNhan { get; set; }
        public decimal SoLuongHoan { get; set; }
        public decimal GiaVonLucBan { get; set; }
    }

    private sealed class OrderItemReturnRow
    {
        public int MaMH { get; set; }
        public decimal SoLuong { get; set; }
        public decimal GiaVonLucBan { get; set; }
    }

    private sealed class OrderAggRow
    {
        public decimal TongTienThucTe { get; set; }
        public decimal TongKgNhan { get; set; }
        public decimal TongKgHoan { get; set; }
    }

    private static async Task<Dictionary<int, LockedProductRow>> LockProductsAscendingAsync(
        SqlConnection conn,
        SqlTransaction tx,
        IEnumerable<int> maMHs,
        CancellationToken ct)
    {
        int[] ids = maMHs.Distinct().OrderBy(id => id).ToArray();
        if (ids.Length == 0)
        {
            return new Dictionary<int, LockedProductRow>();
        }

        const string sql = """
            SELECT MaMH, SoLuongTon, GiaVonBinhQuan, GiaThuMua, TrangThai
            FROM dbo.MatHang WITH (UPDLOCK, HOLDLOCK)
            WHERE MaMH IN @MaMHs
            ORDER BY MaMH;
            """;

        var rows = await conn.QueryAsync<LockedProductRow>(new CommandDefinition(
            sql, new { MaMHs = ids }, transaction: tx, cancellationToken: ct));

        return rows.ToDictionary(x => x.MaMH);
    }

    private static async Task ApplyStockReturnPassAsync(
        SqlConnection conn,
        SqlTransaction tx,
        Dictionary<int, LockedProductRow> lockedProducts,
        IReadOnlyList<StockReturnItem> items,
        string soChungTu,
        int nguoiThucHien,
        string? ghiChu,
        bool choPhepHangNgungBan,
        CancellationToken ct)
    {
        if (items.Count == 0)
        {
            return;
        }

        const string updateProductSql = """
            UPDATE dbo.MatHang
            SET GiaVonBinhQuan = @GiaVonSau,
                SoLuongTon     = @TonSau
            WHERE MaMH = @MaMH;
            """;

        const string insertTheKhoSql = """
            INSERT INTO dbo.TheKho (
                MaMH, LoaiGiaoDich, SoChungTu, TonTruoc, SoLuongBienDong,
                TonSau, GiaVonTruoc, GiaVonSau, NguoiThucHien, GhiChu
            )
            VALUES (
                @MaMH, @LoaiGD, @SoChungTu, @TonTruoc, @SoLuongBienDong,
                @TonSau, @GiaVonTruoc, @GiaVonSau, @NguoiThucHien, @GhiChu
            );
            """;

        foreach (var group in items.GroupBy(x => x.MaMH).OrderBy(g => g.Key))
        {
            if (!lockedProducts.TryGetValue(group.Key, out LockedProductRow? prod)
                || (!prod.TrangThai && !choPhepHangNgungBan))
            {
                throw new BusinessException(
                    "RESOURCE_NOT_FOUND",
                    "Một hoặc nhiều mặt hàng không tồn tại hoặc đã ngừng kinh doanh.",
                    404);
            }

            decimal tongSL = group.Sum(x => x.SoLuong);
            decimal tongGiaTri = group.Sum(x => Math.Round(x.SoLuong * x.DonGiaVon, 0, MidpointRounding.AwayFromZero));
            string loaiGD = group.Select(x => x.LoaiGiaoDich).Min(StringComparer.Ordinal)!;

            decimal tonTruoc = prod.SoLuongTon;
            decimal gvTruoc = prod.GiaVonBinhQuan;
            decimal tonSau = tonTruoc + tongSL;
            decimal gvSau = tonSau > 0
                ? Math.Round(((tonTruoc * gvTruoc) + tongGiaTri) / tonSau, 0, MidpointRounding.AwayFromZero)
                : gvTruoc;

            await conn.ExecuteAsync(new CommandDefinition(
                updateProductSql,
                new { prod.MaMH, GiaVonSau = gvSau, TonSau = tonSau },
                transaction: tx,
                cancellationToken: ct));

            prod.SoLuongTon = tonSau;
            prod.GiaVonBinhQuan = gvSau;

            await conn.ExecuteAsync(new CommandDefinition(
                insertTheKhoSql,
                new
                {
                    prod.MaMH,
                    LoaiGD = loaiGD,
                    SoChungTu = soChungTu,
                    TonTruoc = tonTruoc,
                    SoLuongBienDong = tongSL,
                    TonSau = tonSau,
                    GiaVonTruoc = gvTruoc,
                    GiaVonSau = gvSau,
                    NguoiThucHien = nguoiThucHien,
                    GhiChu = ghiChu
                },
                transaction: tx,
                cancellationToken: ct));
        }
    }

    private static string Truncate(string value, int maxLen)
        => value.Length <= maxLen ? value : value[..maxLen];

    public static async Task InspectWholesaleAsync(
        SqlConnection conn,
        int maNV,
        long maHD,
        NghiemThuRequest request,
        CancellationToken ct = default)
    {
        List<NghiemThuItemRequest> ketQuaGiao = request.KetQuaGiao ?? [];
        if (ketQuaGiao.Select(x => x.MaCTHD).Distinct().Count() != ketQuaGiao.Count
            || ketQuaGiao.Any(x => x.SoLuongThucNhan < 0))
        {
            throw new BusinessException(
                "BUSINESS_RULE_50054",
                "Chi tiết nghiệm thu không hợp lệ (trùng dòng hoặc số lượng thực nhận âm).",
                400);
        }

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            await VoucherAndLedgerHelper.EnsureUserActiveAsync(
                conn, tx, maNV,
                "Tài khoản người nghiệm thu không hợp lệ hoặc đã bị khóa.", ct);

            OrderInspectHeaderRow? header = await conn.QuerySingleOrDefaultAsync<OrderInspectHeaderRow>(new CommandDefinition(
                """
                SELECT TrangThai, MaKH, SoHoaDon, LoaiDon
                FROM dbo.HoaDon WITH (UPDLOCK, HOLDLOCK)
                WHERE MaHD = @MaHD;
                """,
                new { MaHD = maHD },
                transaction: tx,
                cancellationToken: ct));

            if (header is null || header.TrangThai != 1)
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50053",
                    "Chỉ được nghiệm thu hóa đơn sỉ đang ở trạng thái Đang giao.",
                    400);
            }

            var detailMap = (await conn.QueryAsync<OrderItemInspectRow>(new CommandDefinition(
                "SELECT MaCTHD, SoLuongXuat FROM dbo.ChiTietHoaDon WHERE MaHD = @MaHD;",
                new { MaHD = maHD },
                transaction: tx,
                cancellationToken: ct)))
                .ToDictionary(x => x.MaCTHD);

            foreach (NghiemThuItemRequest kq in ketQuaGiao)
            {
                if (!detailMap.TryGetValue(kq.MaCTHD, out OrderItemInspectRow? ctRow))
                {
                    throw new BusinessException(
                        "BUSINESS_RULE_50054",
                        "Chi tiết nghiệm thu không thuộc hóa đơn đang chọn.",
                        400);
                }

                if (kq.SoLuongThucNhan > ctRow.SoLuongXuat)
                {
                    throw new BusinessException(
                        "BUSINESS_RULE_50054",
                        "Số lượng thực nhận không được lớn hơn số lượng xuất.",
                        400);
                }
            }

            const string updateDetailSql = """
                UPDATE dbo.ChiTietHoaDon
                SET SoLuongThucNhan = @SoLuongThucNhan
                WHERE MaCTHD = @MaCTHD AND MaHD = @MaHD;
                """;

            foreach (NghiemThuItemRequest kq in ketQuaGiao)
            {
                await conn.ExecuteAsync(new CommandDefinition(
                    updateDetailSql,
                    new { kq.MaCTHD, MaHD = maHD, kq.SoLuongThucNhan },
                    transaction: tx,
                    cancellationToken: ct));
            }

            OrderAggRow agg = await conn.QuerySingleAsync<OrderAggRow>(new CommandDefinition(
                """
                SELECT ISNULL(SUM(ThanhTienThucTe), 0) AS TongTienThucTe,
                       ISNULL(SUM(SoLuongThucNhan), 0) AS TongKgNhan,
                       ISNULL(SUM(SoLuongHoan), 0)     AS TongKgHoan
                FROM dbo.ChiTietHoaDon
                WHERE MaHD = @MaHD;
                """,
                new { MaHD = maHD },
                transaction: tx,
                cancellationToken: ct));

            if (request.SoTienKhachGui < 0 || request.SoTienKhachGui > agg.TongTienThucTe)
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50055",
                    "Số tiền khách gửi vượt quá tổng tiền thực nhận.",
                    400);
            }

            string? htChuan = agg.TongTienThucTe == 0
                ? null
                : request.SoTienKhachGui == 0
                    ? "GhiNo"
                    : (string.IsNullOrWhiteSpace(request.HinhThucTT) ? null : request.HinhThucTT.Trim());

            if (request.SoTienKhachGui > 0 && htChuan is not ("TienMat" or "VietQR"))
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50056",
                    "Vui lòng chọn hình thức thanh toán (Tiền mặt hoặc Chuyển khoản) cho số tiền khách gửi.",
                    400);
            }

            int lanThu = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT ISNULL(MAX(LanThu), 0) + 1 FROM dbo.LichSuNghiemThu WHERE MaHD = @MaHD;",
                new { MaHD = maHD },
                transaction: tx,
                cancellationToken: ct));

            if (agg.TongKgHoan == 0)
            {
                await conn.ExecuteAsync(new CommandDefinition(
                    """
                    UPDATE dbo.HoaDon
                    SET TongTien       = @TongTienThucTe,
                        TienTamThu     = 0,
                        DaThanhToan    = @SoTienKhachGui,
                        HinhThucTT     = @HinhThucTT,
                        NguoiNghiemThu = @MaNVNghiemThu,
                        NgayHoanTat    = SYSDATETIME(),
                        LyDoTuChoi     = NULL,
                        TrangThai      = 3
                    WHERE MaHD = @MaHD;
                    """,
                    new
                    {
                        MaHD = maHD,
                        agg.TongTienThucTe,
                        request.SoTienKhachGui,
                        HinhThucTT = htChuan,
                        MaNVNghiemThu = maNV
                    },
                    transaction: tx,
                    cancellationToken: ct));

                await VoucherAndLedgerHelper.GhiNhanThuVaCongNoKhachHangAsync(
                    conn,
                    tx,
                    maHD,
                    header.SoHoaDon,
                    header.MaKH,
                    header.LoaiDon,
                    maNV,
                    agg.TongTienThucTe,
                    request.SoTienKhachGui,
                    htChuan,
                    $"Thu khi nghiệm thu {header.SoHoaDon}",
                    ct);
            }
            else
            {
                if (string.IsNullOrWhiteSpace(request.GhiChu))
                {
                    throw new BusinessException(
                        "BUSINESS_RULE_50057",
                        "Vui lòng nhập lý do hao hụt / hàng hoàn để Chủ sở hữu thẩm định.",
                        400);
                }

                await conn.ExecuteAsync(new CommandDefinition(
                    """
                    UPDATE dbo.HoaDon
                    SET TongTien       = @TongTienThucTe,
                        TienTamThu     = @SoTienKhachGui,
                        DaThanhToan    = 0,
                        HinhThucTT     = @HinhThucTT,
                        NguoiNghiemThu = @MaNVNghiemThu,
                        LyDoTuChoi     = NULL,
                        TrangThai      = 2
                    WHERE MaHD = @MaHD;
                    """,
                    new
                    {
                        MaHD = maHD,
                        agg.TongTienThucTe,
                        request.SoTienKhachGui,
                        HinhThucTT = htChuan,
                        MaNVNghiemThu = maNV
                    },
                    transaction: tx,
                    cancellationToken: ct));
            }

            await conn.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO dbo.LichSuNghiemThu (
                    MaHD, LanThu, HanhDong, NguoiThucHien, TongKgThucNhan, TongKgHoan, TienTamThu, GhiChu
                )
                VALUES (
                    @MaHD, @LanThu, 'NGHIEM_THU', @NguoiThucHien, @TongKgThucNhan, @TongKgHoan, @TienTamThu, @GhiChu
                );
                """,
                new
                {
                    MaHD = maHD,
                    LanThu = lanThu,
                    NguoiThucHien = maNV,
                    TongKgThucNhan = agg.TongKgNhan,
                    TongKgHoan = agg.TongKgHoan,
                    TienTamThu = request.SoTienKhachGui,
                    GhiChu = string.IsNullOrWhiteSpace(request.GhiChu) ? null : request.GhiChu.Trim()
                },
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

    public static async Task ApproveReturnAsync(
        SqlConnection conn,
        int maChuSoHuu,
        long maHD,
        DuyetHoanHangRequest request,
        CancellationToken ct = default)
    {
        List<XuLyHangHoanItemRequest> danhSachXuLy = request.DanhSachXuLy ?? [];

        foreach (XuLyHangHoanItemRequest xl in danhSachXuLy)
        {
            if (xl.SoLuong <= 0)
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50060",
                    "Trọng lượng xử lý hàng hoàn phải lớn hơn 0.",
                    400);
            }

            if (xl.HuongXuLy is not (1 or 2 or 3))
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50061",
                    "Hướng xử lý hàng hoàn không hợp lệ (chỉ nhận 1, 2 hoặc 3).",
                    400);
            }

            if ((xl.HuongXuLy == 2 && !xl.MaMHDich.HasValue)
                || (xl.HuongXuLy is 1 or 3 && xl.MaMHDich.HasValue))
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50061",
                    "Mã hàng thanh lý đích chỉ được chọn khi hướng xử lý là Chuyển mã thanh lý (2).",
                    400);
            }
        }

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            await VoucherAndLedgerHelper.EnsureOwnerActiveAsync(
                conn, tx, maChuSoHuu,
                "Chỉ Chủ sở hữu mới có quyền phê duyệt hàng hoàn.", ct);

            OrderApproveHeaderRow? header = await conn.QuerySingleOrDefaultAsync<OrderApproveHeaderRow>(new CommandDefinition(
                """
                SELECT TrangThai, MaKH, LoaiDon, SoHoaDon, TongTien, TienTamThu, HinhThucTT
                FROM dbo.HoaDon WITH (UPDLOCK, HOLDLOCK)
                WHERE MaHD = @MaHD;
                """,
                new { MaHD = maHD },
                transaction: tx,
                cancellationToken: ct));

            if (header is null || header.TrangThai != 2)
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50058",
                    "Hóa đơn không ở trạng thái Chờ duyệt hoàn hàng.",
                    400);
            }

            var detailMap = (await conn.QueryAsync<OrderItemApproveRow>(new CommandDefinition(
                """
                SELECT MaCTHD, MaMH, SoLuongThucNhan, SoLuongHoan, GiaVonLucBan
                FROM dbo.ChiTietHoaDon
                WHERE MaHD = @MaHD;
                """,
                new { MaHD = maHD },
                transaction: tx,
                cancellationToken: ct)))
                .ToDictionary(x => x.MaCTHD);

            foreach (XuLyHangHoanItemRequest xl in danhSachXuLy)
            {
                if (!detailMap.ContainsKey(xl.MaCTHD))
                {
                    throw new BusinessException(
                        "BUSINESS_RULE_50059",
                        "Danh sách xử lý chứa dòng chi tiết không thuộc hóa đơn này.",
                        400);
                }
            }

            var sumByDetail = danhSachXuLy
                .GroupBy(x => x.MaCTHD)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.SoLuong));

            foreach (OrderItemApproveRow ctRow in detailMap.Values)
            {
                decimal tongXuLy = sumByDetail.TryGetValue(ctRow.MaCTHD, out decimal s) ? s : 0m;
                if (tongXuLy != ctRow.SoLuongHoan)
                {
                    throw new BusinessException(
                        "BUSINESS_RULE_50060",
                        "Tổng trọng lượng xử lý hàng hoàn không khớp với số lượng hoàn trên từng dòng hóa đơn.",
                        400);
                }
            }

            decimal ttChot = request.DaThanhToanChot ?? header.TienTamThu;
            if (ttChot < 0 || ttChot > header.TongTien)
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50062",
                    "Số tiền thanh toán chốt vượt quá tổng tiền thực nhận.",
                    400);
            }

            string? htChot = header.TongTien == 0
                ? null
                : ttChot == 0
                    ? "GhiNo"
                    : (string.IsNullOrWhiteSpace(request.HinhThucTTChot) ? header.HinhThucTT : request.HinhThucTTChot.Trim());

            if (ttChot > 0 && htChot is not ("TienMat" or "VietQR"))
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50063",
                    "Hình thức thanh toán chốt phải là Tiền mặt hoặc Chuyển khoản.",
                    400);
            }

            // Khóa toàn bộ MatHang liên quan theo thứ tự MaMH tăng dần TRƯỚC khi đụng KhachHang
            var allProductIds = new List<int>();
            foreach (XuLyHangHoanItemRequest xl in danhSachXuLy)
            {
                if (xl.HuongXuLy == 1)
                {
                    allProductIds.Add(detailMap[xl.MaCTHD].MaMH);
                }
                else if (xl.HuongXuLy == 2)
                {
                    allProductIds.Add(xl.MaMHDich!.Value);
                }
            }

            Dictionary<int, LockedProductRow> lockedProducts = await LockProductsAscendingAsync(conn, tx, allProductIds, ct);

            foreach (XuLyHangHoanItemRequest xl in danhSachXuLy.Where(x => x.HuongXuLy == 2))
            {
                if (!lockedProducts.TryGetValue(xl.MaMHDich!.Value, out LockedProductRow? mhDich)
                    || !mhDich.TrangThai
                    || mhDich.GiaThuMua <= 0)
                {
                    throw new BusinessException(
                        "BUSINESS_RULE_50061",
                        "Mã hàng thanh lý đích không hợp lệ hoặc chưa cấu hình Giá thu mua (> 0).",
                        400);
                }
            }

            // 1. Lưu nhật ký XuLyHangHoan
            const string insertReturnSql = """
                INSERT INTO dbo.XuLyHangHoan (
                    MaCTHD, SoLuong, HuongXuLy, MaMHDich, GiaTriThietHai, GhiChu, NguoiXuLy
                )
                VALUES (
                    @MaCTHD, @SoLuong, @HuongXuLy, @MaMHDich, @GiaTriThietHai, @GhiChu, @NguoiXuLy
                );
                """;

            var pass1NhapGoc = new List<StockReturnItem>();
            var pass2ChuyenMa = new List<StockReturnItem>();

            foreach (XuLyHangHoanItemRequest xl in danhSachXuLy)
            {
                OrderItemApproveRow ctRow = detailMap[xl.MaCTHD];
                decimal giaTriThietHai = 0m;

                if (xl.HuongXuLy == 3)
                {
                    giaTriThietHai = Math.Round(xl.SoLuong * ctRow.GiaVonLucBan, 0, MidpointRounding.AwayFromZero);
                }
                else if (xl.HuongXuLy == 2)
                {
                    LockedProductRow mhDich = lockedProducts[xl.MaMHDich!.Value];
                    giaTriThietHai = ctRow.GiaVonLucBan > mhDich.GiaThuMua
                        ? Math.Round(xl.SoLuong * (ctRow.GiaVonLucBan - mhDich.GiaThuMua), 0, MidpointRounding.AwayFromZero)
                        : 0m;

                    decimal donGiaThuHoi = Math.Min(ctRow.GiaVonLucBan, mhDich.GiaThuMua);
                    pass2ChuyenMa.Add(new StockReturnItem(xl.MaMHDich.Value, xl.SoLuong, donGiaThuHoi, "HOAN_CHUYEN_MA"));
                }
                else if (xl.HuongXuLy == 1)
                {
                    pass1NhapGoc.Add(new StockReturnItem(ctRow.MaMH, xl.SoLuong, ctRow.GiaVonLucBan, "HOAN_NHAP_GOC"));
                }

                await conn.ExecuteAsync(new CommandDefinition(
                    insertReturnSql,
                    new
                    {
                        xl.MaCTHD,
                        xl.SoLuong,
                        xl.HuongXuLy,
                        xl.MaMHDich,
                        GiaTriThietHai = giaTriThietHai,
                        xl.GhiChu,
                        NguoiXuLy = maChuSoHuu
                    },
                    transaction: tx,
                    cancellationToken: ct));
            }

            // 2. Nhập lại kho thành 2 lượt tách bạch nhãn TheKho
            await ApplyStockReturnPassAsync(
                conn, tx, lockedProducts, pass1NhapGoc,
                header.SoHoaDon, maChuSoHuu, request.GhiChuDuyet, choPhepHangNgungBan: true, ct);

            await ApplyStockReturnPassAsync(
                conn, tx, lockedProducts, pass2ChuyenMa,
                header.SoHoaDon, maChuSoHuu, request.GhiChuDuyet, choPhepHangNgungBan: false, ct);

            // 3. Chốt Hóa đơn & ghi thu/công nợ qua helper dùng chung
            await conn.ExecuteAsync(new CommandDefinition(
                """
                UPDATE dbo.HoaDon
                SET TienTamThu  = 0,
                    DaThanhToan = @DaThanhToan,
                    HinhThucTT  = @HinhThucTT,
                    NguoiDuyet  = @MaNguoiDuyet,
                    NgayDuyet   = SYSDATETIME(),
                    NgayHoanTat = SYSDATETIME(),
                    TrangThai   = 3
                WHERE MaHD = @MaHD;
                """,
                new
                {
                    MaHD = maHD,
                    DaThanhToan = ttChot,
                    HinhThucTT = htChot,
                    MaNguoiDuyet = maChuSoHuu
                },
                transaction: tx,
                cancellationToken: ct));

            await VoucherAndLedgerHelper.GhiNhanThuVaCongNoKhachHangAsync(
                conn,
                tx,
                maHD,
                header.SoHoaDon,
                header.MaKH,
                header.LoaiDon,
                maChuSoHuu,
                header.TongTien,
                ttChot,
                htChot,
                $"Thu sau duyệt nghiệm thu {header.SoHoaDon}",
                ct);

            // 4. Lưu nhật ký duyệt nghiệm thu
            decimal tongKgNhan = detailMap.Values.Sum(x => x.SoLuongThucNhan);
            decimal tongKgHoan = detailMap.Values.Sum(x => x.SoLuongHoan);
            int lanThu = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT ISNULL(MAX(LanThu), 0) + 1 FROM dbo.LichSuNghiemThu WHERE MaHD = @MaHD;",
                new { MaHD = maHD },
                transaction: tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO dbo.LichSuNghiemThu (
                    MaHD, LanThu, HanhDong, NguoiThucHien, TongKgThucNhan, TongKgHoan, TienTamThu, GhiChu
                )
                VALUES (
                    @MaHD, @LanThu, 'DUYET_HOAN', @NguoiThucHien, @TongKgThucNhan, @TongKgHoan, @TienTamThu, @GhiChu
                );
                """,
                new
                {
                    MaHD = maHD,
                    LanThu = lanThu,
                    NguoiThucHien = maChuSoHuu,
                    TongKgThucNhan = tongKgNhan,
                    TongKgHoan = tongKgHoan,
                    TienTamThu = ttChot,
                    GhiChu = request.GhiChuDuyet
                },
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

    public static async Task RejectInspectionAsync(
        SqlConnection conn,
        int maChuSoHuu,
        long maHD,
        TuChoiNghiemThuRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.LyDoTuChoi))
        {
            throw new BusinessException(
                "BUSINESS_RULE_50064",
                "Vui lòng nhập lý do từ chối nghiệm thu.",
                400);
        }

        string lyDo = request.LyDoTuChoi.Trim();

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            await VoucherAndLedgerHelper.EnsureOwnerActiveAsync(
                conn, tx, maChuSoHuu,
                "Chỉ Chủ sở hữu mới có quyền từ chối nghiệm thu.", ct);

            OrderRejectHeaderRow? header = await conn.QuerySingleOrDefaultAsync<OrderRejectHeaderRow>(new CommandDefinition(
                """
                SELECT TrangThai, TienTamThu
                FROM dbo.HoaDon WITH (UPDLOCK, HOLDLOCK)
                WHERE MaHD = @MaHD;
                """,
                new { MaHD = maHD },
                transaction: tx,
                cancellationToken: ct));

            if (header is null || header.TrangThai != 2)
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50066",
                    "Chỉ được từ chối hóa đơn đang ở trạng thái Chờ duyệt hoàn hàng.",
                    400);
            }

            OrderAggRow snapshot = await conn.QuerySingleAsync<OrderAggRow>(new CommandDefinition(
                """
                SELECT ISNULL(SUM(ThanhTienThucTe), 0) AS TongTienThucTe,
                       ISNULL(SUM(SoLuongThucNhan), 0) AS TongKgNhan,
                       ISNULL(SUM(SoLuongHoan), 0)     AS TongKgHoan
                FROM dbo.ChiTietHoaDon
                WHERE MaHD = @MaHD;
                """,
                new { MaHD = maHD },
                transaction: tx,
                cancellationToken: ct));

            int lanThu = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT ISNULL(MAX(LanThu), 0) + 1 FROM dbo.LichSuNghiemThu WHERE MaHD = @MaHD;",
                new { MaHD = maHD },
                transaction: tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO dbo.LichSuNghiemThu (
                    MaHD, LanThu, HanhDong, NguoiThucHien, TongKgThucNhan, TongKgHoan, TienTamThu, GhiChu
                )
                VALUES (
                    @MaHD, @LanThu, 'TU_CHOI', @NguoiThucHien, @TongKgThucNhan, @TongKgHoan, @TienTamThu, @GhiChu
                );
                """,
                new
                {
                    MaHD = maHD,
                    LanThu = lanThu,
                    NguoiThucHien = maChuSoHuu,
                    TongKgThucNhan = snapshot.TongKgNhan,
                    TongKgHoan = snapshot.TongKgHoan,
                    TienTamThu = header.TienTamThu,
                    GhiChu = lyDo
                },
                transaction: tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition(
                "UPDATE dbo.ChiTietHoaDon SET SoLuongThucNhan = SoLuongXuat WHERE MaHD = @MaHD;",
                new { MaHD = maHD },
                transaction: tx,
                cancellationToken: ct));

            decimal tongTienGoc = await conn.ExecuteScalarAsync<decimal>(new CommandDefinition(
                "SELECT ISNULL(SUM(ThanhTienThucTe), 0) FROM dbo.ChiTietHoaDon WHERE MaHD = @MaHD;",
                new { MaHD = maHD },
                transaction: tx,
                cancellationToken: ct));

            await conn.ExecuteAsync(new CommandDefinition(
                """
                UPDATE dbo.HoaDon
                SET TrangThai  = 1,
                    TongTien   = @TongTienGoc,
                    TienTamThu = 0,
                    HinhThucTT = NULL,
                    NguoiDuyet = @MaChuSoHuu,
                    NgayDuyet  = SYSDATETIME(),
                    LyDoTuChoi = @LyDoTuChoi
                WHERE MaHD = @MaHD;
                """,
                new { MaHD = maHD, TongTienGoc = tongTienGoc, MaChuSoHuu = maChuSoHuu, LyDoTuChoi = lyDo },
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

    public static async Task CancelOrderAsync(
        SqlConnection conn,
        int maChuSoHuu,
        long maHD,
        CancelVoucherRequest request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.LyDoHuy))
        {
            throw new BusinessException(
                "BUSINESS_RULE_50067",
                "Vui lòng nhập lý do hủy hóa đơn.",
                400);
        }

        string lyDoHuy = request.LyDoHuy.Trim();

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            await VoucherAndLedgerHelper.EnsureOwnerActiveAsync(
                conn, tx, maChuSoHuu,
                "Chỉ Chủ sở hữu mới có quyền hủy hóa đơn.", ct);

            OrderCancelHeaderRow? header = await conn.QuerySingleOrDefaultAsync<OrderCancelHeaderRow>(new CommandDefinition(
                """
                SELECT TrangThai, MaKH, LoaiDon, SoHoaDon, TongTien, DaThanhToan, ConNo
                FROM dbo.HoaDon WITH (UPDLOCK, HOLDLOCK)
                WHERE MaHD = @MaHD;
                """,
                new { MaHD = maHD },
                transaction: tx,
                cancellationToken: ct));

            if (header is null || header.TrangThai == 4)
            {
                throw new BusinessException(
                    "RESOURCE_NOT_FOUND",
                    "Hóa đơn không tồn tại hoặc đã bị hủy trước đó.",
                    404);
            }

            // BƯỚC 1: LUÔN KHÓA & HOÀN KHO MatHang TRƯỚC
            string returnQuery = header.TrangThai is 1 or 2
                ? """
                  SELECT MaMH, SoLuongXuat AS SoLuong, GiaVonLucBan
                  FROM dbo.ChiTietHoaDon
                  WHERE MaHD = @MaHD;
                  """
                : """
                  SELECT MaMH, SoLuongThucNhan AS SoLuong, GiaVonLucBan
                  FROM dbo.ChiTietHoaDon
                  WHERE MaHD = @MaHD AND SoLuongThucNhan > 0;
                  """;

            List<OrderItemReturnRow> returnRows = (await conn.QueryAsync<OrderItemReturnRow>(new CommandDefinition(
                returnQuery,
                new { MaHD = maHD },
                transaction: tx,
                cancellationToken: ct)))
                .AsList();

            if (returnRows.Count > 0)
            {
                Dictionary<int, LockedProductRow> lockedProducts = await LockProductsAscendingAsync(
                    conn, tx, returnRows.Select(x => x.MaMH), ct);

                List<StockReturnItem> returnItems = returnRows
                    .Select(x => new StockReturnItem(x.MaMH, x.SoLuong, x.GiaVonLucBan, "HUY_BAN"))
                    .ToList();

                await ApplyStockReturnPassAsync(
                    conn, tx, lockedProducts, returnItems,
                    header.SoHoaDon, maChuSoHuu, lyDoHuy, choPhepHangNgungBan: true, ct);
            }

            // BƯỚC 2: KHÓA & HOÀN TRỪ CÔNG NỢ KhachHang SAU (nếu hóa đơn đã hoàn tất)
            if (header.TrangThai == 3)
            {
                if (string.Equals(header.LoaiDon, "BanSi", StringComparison.Ordinal) && header.TongTien > 0)
                {
                    DebtDeltaRow? debtDelta = await conn.QuerySingleOrDefaultAsync<DebtDeltaRow>(new CommandDefinition(
                        """
                        DECLARE @LogNo TABLE (DuNoTruoc DECIMAL(18,0), DuNoSau DECIMAL(18,0));

                        UPDATE dbo.KhachHang
                        SET DuNoPhaiThu = DuNoPhaiThu - @ConNo
                        OUTPUT deleted.DuNoPhaiThu, inserted.DuNoPhaiThu INTO @LogNo
                        WHERE MaKH = @MaKH AND DuNoPhaiThu >= @ConNo;

                        SELECT TOP 1 DuNoTruoc, DuNoSau FROM @LogNo;
                        """,
                        new { header.MaKH, header.ConNo },
                        transaction: tx,
                        cancellationToken: ct));

                    if (debtDelta is null)
                    {
                        throw new BusinessException(
                            "DEBT_ALREADY_SETTLED",
                            "Công nợ của hóa đơn này đã được khách gạch nợ bằng phiếu thu khác. Vui lòng hủy phiếu thu liên quan trước.",
                            409);
                    }

                    string? soPTLienQuan = await conn.ExecuteScalarAsync<string?>(new CommandDefinition(
                        "SELECT TOP 1 SoPhieuThu FROM dbo.PhieuThu WHERE MaHD = @MaHD AND TrangThai = 1;",
                        new { MaHD = maHD },
                        transaction: tx,
                        cancellationToken: ct));

                    if (soPTLienQuan is not null)
                    {
                        string lyDoHuyPt = Truncate($"Hủy tự động do hủy {header.SoHoaDon}: {lyDoHuy}", 300);

                        await conn.ExecuteAsync(new CommandDefinition(
                            """
                            UPDATE dbo.PhieuThu
                            SET TrangThai = 2,
                                NguoiHuy  = @MaChuSoHuu,
                                NgayHuy   = SYSDATETIME(),
                                LyDoHuy   = @LyDoHuy
                            WHERE MaHD = @MaHD AND TrangThai = 1;
                            """,
                            new { MaHD = maHD, MaChuSoHuu = maChuSoHuu, LyDoHuy = lyDoHuyPt },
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
                                header.MaKH,
                                SoChungTu = soPTLienQuan,
                                debtDelta.DuNoTruoc,
                                PhatSinhTang = header.DaThanhToan,
                                DuNoSau = debtDelta.DuNoTruoc + header.DaThanhToan,
                                NguoiThucHien = maChuSoHuu,
                                GhiChu = lyDoHuy
                            },
                            transaction: tx,
                            cancellationToken: ct));
                    }

                    await conn.ExecuteAsync(new CommandDefinition(
                        """
                        INSERT INTO dbo.SoCongNo (
                            MaKH, MaNCC, LoaiGiaoDich, SoChungTu,
                            DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu
                        )
                        VALUES (
                            @MaKH, NULL, 'HUY_HOA_DON', @SoChungTu,
                            @DuNoTruoc, 0, @PhatSinhGiam, @DuNoSau, @NguoiThucHien, @GhiChu
                        );
                        """,
                        new
                        {
                            header.MaKH,
                            SoChungTu = header.SoHoaDon,
                            DuNoTruoc = debtDelta.DuNoTruoc + header.DaThanhToan,
                            PhatSinhGiam = header.TongTien,
                            DuNoSau = debtDelta.DuNoTruoc - header.ConNo,
                            NguoiThucHien = maChuSoHuu,
                            GhiChu = lyDoHuy
                        },
                        transaction: tx,
                        cancellationToken: ct));
                }
                else if (header.DaThanhToan > 0)
                {
                    string lyDoHuyPt = Truncate($"Hủy tự động do hủy {header.SoHoaDon}: {lyDoHuy}", 300);

                    await conn.ExecuteAsync(new CommandDefinition(
                        """
                        UPDATE dbo.PhieuThu
                        SET TrangThai = 2,
                            NguoiHuy  = @MaChuSoHuu,
                            NgayHuy   = SYSDATETIME(),
                            LyDoHuy   = @LyDoHuy
                        WHERE MaHD = @MaHD AND TrangThai = 1;
                        """,
                        new { MaHD = maHD, MaChuSoHuu = maChuSoHuu, LyDoHuy = lyDoHuyPt },
                        transaction: tx,
                        cancellationToken: ct));
                }
            }

            // BƯỚC 3: Chuyển Hóa đơn sang Đã hủy (4)
            await conn.ExecuteAsync(new CommandDefinition(
                """
                UPDATE dbo.HoaDon
                SET TrangThai  = 4,
                    TienTamThu = 0,
                    NguoiHuy   = @MaChuSoHuu,
                    NgayHuy    = SYSDATETIME(),
                    LyDoHuy    = @LyDoHuy
                WHERE MaHD = @MaHD;
                """,
                new { MaHD = maHD, MaChuSoHuu = maChuSoHuu, LyDoHuy = lyDoHuy },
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
}
