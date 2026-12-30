USE QuanLyThuyHaiSan;
GO

-- Migration: Chuyển cơ chế ưu đãi theo ngưỡng kg từ đổi đơn giá sỉ sang giảm giá trực tiếp (%) trên thành tiền từng dòng sản phẩm.
-- An toàn chạy lại nhiều lần (Idempotent) trên CSDL đang có dữ liệu.

-- 1. Thêm cấu hình PhanTramGiamGia trên dbo.NhomHang (mặc định 0% để Chủ sở hữu tự cấu hình)
IF COL_LENGTH(N'dbo.NhomHang', N'PhanTramGiamGia') IS NULL
BEGIN
    ALTER TABLE dbo.NhomHang
        ADD PhanTramGiamGia DECIMAL(5,2) NOT NULL
            CONSTRAINT DF_NhomHang_GiamGia DEFAULT 0
            CONSTRAINT CK_NhomHang_GiamGia CHECK (PhanTramGiamGia >= 0 AND PhanTramGiamGia <= 100);

    PRINT N'Đã thêm cột PhanTramGiamGia vào dbo.NhomHang (mặc định 0%).';
END
ELSE
BEGIN
    PRINT N'Cột PhanTramGiamGia đã tồn tại trong dbo.NhomHang — bỏ qua.';
END
GO

-- 2. Thêm cột PhanTramGiamGia và đồng bộ công thức ThanhTienThucTe = ThanhTienGoc - ROUND(ThanhTienGoc * % / 100, 0) trên dbo.ChiTietHoaDon
DECLARE @CanCapNhatCTHD BIT = 0;

IF COL_LENGTH(N'dbo.ChiTietHoaDon', N'PhanTramGiamGia') IS NULL
    SET @CanCapNhatCTHD = 1;
ELSE
BEGIN
    DECLARE @FormulaDef NVARCHAR(MAX) = (
        SELECT cc.definition
        FROM sys.computed_columns cc
        WHERE cc.object_id = OBJECT_ID(N'dbo.ChiTietHoaDon')
          AND cc.name = N'ThanhTienThucTe'
    );

    IF @FormulaDef IS NULL
       OR @FormulaDef NOT LIKE N'%PhanTramGiamGia%'
       OR @FormulaDef LIKE N'%100 - PhanTramGiamGia%'
       OR @FormulaDef LIKE N'%(100)-%'
        SET @CanCapNhatCTHD = 1;
END

IF @CanCapNhatCTHD = 1
BEGIN
    IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ChiTietHoaDon_MaMH' AND object_id = OBJECT_ID(N'dbo.ChiTietHoaDon'))
        DROP INDEX IX_ChiTietHoaDon_MaMH ON dbo.ChiTietHoaDon;

    IF COL_LENGTH(N'dbo.ChiTietHoaDon', N'PhanTramGiamGia') IS NULL
    BEGIN
        ALTER TABLE dbo.ChiTietHoaDon
            ADD PhanTramGiamGia DECIMAL(5,2) NOT NULL
                CONSTRAINT DF_CTHD_GiamGia DEFAULT 0
                CONSTRAINT CK_CTHD_GiamGia CHECK (PhanTramGiamGia >= 0 AND PhanTramGiamGia <= 100);
    END

    IF COL_LENGTH(N'dbo.ChiTietHoaDon', N'ThanhTienThucTe') IS NOT NULL
        ALTER TABLE dbo.ChiTietHoaDon DROP COLUMN ThanhTienThucTe;

    ALTER TABLE dbo.ChiTietHoaDon
        ADD ThanhTienThucTe AS (
            CAST(ROUND(SoLuongThucNhan * DonGiaBan, 0) AS DECIMAL(18,0))
            - CAST(ROUND(CAST(ROUND(SoLuongThucNhan * DonGiaBan, 0) AS DECIMAL(18,0)) * PhanTramGiamGia / 100.0, 0) AS DECIMAL(18,0))
        ) PERSISTED;

    CREATE NONCLUSTERED INDEX IX_ChiTietHoaDon_MaMH
        ON dbo.ChiTietHoaDon(MaMH)
        INCLUDE (MaHD, SoLuongThucNhan, DonGiaBan, LoaiGiaApDung, PhanTramGiamGia, GiaVonLucBan, ThanhTienThucTe);

    IF DATABASE_PRINCIPAL_ID(N'role_Staff') IS NOT NULL
    BEGIN
        REVOKE SELECT ON dbo.ChiTietHoaDon FROM role_Staff;
        GRANT SELECT ON dbo.ChiTietHoaDon (
            MaCTHD, MaHD, MaMH, SoLuongXuat, SoLuongThucNhan, SoLuongHoan,
            DonGiaBan, LoaiGiaApDung, PhanTramGiamGia, ThanhTienThucTe
        ) TO role_Staff;
    END

    PRINT N'Đã cập nhật thành công cột PhanTramGiamGia và công thức ThanhTienThucTe trên dbo.ChiTietHoaDon.';
END
ELSE
BEGIN
    PRINT N'dbo.ChiTietHoaDon đã đồng bộ công thức giảm giá trực tiếp — bỏ qua.';
END
GO

-- 3. Cập nhật view dbo.vw_MatHang_BanHang bổ sung nh.PhanTramGiamGia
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
