USE QuanLyThuyHaiSan;
GO

-- 1. View bán hàng POS cho Nhân viên (Ẩn hoàn toàn GiaThuMua & GiaVonBinhQuan)
CREATE OR ALTER VIEW dbo.vw_MatHang_BanHang
AS
SELECT
    mh.MaMH, mh.MaSKU, mh.TenMH,
    nh.MaNhom, nh.TenNhom, nh.NguongKgGiaSi, nh.PhanTramGiamGia,
    kb.MaBe, kb.TenBe,
    mh.SoLuongTon, mh.NguongTonToiThieu,
    mh.GiaBanSi, mh.GiaBanLe,
    CAST(CASE WHEN mh.NguongTonToiThieu > 0 AND mh.SoLuongTon <= mh.NguongTonToiThieu THEN 1 ELSE 0 END AS BIT) AS CanhBaoSapHet
FROM dbo.MatHang mh
INNER JOIN dbo.NhomHang nh ON mh.MaNhom = nh.MaNhom
LEFT  JOIN dbo.KhoBe    kb ON mh.MaBe   = kb.MaBe
WHERE mh.TrangThai = 1;
GO

-- 2. View cảnh báo mặt hàng chạm ngưỡng tồn tối thiểu
CREATE OR ALTER VIEW dbo.vw_CanhBaoTonKho
AS
SELECT
    mh.MaMH, mh.MaSKU, mh.TenMH, nh.TenNhom, kb.TenBe,
    mh.SoLuongTon, mh.NguongTonToiThieu,
    (mh.NguongTonToiThieu - mh.SoLuongTon) AS SoKgThieuHut
FROM dbo.MatHang mh
INNER JOIN dbo.NhomHang nh ON mh.MaNhom = nh.MaNhom
LEFT  JOIN dbo.KhoBe    kb ON mh.MaBe   = kb.MaBe
WHERE mh.TrangThai = 1
  AND mh.NguongTonToiThieu > 0
  AND mh.SoLuongTon <= mh.NguongTonToiThieu;
GO

-- 3. View hàng đợi xử lý đơn sỉ (Đang giao & Chờ Chủ duyệt hoàn hàng, kèm NguoiGiaoHang)
CREATE OR ALTER VIEW dbo.vw_HoaDon_ChoXuLy
AS
SELECT
    hd.MaHD, hd.SoHoaDon, hd.NgayLap, hd.TrangThai,
    CASE hd.TrangThai WHEN 1 THEN N'Đang giao' WHEN 2 THEN N'Chờ duyệt hoàn hàng' END AS TenTrangThai,
    kh.MaKH, kh.TenKH, kh.SoDienThoai,
    hd.NguoiGiaoHang,
    nvLap.HoTen AS NguoiLap,
    nvNT.HoTen  AS NguoiNghiemThu,
    hd.TongTien, hd.TienTamThu, hd.HinhThucTT, hd.LyDoTuChoi,
    SUM(ct.SoLuongXuat)     AS TongKgXuat,
    SUM(ct.SoLuongThucNhan) AS TongKgThucNhan,
    SUM(ct.SoLuongHoan)     AS TongKgHoan
FROM dbo.HoaDon hd
INNER JOIN dbo.KhachHang kh     ON hd.MaKH = kh.MaKH
INNER JOIN dbo.NguoiDung nvLap  ON hd.MaNV = nvLap.MaND
LEFT  JOIN dbo.NguoiDung nvNT   ON hd.NguoiNghiemThu = nvNT.MaND
INNER JOIN dbo.ChiTietHoaDon ct ON hd.MaHD = ct.MaHD
WHERE hd.TrangThai IN (1, 2)
GROUP BY
    hd.MaHD, hd.SoHoaDon, hd.NgayLap, hd.TrangThai,
    kh.MaKH, kh.TenKH, kh.SoDienThoai, hd.NguoiGiaoHang,
    nvLap.HoTen, nvNT.HoTen,
    hd.TongTien, hd.TienTamThu, hd.HinhThucTT, hd.LyDoTuChoi;
GO

