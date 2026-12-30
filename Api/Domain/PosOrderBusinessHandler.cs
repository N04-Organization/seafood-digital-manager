using System.Globalization;
using Dapper;
using Microsoft.Data.SqlClient;
using Seafood.Api.Common;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Domain;

/// <summary>
/// Xử lý logic nghiệp vụ C# cho phân hệ Bán hàng POS (F10).
/// Thay thế dbo.usp_LapHoaDonBanHang: tự động tính giá sỉ/lẻ theo nhóm hàng trên máy chủ,
/// khóa và trừ tồn kho + ghi TheKho, lưu HoaDon/ChiTietHoaDon, ghi PhieuThu &amp; SoCongNo.
/// </summary>
public static class PosOrderBusinessHandler
{
    private sealed class ProductPricingRow
    {
        public int MaMH { get; set; }
        public string TenMH { get; set; } = string.Empty;
        public int MaNhom { get; set; }
        public decimal? NguongKgGiaSi { get; set; }
        public decimal PhanTramGiamGiaNhom { get; set; }
        public decimal SoLuongTon { get; set; }
        public decimal GiaBanSi { get; set; }
        public decimal GiaBanLe { get; set; }
        public decimal GiaVonBinhQuan { get; set; }
        public bool TrangThai { get; set; }
    }

    private sealed record PricedLine(
        ProductPricingRow Product,
        decimal SoLuong,
        decimal DonGiaBan,
        string LoaiGiaApDung,
        decimal PhanTramGiamGia,
        decimal ThanhTien);

    public static async Task<CreatedVoucherResponse> CreateOrderAsync(
        SqlConnection conn,
        int maNV,
        CreateHoaDonRequest request,
        CancellationToken ct = default)
    {
        if (request.ChiTiet is null || request.ChiTiet.Count == 0)
        {
            throw new BusinessException("BUSINESS_RULE_50040", "Hóa đơn phải có ít nhất 1 mặt hàng.", 400);
        }

        if (request.ChiTiet.Any(x => x.SoLuong <= 0))
        {
            throw new BusinessException("BUSINESS_RULE_50041", "Trọng lượng bán phải lớn hơn 0.", 400);
        }

        if (request.ChiTiet.Any(x => x.PhanTramGiamGia is < 0m or > 100m))
        {
            throw new BusinessException("INVALID_DISCOUNT_PERCENT", "Phần trăm giảm giá từng dòng phải nằm trong khoảng từ 0% đến 100%.", 400);
        }

        if (request.ChiTiet.Select(x => x.MaMH).Distinct().Count() != request.ChiTiet.Count)
        {
            throw new BusinessException("BUSINESS_RULE_50042", "Giỏ hàng có mã mặt hàng bị trùng dòng.", 400);
        }

        await conn.OpenAsync(ct);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

        try
        {
            string? vaiTro = await conn.ExecuteScalarAsync<string?>(new CommandDefinition(
                "SELECT VaiTro FROM dbo.NguoiDung WHERE MaND = @MaND AND TrangThai = 1;",
                new { MaND = maNV },
                transaction: tx,
                cancellationToken: ct));

            if (string.IsNullOrEmpty(vaiTro))
            {
                throw new BusinessException("BUSINESS_RULE_50043", "Tài khoản người lập hóa đơn không hợp lệ hoặc đã bị khóa.", 400);
            }

            bool isOwner = string.Equals(vaiTro, UserRoles.ChuSoHuu, StringComparison.Ordinal);

            string? loaiKH = await conn.ExecuteScalarAsync<string?>(new CommandDefinition(
                "SELECT LoaiKhachHang FROM dbo.KhachHang WHERE MaKH = @MaKH AND TrangThai = 1;",
                new { request.MaKH },
                transaction: tx,
                cancellationToken: ct));

            if (string.IsNullOrEmpty(loaiKH))
            {
                throw new BusinessException("RESOURCE_NOT_FOUND", "Khách hàng không tồn tại hoặc đã bị vô hiệu hóa.", 404);
            }

            if (loaiKH == "KhachLe" && !request.GiaoNgayTaiQuay)
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50045",
                    "Luồng xuất đi giao nghiệm thu sau chỉ áp dụng cho Đại lý / Nhà hàng.",
                    400);
            }