-- 4. View Sổ quỹ tiền mặt & chuyển khoản theo ngày (Gồm cả tiền tạm giữ trạng thái 2 để khớp két cuối ca)
CREATE OR ALTER VIEW dbo.vw_SoQuyTienMat_Ngay
AS
WITH DongTien AS (
    SELECT CAST(NgayThu AS DATE) AS Ngay,
           CASE WHEN HinhThucTT = 'TienMat' THEN SoTien ELSE 0 END AS ThuTienMat,
           CASE WHEN HinhThucTT = 'VietQR'  THEN SoTien ELSE 0 END AS ThuVietQR,
           CAST(0 AS DECIMAL(18,0)) AS ChiTienMat,
           CAST(0 AS DECIMAL(18,0)) AS ChiChuyenKhoan,
           CAST(0 AS DECIMAL(18,0)) AS TienMatTamGiu,
           CAST(0 AS DECIMAL(18,0)) AS VietQRTamGiu
    FROM dbo.PhieuThu
    WHERE TrangThai = 1

    UNION ALL

    SELECT CAST(NgayChi AS DATE),
           0, 0,
           CASE WHEN HinhThucTT = 'TienMat'     THEN SoTien ELSE 0 END,
           CASE WHEN HinhThucTT = 'ChuyenKhoan' THEN SoTien ELSE 0 END,
           0, 0
    FROM dbo.PhieuChi
    WHERE TrangThai = 1

    UNION ALL

    SELECT CAST(ISNULL(ls.NgayNghiemThu, hd.NgayLap) AS DATE),
           0, 0, 0, 0,
           CASE WHEN hd.HinhThucTT = 'TienMat' THEN hd.TienTamThu ELSE 0 END,
           CASE WHEN hd.HinhThucTT = 'VietQR'  THEN hd.TienTamThu ELSE 0 END
    FROM dbo.HoaDon hd
    OUTER APPLY (
        SELECT TOP 1 l.ThoiGian AS NgayNghiemThu
        FROM dbo.LichSuNghiemThu l
        WHERE l.MaHD = hd.MaHD AND l.HanhDong = 'NGHIEM_THU'
        ORDER BY l.ThoiGian DESC
    ) ls
    WHERE hd.TrangThai = 2 AND hd.TienTamThu > 0
)
SELECT
    Ngay,
    SUM(ThuTienMat)     AS ThuTienMatChinhThuc,
    SUM(ChiTienMat)     AS ChiTienMatChinhThuc,
    SUM(TienMatTamGiu)  AS TienMatTamGiuChoDuyet,
    SUM(ThuTienMat) - SUM(ChiTienMat) + SUM(TienMatTamGiu) AS ChenhLechTienMatThucTeTrongKet,
    SUM(ThuVietQR)      AS ThuVietQRChinhThuc,
    SUM(VietQRTamGiu)   AS VietQRTamGiuChoDuyet,
    SUM(ChiChuyenKhoan) AS ChiChuyenKhoan
FROM DongTien
GROUP BY Ngay;
GO

-- 5. View danh sách phiếu thu VietQR chưa đối chiếu sao kê (Cảnh báo quá hạn >= 24 giờ)
CREATE OR ALTER VIEW dbo.vw_VietQR_ChuaDoiSoat
AS
SELECT
    pt.MaPT, pt.SoPhieuThu, pt.NgayThu, pt.SoTien,
    kh.MaKH, kh.TenKH,
    hd.SoHoaDon,
    nv.HoTen AS NguoiThu,
    DATEDIFF(HOUR, pt.NgayThu, SYSDATETIME()) AS SoGioChoXacNhan,
    CAST(CASE WHEN DATEDIFF(HOUR, pt.NgayThu, SYSDATETIME()) >= 24 THEN 1 ELSE 0 END AS BIT) AS CanhBaoQuaHan24h,
    pt.GhiChu
FROM dbo.PhieuThu pt
INNER JOIN dbo.KhachHang kh ON pt.MaKH = kh.MaKH
INNER JOIN dbo.NguoiDung nv ON pt.MaNV = nv.MaND
LEFT  JOIN dbo.HoaDon    hd ON pt.MaHD = hd.MaHD
WHERE pt.HinhThucTT = 'VietQR'
  AND pt.TrangThai = 1
  AND pt.DaXacNhanSaoKe = 0;
GO

-- 6. View Lợi nhuận gộp theo từng hóa đơn hoàn tất (Dành cho Chủ sở hữu)
CREATE OR ALTER VIEW dbo.vw_LoiNhuanGop_HoaDon
AS
SELECT
    hd.MaHD, hd.SoHoaDon,
    CAST(hd.NgayHoanTat AS DATE) AS NgayHoanTat,
    hd.LoaiDon, kh.MaKH, kh.TenKH, kh.LoaiKhachHang,
    SUM(ct.ThanhTienThucTe) AS DoanhThuThuan,
    SUM(CAST(ROUND(ct.SoLuongThucNhan * ct.GiaVonLucBan, 0) AS DECIMAL(18,0))) AS GiaVonHangBan,
    ISNULL(SUM(xl.TongThietHai), 0) AS ThietHaiHangHoan,
    SUM(ct.ThanhTienThucTe)
        - SUM(CAST(ROUND(ct.SoLuongThucNhan * ct.GiaVonLucBan, 0) AS DECIMAL(18,0)))
        - ISNULL(SUM(xl.TongThietHai), 0) AS LoiNhuanGopHoaDon