            bool laKhachSi = loaiKH is "DaiLy" or "NhaHang";
            string loaiDon = laKhachSi ? "BanSi" : "BanLe";
            byte trangThai = (laKhachSi && !request.GiaoNgayTaiQuay) ? (byte)1 : (byte)3;

            if (trangThai == 1 && string.IsNullOrWhiteSpace(request.NguoiGiaoHang))
            {
                throw new BusinessException(
                    "BUSINESS_RULE_50046",
                    "Đơn xuất đi giao bắt buộc nhập tên Người giao hàng để kiểm soát nghiệm thu.",
                    400);
            }

            // 1. Nạp danh sách mặt hàng & khóa dòng MatHang theo thứ tự MaMH tăng dần (UPDLOCK, HOLDLOCK)
            //    Thứ tự khóa nhất quán: MatHang -> KhachHang -> BoDemChungTu ('PT')
            int[] maMHs = request.ChiTiet.Select(x => x.MaMH).OrderBy(id => id).ToArray();

            const string loadProductsSql = """
                SELECT mh.MaMH, mh.TenMH, mh.MaNhom, nh.NguongKgGiaSi, nh.PhanTramGiamGia AS PhanTramGiamGiaNhom,
                       mh.SoLuongTon, mh.GiaBanSi, mh.GiaBanLe, mh.GiaVonBinhQuan, mh.TrangThai
                FROM dbo.MatHang mh WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN dbo.NhomHang nh ON mh.MaNhom = nh.MaNhom
                WHERE mh.MaMH IN @MaMHs
                ORDER BY mh.MaMH;
                """;

            var productMap = (await conn.QueryAsync<ProductPricingRow>(new CommandDefinition(
                loadProductsSql, new { MaMHs = maMHs }, transaction: tx, cancellationToken: ct)))
                .ToDictionary(p => p.MaMH);

            if (productMap.Count < request.ChiTiet.Count)
            {
                throw new BusinessException("RESOURCE_NOT_FOUND", "Một hoặc nhiều mặt hàng không tồn tại trong hệ thống.", 404);
            }

            // 2. Tính giá niêm yết & giảm giá % trên thành tiền từng dòng hoàn toàn trên Backend
            var tongKgTheoNhom = request.ChiTiet
                .GroupBy(item => productMap[item.MaMH].MaNhom)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.SoLuong));

            var pricedLines = new List<PricedLine>(request.ChiTiet.Count);
            foreach (HoaDonItemRequest item in request.ChiTiet.OrderBy(x => x.MaMH))
            {
                ProductPricingRow prod = productMap[item.MaMH];
                bool apDungGiaSi = laKhachSi;

                decimal donGiaBan = apDungGiaSi ? prod.GiaBanSi : prod.GiaBanLe;
                string loaiGiaApDung = apDungGiaSi ? "GiaSi" : "GiaLe";

                if (donGiaBan <= 0)
                {
                    throw new BusinessException(
                        "BUSINESS_RULE_50048",
                        "Có mặt hàng chưa được thiết lập đơn giá bán (> 0). Vui lòng báo Chủ sở hữu cập nhật bảng giá.",
                        400);
                }

                decimal phanTramTuDong = (!laKhachSi
                    && prod.NguongKgGiaSi.HasValue
                    && tongKgTheoNhom[prod.MaNhom] >= prod.NguongKgGiaSi.Value
                    && prod.PhanTramGiamGiaNhom > 0m)
                    ? Math.Round(prod.PhanTramGiamGiaNhom, 2, MidpointRounding.AwayFromZero)
                    : 0m;

                decimal phanTramGiam;
                if (laKhachSi)
                {
                    if (item.PhanTramGiamGia is > 0m)
                    {
                        throw new BusinessException(
                            "DISCOUNT_NOT_ALLOWED_WHOLESALE",
                            "Đơn bán sỉ đã áp dụng giá sỉ riêng, không hỗ trợ giảm giá % từng dòng.",
                            400);
                    }

                    phanTramGiam = 0m;
                }
                else if (item.PhanTramGiamGia.HasValue)
                {
                    decimal reqPct = Math.Round(item.PhanTramGiamGia.Value, 2, MidpointRounding.AwayFromZero);
                    if (!isOwner && reqPct != phanTramTuDong)
                    {
                        throw new BusinessException(
                            "FORBIDDEN_DISCOUNT_OVERRIDE",
                            "Chỉ Chủ sở hữu mới có quyền chỉnh sửa tay phần trăm giảm giá.",
                            403);
                    }

                    phanTramGiam = reqPct;
                }
                else
                {
                    phanTramGiam = phanTramTuDong;
                }

                decimal thanhTienGoc = Math.Round(item.SoLuong * donGiaBan, 0, MidpointRounding.AwayFromZero);
                decimal tienGiam = Math.Round(thanhTienGoc * phanTramGiam / 100m, 0, MidpointRounding.AwayFromZero);
                decimal thanhTien = thanhTienGoc - tienGiam;
                pricedLines.Add(new PricedLine(prod, item.SoLuong, donGiaBan, loaiGiaApDung, phanTramGiam, thanhTien));
            }

            decimal tongTien = pricedLines.Sum(x => x.ThanhTien);

            // 3. Kiểm tra hợp lệ thanh toán
            decimal daThanhToan = request.DaThanhToan;
            string? hinhThucTT = request.HinhThucTT;

            if (trangThai == 1)
            {
                daThanhToan = 0;
                hinhThucTT = null;
            }
            else
            {
                if (daThanhToan < 0 || daThanhToan > tongTien)
                {
                    throw new BusinessException("BUSINESS_RULE_50049", "Số tiền thanh toán không hợp lệ.", 400);
                }

                if (loaiKH == "KhachLe" && daThanhToan < tongTien)
                {
                    throw new BusinessException(
                        "BUSINESS_RULE_50050",
                        "Khách lẻ bắt buộc thanh toán đủ 100%, không được phép ghi nợ.",
                        400);
                }

                if (tongTien == 0m)
                {
                    daThanhToan = 0m;
                    hinhThucTT = null;
                }
                else
                {
                    string httt = hinhThucTT ?? string.Empty;
                    bool hopLe =
                        (httt == "GhiNo" && daThanhToan == 0)
                        || ((httt is "TienMat" or "VietQR") && daThanhToan > 0);

                    if (!hopLe)
                    {
                        throw new BusinessException(
                            "BUSINESS_RULE_50051",
                            "Hình thức thanh toán không khớp với số tiền thanh toán ngay.",
                            400);
                    }
                }
            }

            // 4. Kiểm tra tồn kho & trạng thái kinh doanh trước khi trừ
            foreach (PricedLine line in pricedLines)
            {
                if (!line.Product.TrangThai)
                {
                    throw new BusinessException(
                        "INSUFFICIENT_STOCK",
                        $"Mặt hàng \"{line.Product.TenMH}\" đã ngừng kinh doanh, không khả dụng để xuất bán.",
                        409);
                }

                if (line.Product.SoLuongTon < line.SoLuong)
                {
                    string tonStr = line.Product.SoLuongTon.ToString("0.###", CultureInfo.InvariantCulture);
                    string xuatStr = line.SoLuong.ToString("0.###", CultureInfo.InvariantCulture);
                    throw new BusinessException(
                        "INSUFFICIENT_STOCK",
                        $"Mặt hàng \"{line.Product.TenMH}\" chỉ còn {tonStr} kg, không đủ xuất {xuatStr} kg.",
                        409);
                }
            }

            // 5. Sinh số hóa đơn, trừ tồn MatHang & ghi sổ cái TheKho
            string soHoaDon = await VoucherAndLedgerHelper.SinhSoChungTuAsync(conn, tx, "HD", ct);

            const string deductStockSql = """
                UPDATE dbo.MatHang
                SET SoLuongTon = SoLuongTon - @SoLuong
                WHERE MaMH = @MaMH AND SoLuongTon >= @SoLuong AND TrangThai = 1;
                """;

            const string insertTheKhoSql = """
                INSERT INTO dbo.TheKho (
                    MaMH, LoaiGiaoDich, SoChungTu, TonTruoc, SoLuongBienDong,
                    TonSau, GiaVonTruoc, GiaVonSau, NguoiThucHien
                )
                VALUES (
                    @MaMH, 'XUAT_BAN', @SoChungTu, @TonTruoc, @SoLuongBienDong,
                    @TonSau, @GiaVonTruoc, @GiaVonSau, @NguoiThucHien
                );
                """;

            foreach (PricedLine line in pricedLines)
            {
                int affected = await conn.ExecuteAsync(new CommandDefinition(
                    deductStockSql,
                    new { line.Product.MaMH, line.SoLuong },
                    transaction: tx,
                    cancellationToken: ct));

                if (affected == 0)
                {
                    throw new BusinessException("INSUFFICIENT_STOCK", "Mặt hàng không khả dụng hoặc không đủ tồn để xuất bán.", 409);
                }

                decimal tonTruoc = line.Product.SoLuongTon;
                decimal tonSau = tonTruoc - line.SoLuong;

                await conn.ExecuteAsync(new CommandDefinition(
                    insertTheKhoSql,
                    new
                    {
                        line.Product.MaMH,
                        SoChungTu = soHoaDon,
                        TonTruoc = tonTruoc,
                        SoLuongBienDong = -line.SoLuong,
                        TonSau = tonSau,
                        GiaVonTruoc = line.Product.GiaVonBinhQuan,
                        GiaVonSau = line.Product.GiaVonBinhQuan,
                        NguoiThucHien = maNV
                    },
                    transaction: tx,
                    cancellationToken: ct));
            }

            // 6. Lưu HoaDon & ChiTietHoaDon
            const string insertHoaDonSql = """
                INSERT INTO dbo.HoaDon (
                    SoHoaDon, MaKH, MaNV, LoaiDon, NguoiGiaoHang, TongTien, TienTamThu, DaThanhToan,
                    HinhThucTT, MaVietQR, GhiChu, TrangThai, NgayHoanTat
                )
                VALUES (
                    @SoHoaDon, @MaKH, @MaNV, @LoaiDon, @NguoiGiaoHang, @TongTien, 0, @DaThanhToan,
                    @HinhThucTT, @MaVietQR, @GhiChu, @TrangThai,
                    CASE WHEN @TrangThai = 3 THEN SYSDATETIME() ELSE NULL END
                );
                SELECT CAST(SCOPE_IDENTITY() AS BIGINT);
                """;

            long maHD = await conn.ExecuteScalarAsync<long>(new CommandDefinition(
                insertHoaDonSql,
                new
                {
                    SoHoaDon = soHoaDon,
                    request.MaKH,
                    MaNV = maNV,
                    LoaiDon = loaiDon,
                    NguoiGiaoHang = trangThai == 1 ? request.NguoiGiaoHang!.Trim() : null,
                    TongTien = tongTien,
                    DaThanhToan = daThanhToan,
                    HinhThucTT = hinhThucTT,
                    request.MaVietQR,
                    request.GhiChu,
                    TrangThai = trangThai
                },
                transaction: tx,
                cancellationToken: ct));

            const string insertChiTietSql = """
                INSERT INTO dbo.ChiTietHoaDon (
                    MaHD, MaMH, SoLuongXuat, SoLuongThucNhan, DonGiaBan, LoaiGiaApDung, PhanTramGiamGia, GiaVonLucBan
                )
                VALUES (
                    @MaHD, @MaMH, @SoLuongXuat, @SoLuongThucNhan, @DonGiaBan, @LoaiGiaApDung, @PhanTramGiamGia, @GiaVonLucBan
                );
                """;

            foreach (PricedLine line in pricedLines)
            {
                await conn.ExecuteAsync(new CommandDefinition(
                    insertChiTietSql,
                    new
                    {
                        MaHD = maHD,
                        line.Product.MaMH,
                        SoLuongXuat = line.SoLuong,
                        SoLuongThucNhan = line.SoLuong,
                        line.DonGiaBan,
                        line.LoaiGiaApDung,
                        line.PhanTramGiamGia,
                        GiaVonLucBan = line.Product.GiaVonBinhQuan
                    },
                    transaction: tx,
                    cancellationToken: ct));
            }

            // 7. Nếu hoàn tất ngay tại quầy -> ghi nhận Phiếu thu & Công nợ Khách hàng
            if (trangThai == 3)
            {
                await VoucherAndLedgerHelper.GhiNhanThuVaCongNoKhachHangAsync(
                    conn,
                    tx,
                    maHD,
                    soHoaDon,
                    request.MaKH,
                    loaiDon,
                    maNV,
                    tongTien,
                    daThanhToan,
                    hinhThucTT,
                    $"Thu ngay theo {soHoaDon}",
                    ct);
            }

            await tx.CommitAsync(ct);
            return new CreatedVoucherResponse(maHD, soHoaDon);
        }
        catch
        {
            await tx.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