FROM dbo.HoaDon hd
INNER JOIN dbo.KhachHang kh     ON hd.MaKH = kh.MaKH
INNER JOIN dbo.ChiTietHoaDon ct ON hd.MaHD = ct.MaHD
LEFT JOIN (
    SELECT MaCTHD, SUM(GiaTriThietHai) AS TongThietHai
    FROM dbo.XuLyHangHoan
    GROUP BY MaCTHD
) xl ON ct.MaCTHD = xl.MaCTHD
WHERE hd.TrangThai = 3
GROUP BY
    hd.MaHD, hd.SoHoaDon, CAST(hd.NgayHoanTat AS DATE),
    hd.LoaiDon, kh.MaKH, kh.TenKH, kh.LoaiKhachHang;
GO

-- 7. View Báo cáo P&L tổng hợp theo ngày (Gồm Doanh thu, Giá vốn, Thiệt hại hàng hoàn kể cả đơn đã hủy sau xử lý, và Thiệt hại điều chỉnh tại bể)
CREATE OR ALTER VIEW dbo.vw_BaoCao_PnL_TheoNgay
AS
WITH PnLStream AS (
    -- Doanh thu và giá vốn của các hóa đơn đã Hoàn tất
    SELECT
        CAST(hd.NgayHoanTat AS DATE) AS Ngay,
        SUM(ct.ThanhTienThucTe) AS DoanhThuThuan,
        SUM(CAST(ROUND(ct.SoLuongThucNhan * ct.GiaVonLucBan, 0) AS DECIMAL(18,0))) AS GiaVonHangBan,
        CAST(0 AS DECIMAL(18,0)) AS ThietHaiHangHoan,
        CAST(0 AS DECIMAL(18,0)) AS ThietHaiDieuChinhBe
    FROM dbo.HoaDon hd
    INNER JOIN dbo.ChiTietHoaDon ct ON hd.MaHD = ct.MaHD
    WHERE hd.TrangThai = 3
    GROUP BY CAST(hd.NgayHoanTat AS DATE)

    UNION ALL

    -- Toàn bộ thiệt hại hàng hoàn thực tế đã ghi nhận (không bị mất dấu nếu hóa đơn sau đó bị hủy)
    SELECT
        CAST(NgayXuLy AS DATE),
        0, 0,
        SUM(GiaTriThietHai),
        0
    FROM dbo.XuLyHangHoan
    WHERE GiaTriThietHai > 0
    GROUP BY CAST(NgayXuLy AS DATE)

    UNION ALL

    -- Thiệt hại do hàng yếu/chết chuyển mã thanh lý tại bể hoặc kiểm kê thiếu
    SELECT
        CAST(NgayLap AS DATE),
        0, 0, 0,
        SUM(TongThietHai)
    FROM dbo.PhieuDieuChinhTon
    WHERE TongThietHai > 0
    GROUP BY CAST(NgayLap AS DATE)
)
SELECT
    Ngay,
    SUM(DoanhThuThuan)      AS DoanhThuThuan,
    SUM(GiaVonHangBan)      AS GiaVonHangBan,
    SUM(ThietHaiHangHoan)   AS ThietHaiHangHoan,
    SUM(ThietHaiDieuChinhBe) AS ThietHaiDieuChinhBe,
    SUM(DoanhThuThuan) - SUM(GiaVonHangBan) - SUM(ThietHaiHangHoan) - SUM(ThietHaiDieuChinhBe) AS LoiNhuanGopThuan
FROM PnLStream
GROUP BY Ngay;
GO

-- 8. View Tự kiểm toán: Đối chiếu số dư cuối AND kiểm tra liền mạch chuỗi sổ cái bằng LAG()
CREATE OR ALTER VIEW dbo.vw_KiemToan_SoDu
AS
WITH TheKhoChain AS (
    SELECT MaTK, MaMH, TonTruoc, TonSau,
           LAG(TonSau) OVER (PARTITION BY MaMH ORDER BY MaTK ASC) AS PrevTonSau,
           ROW_NUMBER() OVER (PARTITION BY MaMH ORDER BY MaTK DESC) AS rnLast
    FROM dbo.TheKho
),
CongNoKHChain AS (
    SELECT MaSCN, MaKH, DuNoTruoc, DuNoSau,
           LAG(DuNoSau) OVER (PARTITION BY MaKH ORDER BY MaSCN ASC) AS PrevDuNoSau,
           ROW_NUMBER() OVER (PARTITION BY MaKH ORDER BY MaSCN DESC) AS rnLast
    FROM dbo.SoCongNo
    WHERE MaKH IS NOT NULL
),
CongNoNCCChain AS (
    SELECT MaSCN, MaNCC, DuNoTruoc, DuNoSau,
           LAG(DuNoSau) OVER (PARTITION BY MaNCC ORDER BY MaSCN ASC) AS PrevDuNoSau,
           ROW_NUMBER() OVER (PARTITION BY MaNCC ORDER BY MaSCN DESC) AS rnLast
    FROM dbo.SoCongNo
    WHERE MaNCC IS NOT NULL
)
-- A. Lệch số dư cuối Tồn kho vs TheKho
SELECT N'LechSoDu_TonKho' AS LoaiBatThuong, mh.MaMH AS MaDoiTuong, mh.TenMH AS MoTa,
       CAST(mh.SoLuongTon AS DECIMAL(18,3)) AS GiaTriBangChinh,
       CAST(ISNULL(tk.TonSau, 0) AS DECIMAL(18,3)) AS GiaTriSoCai
FROM dbo.MatHang mh
LEFT JOIN TheKhoChain tk ON mh.MaMH = tk.MaMH AND tk.rnLast = 1
WHERE mh.SoLuongTon <> ISNULL(tk.TonSau, 0)

UNION ALL

-- B. Lệch số dư mở đầu hoặc đứt gãy chuỗi TheKho (dòng đầu TonTruoc <> 0, hoặc TonTruoc <> TonSau dòng liền trước)
SELECT CASE WHEN PrevTonSau IS NULL THEN N'SaiSoDuDau_TheKho' ELSE N'DutChuoi_TheKho' END,
       MaMH, N'MaTK=' + CAST(MaTK AS NVARCHAR(20)),
       CAST(TonTruoc AS DECIMAL(18,3)), CAST(ISNULL(PrevTonSau, 0) AS DECIMAL(18,3))
FROM TheKhoChain
WHERE (PrevTonSau IS NULL AND TonTruoc <> 0)
   OR (PrevTonSau IS NOT NULL AND TonTruoc <> PrevTonSau)

UNION ALL

-- C. Lệch số dư cuối Công nợ Khách hàng vs SoCongNo
SELECT N'LechSoDu_CongNoKH', kh.MaKH, kh.TenKH,
       CAST(kh.DuNoPhaiThu AS DECIMAL(18,3)), CAST(ISNULL(cn.DuNoSau, 0) AS DECIMAL(18,3))
FROM dbo.KhachHang kh
LEFT JOIN CongNoKHChain cn ON kh.MaKH = cn.MaKH AND cn.rnLast = 1
WHERE kh.DuNoPhaiThu <> ISNULL(cn.DuNoSau, 0)

UNION ALL

-- D. Lệch số dư mở đầu hoặc đứt gãy chuỗi SoCongNo Khách hàng
SELECT CASE WHEN PrevDuNoSau IS NULL THEN N'SaiSoDuDau_SoCongNoKH' ELSE N'DutChuoi_SoCongNoKH' END,
       MaKH, N'MaSCN=' + CAST(MaSCN AS NVARCHAR(20)),
       CAST(DuNoTruoc AS DECIMAL(18,3)), CAST(ISNULL(PrevDuNoSau, 0) AS DECIMAL(18,3))
FROM CongNoKHChain
WHERE (PrevDuNoSau IS NULL AND DuNoTruoc <> 0)
   OR (PrevDuNoSau IS NOT NULL AND DuNoTruoc <> PrevDuNoSau)

UNION ALL

-- E. Lệch số dư cuối Công nợ Nhà cung cấp vs SoCongNo
SELECT N'LechSoDu_CongNoNCC', ncc.MaNCC, ncc.TenNCC,
       CAST(ncc.DuNoPhaiTra AS DECIMAL(18,3)), CAST(ISNULL(cn.DuNoSau, 0) AS DECIMAL(18,3))
FROM dbo.NhaCungCap ncc
LEFT JOIN CongNoNCCChain cn ON ncc.MaNCC = cn.MaNCC AND cn.rnLast = 1
WHERE ncc.DuNoPhaiTra <> ISNULL(cn.DuNoSau, 0)

UNION ALL

-- F. Lệch số dư mở đầu hoặc đứt gãy chuỗi SoCongNo Nhà cung cấp
SELECT CASE WHEN PrevDuNoSau IS NULL THEN N'SaiSoDuDau_SoCongNoNCC' ELSE N'DutChuoi_SoCongNoNCC' END,
       MaNCC, N'MaSCN=' + CAST(MaSCN AS NVARCHAR(20)),
       CAST(DuNoTruoc AS DECIMAL(18,3)), CAST(ISNULL(PrevDuNoSau, 0) AS DECIMAL(18,3))
FROM CongNoNCCChain
WHERE (PrevDuNoSau IS NULL AND DuNoTruoc <> 0)
   OR (PrevDuNoSau IS NOT NULL AND DuNoTruoc <> PrevDuNoSau);
GO