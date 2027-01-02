USE QuanLyThuyHaiSan;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================================
   MIGRATION 10: ĐỒNG BỘ KIỂU DỮ LIỆU SIẾT CHẶT 100% VỚI ERD (draw.io)
   - An toàn chạy lại nhiều lần (Idempotent), KHÔNG xóa/mất dữ liệu hiện có.
   - Chạy bằng sqlcmd kèm cờ -I (QUOTED_IDENTIFIER ON) hoặc SSMS.
   - Sau file này chạy lại 08_indexes.sql và 06_roles.sql để khôi phục đủ Index & quyền.
============================================================================ */

-- 1. Gỡ tạm toàn bộ Non-PK Indexes, CHECK constraints, UNIQUE constraints trên 21 bảng
DECLARE @sql NVARCHAR(MAX) = N'';

SELECT @sql += N'DROP INDEX ' + QUOTENAME(i.name) + N' ON ' + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name) + N';' + CHAR(10)
FROM sys.indexes i
INNER JOIN sys.tables t ON i.object_id = t.object_id
INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
WHERE s.name = N'dbo'
  AND i.is_primary_key = 0
  AND i.is_unique_constraint = 0
  AND i.type > 0
  AND t.name IN (
      N'NguoiDung', N'KhoBe', N'NhomHang', N'MatHang', N'LichSuBangGia',
      N'NhaCungCap', N'KhachHang', N'BoDemChungTu', N'PhieuThuMua', N'ChiTietThuMua',
      N'HoaDon', N'ChiTietHoaDon', N'XuLyHangHoan', N'LichSuNghiemThu',
      N'PhieuDieuChinhTon', N'ChiTietDieuChinhTon', N'PhieuThu', N'PhieuChi',
      N'TheKho', N'SoCongNo', N'NhatKyHeThong'
  );
IF @sql <> N'' EXEC sys.sp_executesql @sql;

SET @sql = N'';
SELECT @sql += N'ALTER TABLE ' + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name) + N' DROP CONSTRAINT ' + QUOTENAME(c.name) + N';' + CHAR(10)
FROM sys.check_constraints c
INNER JOIN sys.tables t ON c.parent_object_id = t.object_id
INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
WHERE s.name = N'dbo';
IF @sql <> N'' EXEC sys.sp_executesql @sql;

SET @sql = N'';
SELECT @sql += N'ALTER TABLE ' + QUOTENAME(s.name) + N'.' + QUOTENAME(t.name) + N' DROP CONSTRAINT ' + QUOTENAME(k.name) + N';' + CHAR(10)
FROM sys.key_constraints k
INNER JOIN sys.tables t ON k.parent_object_id = t.object_id
INNER JOIN sys.schemas s ON t.schema_id = s.schema_id
WHERE s.name = N'dbo'
  AND k.type = 'UQ';
IF @sql <> N'' EXEC sys.sp_executesql @sql;

IF EXISTS (SELECT 1 FROM sys.key_constraints WHERE name = N'PK_BoDemChungTu' AND parent_object_id = OBJECT_ID(N'dbo.BoDemChungTu'))
    ALTER TABLE dbo.BoDemChungTu DROP CONSTRAINT PK_BoDemChungTu;
GO

-- 2. Gỡ tạm 5 cột tính toán PERSISTED phụ thuộc vào cột sắp ALTER
IF COL_LENGTH(N'dbo.PhieuThuMua', N'ConNo') IS NOT NULL
    ALTER TABLE dbo.PhieuThuMua DROP COLUMN ConNo;
IF COL_LENGTH(N'dbo.ChiTietThuMua', N'ThanhTien') IS NOT NULL
    ALTER TABLE dbo.ChiTietThuMua DROP COLUMN ThanhTien;
IF COL_LENGTH(N'dbo.HoaDon', N'ConNo') IS NOT NULL
    ALTER TABLE dbo.HoaDon DROP COLUMN ConNo;
IF COL_LENGTH(N'dbo.ChiTietHoaDon', N'SoLuongHoan') IS NOT NULL
    ALTER TABLE dbo.ChiTietHoaDon DROP COLUMN SoLuongHoan;
IF COL_LENGTH(N'dbo.ChiTietHoaDon', N'ThanhTienThucTe') IS NOT NULL
    ALTER TABLE dbo.ChiTietHoaDon DROP COLUMN ThanhTienThucTe;
GO

-- 3. ALTER COLUMN đồng bộ 100% kiểu dữ liệu siết chặt trên 21 bảng
-- 3.1. KhoBe
ALTER TABLE dbo.KhoBe ALTER COLUMN TenBe NVARCHAR(50) NOT NULL;
ALTER TABLE dbo.KhoBe ALTER COLUMN MoTa  NVARCHAR(120) NULL;

-- 3.2. NhomHang
ALTER TABLE dbo.NhomHang ALTER COLUMN TenNhom       NVARCHAR(40)  NOT NULL;
ALTER TABLE dbo.NhomHang ALTER COLUMN NguongKgGiaSi DECIMAL(6,3)  NULL;
ALTER TABLE dbo.NhomHang ALTER COLUMN MoTa          NVARCHAR(120) NULL;

-- 3.3. MatHang
ALTER TABLE dbo.MatHang ALTER COLUMN MaSKU             VARCHAR(20)  NOT NULL;
ALTER TABLE dbo.MatHang ALTER COLUMN TenMH             NVARCHAR(60) NOT NULL;
ALTER TABLE dbo.MatHang ALTER COLUMN SoLuongTon        DECIMAL(8,3) NOT NULL;
ALTER TABLE dbo.MatHang ALTER COLUMN NguongTonToiThieu DECIMAL(6,3) NOT NULL;
ALTER TABLE dbo.MatHang ALTER COLUMN GiaThuMua         DECIMAL(9,0) NOT NULL;
ALTER TABLE dbo.MatHang ALTER COLUMN GiaBanSi          DECIMAL(9,0) NOT NULL;
ALTER TABLE dbo.MatHang ALTER COLUMN GiaBanLe          DECIMAL(9,0) NOT NULL;
ALTER TABLE dbo.MatHang ALTER COLUMN GiaVonBinhQuan    DECIMAL(9,0) NOT NULL;

-- 3.4. LichSuBangGia
ALTER TABLE dbo.LichSuBangGia ALTER COLUMN GiaThuMua DECIMAL(9,0) NOT NULL;
ALTER TABLE dbo.LichSuBangGia ALTER COLUMN GiaBanSi  DECIMAL(9,0) NOT NULL;
ALTER TABLE dbo.LichSuBangGia ALTER COLUMN GiaBanLe  DECIMAL(9,0) NOT NULL;

-- 3.5. NguoiDung
ALTER TABLE dbo.NguoiDung ALTER COLUMN TenDangNhap VARCHAR(25)  NOT NULL;
ALTER TABLE dbo.NguoiDung ALTER COLUMN MatKhauHash VARCHAR(60)  NOT NULL;
ALTER TABLE dbo.NguoiDung ALTER COLUMN HoTen       NVARCHAR(40) NOT NULL;
ALTER TABLE dbo.NguoiDung ALTER COLUMN SoDienThoai VARCHAR(11)  NULL;
ALTER TABLE dbo.NguoiDung ALTER COLUMN VaiTro      VARCHAR(10)  NOT NULL;

-- 3.6. NhaCungCap
ALTER TABLE dbo.NhaCungCap ALTER COLUMN TenNCC      NVARCHAR(80)  NOT NULL;
ALTER TABLE dbo.NhaCungCap ALTER COLUMN LoaiNCC     VARCHAR(10)   NOT NULL;
ALTER TABLE dbo.NhaCungCap ALTER COLUMN SoDienThoai VARCHAR(11)   NULL;
ALTER TABLE dbo.NhaCungCap ALTER COLUMN DiaChi      NVARCHAR(120) NULL;
ALTER TABLE dbo.NhaCungCap ALTER COLUMN SoTaiKhoan  VARCHAR(20)   NULL;
ALTER TABLE dbo.NhaCungCap ALTER COLUMN NganHang    NVARCHAR(50)  NULL;
ALTER TABLE dbo.NhaCungCap ALTER COLUMN DuNoPhaiTra DECIMAL(12,0) NOT NULL;

-- 3.7. KhachHang
ALTER TABLE dbo.KhachHang ALTER COLUMN TenKH         NVARCHAR(80)  NOT NULL;
ALTER TABLE dbo.KhachHang ALTER COLUMN LoaiKhachHang VARCHAR(10)   NOT NULL;
ALTER TABLE dbo.KhachHang ALTER COLUMN SoDienThoai   VARCHAR(11)   NULL;
ALTER TABLE dbo.KhachHang ALTER COLUMN DiaChi        NVARCHAR(120) NULL;
ALTER TABLE dbo.KhachHang ALTER COLUMN DuNoPhaiThu   DECIMAL(12,0) NOT NULL;

-- 3.8. BoDemChungTu
ALTER TABLE dbo.BoDemChungTu ALTER COLUMN LoaiChungTu VARCHAR(5) NOT NULL;

-- 3.9. PhieuThuMua & ChiTietThuMua
ALTER TABLE dbo.PhieuThuMua ALTER COLUMN SoPhieu     VARCHAR(18)   NOT NULL;
ALTER TABLE dbo.PhieuThuMua ALTER COLUMN TongTien    DECIMAL(12,0) NOT NULL;
ALTER TABLE dbo.PhieuThuMua ALTER COLUMN DaThanhToan DECIMAL(12,0) NOT NULL;
ALTER TABLE dbo.PhieuThuMua ALTER COLUMN HinhThucTT  VARCHAR(12)   NOT NULL;
ALTER TABLE dbo.PhieuThuMua ALTER COLUMN GhiChu      NVARCHAR(150) NULL;
ALTER TABLE dbo.PhieuThuMua ALTER COLUMN LyDoHuy     NVARCHAR(150) NULL;

ALTER TABLE dbo.ChiTietThuMua ALTER COLUMN SoLuong    DECIMAL(8,3) NOT NULL;
ALTER TABLE dbo.ChiTietThuMua ALTER COLUMN DonGiaNhap DECIMAL(9,0) NOT NULL;

-- 3.10. HoaDon & ChiTietHoaDon
ALTER TABLE dbo.HoaDon ALTER COLUMN SoHoaDon      VARCHAR(18)   NOT NULL;
ALTER TABLE dbo.HoaDon ALTER COLUMN LoaiDon       VARCHAR(6)    NOT NULL;
ALTER TABLE dbo.HoaDon ALTER COLUMN NguoiGiaoHang NVARCHAR(40)  NULL;
ALTER TABLE dbo.HoaDon ALTER COLUMN TongTien      DECIMAL(12,0) NOT NULL;
ALTER TABLE dbo.HoaDon ALTER COLUMN TienTamThu    DECIMAL(12,0) NOT NULL;
ALTER TABLE dbo.HoaDon ALTER COLUMN DaThanhToan   DECIMAL(12,0) NOT NULL;
ALTER TABLE dbo.HoaDon ALTER COLUMN HinhThucTT    VARCHAR(10)   NULL;
ALTER TABLE dbo.HoaDon ALTER COLUMN MaVietQR      VARCHAR(200)  NULL;
ALTER TABLE dbo.HoaDon ALTER COLUMN GhiChu        NVARCHAR(150) NULL;
ALTER TABLE dbo.HoaDon ALTER COLUMN LyDoTuChoi    NVARCHAR(150) NULL;
ALTER TABLE dbo.HoaDon ALTER COLUMN LyDoHuy       NVARCHAR(150) NULL;

ALTER TABLE dbo.ChiTietHoaDon ALTER COLUMN SoLuongXuat     DECIMAL(8,3) NOT NULL;
ALTER TABLE dbo.ChiTietHoaDon ALTER COLUMN SoLuongThucNhan DECIMAL(8,3) NOT NULL;
ALTER TABLE dbo.ChiTietHoaDon ALTER COLUMN DonGiaBan       DECIMAL(9,0) NOT NULL;
ALTER TABLE dbo.ChiTietHoaDon ALTER COLUMN LoaiGiaApDung   VARCHAR(6)   NOT NULL;
ALTER TABLE dbo.ChiTietHoaDon ALTER COLUMN GiaVonLucBan    DECIMAL(9,0) NOT NULL;

-- 3.11. XuLyHangHoan
ALTER TABLE dbo.XuLyHangHoan ALTER COLUMN SoLuong        DECIMAL(8,3)  NOT NULL;
ALTER TABLE dbo.XuLyHangHoan ALTER COLUMN GiaTriThietHai DECIMAL(12,0) NOT NULL;
ALTER TABLE dbo.XuLyHangHoan ALTER COLUMN GhiChu         NVARCHAR(150) NULL;

-- 3.12. LichSuNghiemThu
ALTER TABLE dbo.LichSuNghiemThu ALTER COLUMN LanThu         TINYINT       NOT NULL;
ALTER TABLE dbo.LichSuNghiemThu ALTER COLUMN HanhDong       VARCHAR(12)   NOT NULL;
ALTER TABLE dbo.LichSuNghiemThu ALTER COLUMN TongKgThucNhan DECIMAL(8,3)  NOT NULL;
ALTER TABLE dbo.LichSuNghiemThu ALTER COLUMN TongKgHoan     DECIMAL(8,3)  NOT NULL;
ALTER TABLE dbo.LichSuNghiemThu ALTER COLUMN TienTamThu     DECIMAL(12,0) NOT NULL;
ALTER TABLE dbo.LichSuNghiemThu ALTER COLUMN GhiChu         NVARCHAR(150) NULL;

-- 3.13. PhieuDieuChinhTon & ChiTietDieuChinhTon
ALTER TABLE dbo.PhieuDieuChinhTon ALTER COLUMN SoPhieu       VARCHAR(18)   NOT NULL;
ALTER TABLE dbo.PhieuDieuChinhTon ALTER COLUMN LoaiDieuChinh VARCHAR(16)   NOT NULL;
ALTER TABLE dbo.PhieuDieuChinhTon ALTER COLUMN LyDo          NVARCHAR(150) NOT NULL;
ALTER TABLE dbo.PhieuDieuChinhTon ALTER COLUMN TongThietHai  DECIMAL(12,0) NOT NULL;

ALTER TABLE dbo.ChiTietDieuChinhTon ALTER COLUMN SoLuongBienDong DECIMAL(8,3)  NOT NULL;
ALTER TABLE dbo.ChiTietDieuChinhTon ALTER COLUMN DonGiaVon       DECIMAL(9,0)  NOT NULL;
ALTER TABLE dbo.ChiTietDieuChinhTon ALTER COLUMN GiaTriThietHai  DECIMAL(12,0) NOT NULL;

-- 3.14. PhieuThu & PhieuChi
ALTER TABLE dbo.PhieuThu ALTER COLUMN SoPhieuThu VARCHAR(18)   NOT NULL;
ALTER TABLE dbo.PhieuThu ALTER COLUMN SoTien     DECIMAL(12,0) NOT NULL;
ALTER TABLE dbo.PhieuThu ALTER COLUMN HinhThucTT VARCHAR(10)   NOT NULL;
ALTER TABLE dbo.PhieuThu ALTER COLUMN GhiChu     NVARCHAR(150) NULL;
ALTER TABLE dbo.PhieuThu ALTER COLUMN LyDoHuy    NVARCHAR(150) NULL;

ALTER TABLE dbo.PhieuChi ALTER COLUMN SoPhieuChi VARCHAR(18)   NOT NULL;
ALTER TABLE dbo.PhieuChi ALTER COLUMN SoTien     DECIMAL(12,0) NOT NULL;
ALTER TABLE dbo.PhieuChi ALTER COLUMN HinhThucTT VARCHAR(12)   NOT NULL;
ALTER TABLE dbo.PhieuChi ALTER COLUMN GhiChu     NVARCHAR(150) NULL;
ALTER TABLE dbo.PhieuChi ALTER COLUMN LyDoHuy    NVARCHAR(150) NULL;

-- 3.15. TheKho & SoCongNo
ALTER TABLE dbo.TheKho ALTER COLUMN LoaiGiaoDich    VARCHAR(16)   NOT NULL;
ALTER TABLE dbo.TheKho ALTER COLUMN SoChungTu       VARCHAR(18)   NOT NULL;
ALTER TABLE dbo.TheKho ALTER COLUMN TonTruoc        DECIMAL(8,3)  NOT NULL;
ALTER TABLE dbo.TheKho ALTER COLUMN SoLuongBienDong DECIMAL(8,3)  NOT NULL;
ALTER TABLE dbo.TheKho ALTER COLUMN TonSau          DECIMAL(8,3)  NOT NULL;
ALTER TABLE dbo.TheKho ALTER COLUMN GiaVonTruoc     DECIMAL(9,0)  NOT NULL;
ALTER TABLE dbo.TheKho ALTER COLUMN GiaVonSau       DECIMAL(9,0)  NOT NULL;
ALTER TABLE dbo.TheKho ALTER COLUMN GhiChu          NVARCHAR(150) NULL;

ALTER TABLE dbo.SoCongNo ALTER COLUMN LoaiGiaoDich VARCHAR(16)   NOT NULL;
ALTER TABLE dbo.SoCongNo ALTER COLUMN SoChungTu    VARCHAR(18)   NOT NULL;
ALTER TABLE dbo.SoCongNo ALTER COLUMN DuNoTruoc    DECIMAL(12,0) NOT NULL;
ALTER TABLE dbo.SoCongNo ALTER COLUMN PhatSinhTang DECIMAL(12,0) NOT NULL;
ALTER TABLE dbo.SoCongNo ALTER COLUMN PhatSinhGiam DECIMAL(12,0) NOT NULL;
ALTER TABLE dbo.SoCongNo ALTER COLUMN DuNoSau      DECIMAL(12,0) NOT NULL;
ALTER TABLE dbo.SoCongNo ALTER COLUMN GhiChu       NVARCHAR(150) NULL;

-- 3.16. NhatKyHeThong
ALTER TABLE dbo.NhatKyHeThong ALTER COLUMN TenDangNhap        VARCHAR(25)   NULL;
ALTER TABLE dbo.NhatKyHeThong ALTER COLUMN HoTenNguoiThucHien NVARCHAR(40)  NULL;
ALTER TABLE dbo.NhatKyHeThong ALTER COLUMN PhanHe             VARCHAR(12)   NOT NULL;
ALTER TABLE dbo.NhatKyHeThong ALTER COLUMN HanhDong           VARCHAR(30)   NOT NULL;
ALTER TABLE dbo.NhatKyHeThong ALTER COLUMN DoiTuong           NVARCHAR(50)  NULL;
ALTER TABLE dbo.NhatKyHeThong ALTER COLUMN MoTa               NVARCHAR(200) NOT NULL;
ALTER TABLE dbo.NhatKyHeThong ALTER COLUMN MucDo              VARCHAR(10)   NOT NULL;
GO

-- 4. Khôi phục PK_BoDemChungTu & 5 cột tính toán PERSISTED
ALTER TABLE dbo.BoDemChungTu
    ADD CONSTRAINT PK_BoDemChungTu PRIMARY KEY (LoaiChungTu, Ngay);

ALTER TABLE dbo.PhieuThuMua
    ADD ConNo AS (TongTien - DaThanhToan) PERSISTED;

ALTER TABLE dbo.ChiTietThuMua
    ADD ThanhTien AS (CAST(ROUND(SoLuong * DonGiaNhap, 0) AS DECIMAL(12,0))) PERSISTED;

ALTER TABLE dbo.HoaDon
    ADD ConNo AS (CASE WHEN TrangThai = 3 THEN (TongTien - DaThanhToan) ELSE CAST(0 AS DECIMAL(12,0)) END) PERSISTED;

ALTER TABLE dbo.ChiTietHoaDon
    ADD SoLuongHoan AS (SoLuongXuat - SoLuongThucNhan) PERSISTED,
        ThanhTienThucTe AS (
            CAST(ROUND(SoLuongThucNhan * DonGiaBan, 0) AS DECIMAL(12,0))
            - CAST(ROUND(CAST(ROUND(SoLuongThucNhan * DonGiaBan, 0) AS DECIMAL(12,0)) * PhanTramGiamGia / 100.0, 0) AS DECIMAL(12,0))
        ) PERSISTED;
GO

-- 5. Khôi phục toàn bộ UNIQUE, CHECK & Filtered Unique Index từ 01_tables.sql
ALTER TABLE dbo.NguoiDung
    ADD CONSTRAINT UQ_NguoiDung_TenDangNhap UNIQUE (TenDangNhap),
        CONSTRAINT CK_ND_VaiTro CHECK (VaiTro IN ('ChuSoHuu', 'NhanVien'));

ALTER TABLE dbo.KhoBe
    ADD CONSTRAINT UQ_KhoBe_TenBe UNIQUE (TenBe);

ALTER TABLE dbo.NhomHang
    ADD CONSTRAINT UQ_NhomHang_TenNhom UNIQUE (TenNhom),
        CONSTRAINT CK_NhomHang_NguongSi CHECK (NguongKgGiaSi > 0),
        CONSTRAINT CK_NhomHang_GiamGia CHECK (PhanTramGiamGia >= 0 AND PhanTramGiamGia <= 100);

ALTER TABLE dbo.MatHang
    ADD CONSTRAINT UQ_MatHang_MaSKU UNIQUE (MaSKU),
        CONSTRAINT CK_MH_Ton CHECK (SoLuongTon >= 0),
        CONSTRAINT CK_MH_Nguong CHECK (NguongTonToiThieu >= 0),
        CONSTRAINT CK_MH_GiaMua CHECK (GiaThuMua >= 0),
        CONSTRAINT CK_MH_GiaSi CHECK (GiaBanSi >= 0),
        CONSTRAINT CK_MH_GiaLe CHECK (GiaBanLe >= 0),
        CONSTRAINT CK_MH_GiaVon CHECK (GiaVonBinhQuan >= 0);

ALTER TABLE dbo.LichSuBangGia
    ADD CONSTRAINT CK_LSBG_GiaMua CHECK (GiaThuMua >= 0),
        CONSTRAINT CK_LSBG_GiaSi CHECK (GiaBanSi >= 0),
        CONSTRAINT CK_LSBG_GiaLe CHECK (GiaBanLe >= 0);

ALTER TABLE dbo.NhaCungCap
    ADD CONSTRAINT CK_NCC_Loai CHECK (LoaiNCC IN ('ThuongLai', 'HoNuoi')),
        CONSTRAINT CK_NCC_DuNo CHECK (DuNoPhaiTra >= 0);

ALTER TABLE dbo.KhachHang
    ADD CONSTRAINT CK_KH_Loai CHECK (LoaiKhachHang IN ('DaiLy', 'NhaHang', 'KhachLe')),
        CONSTRAINT CK_KH_DuNo CHECK (DuNoPhaiThu >= 0),
        CONSTRAINT CK_KH_KhachLe_KhongNo CHECK (NOT (LoaiKhachHang = 'KhachLe' AND DuNoPhaiThu > 0)),
        CONSTRAINT CK_KH_MacDinh_HopLe CHECK (LaMacDinh = 0 OR (LoaiKhachHang = 'KhachLe' AND TrangThai = 1));

CREATE UNIQUE NONCLUSTERED INDEX UX_KhachHang_LaMacDinh
    ON dbo.KhachHang(LaMacDinh) WHERE LaMacDinh = 1;

CREATE UNIQUE NONCLUSTERED INDEX UX_KhachHang_SoDienThoai
    ON dbo.KhachHang(SoDienThoai) WHERE SoDienThoai IS NOT NULL AND SoDienThoai <> '';

ALTER TABLE dbo.BoDemChungTu
    ADD CONSTRAINT CK_BD_Loai CHECK (LoaiChungTu IN ('PTM', 'HD', 'PT', 'PC', 'DCT')),
        CONSTRAINT CK_BD_So CHECK (SoHienTai >= 1);

ALTER TABLE dbo.PhieuThuMua
    ADD CONSTRAINT UQ_PTM_SoPhieu UNIQUE (SoPhieu),
        CONSTRAINT CK_PTM_Tong CHECK (TongTien > 0),
        CONSTRAINT CK_PTM_DaTT CHECK (DaThanhToan >= 0),
        CONSTRAINT CK_PTM_HTTT CHECK (HinhThucTT IN ('TienMat', 'ChuyenKhoan', 'GhiNo')),
        CONSTRAINT CK_PTM_TT CHECK (TrangThai IN (1, 2)),
        CONSTRAINT CK_PTM_ThanhToan CHECK (DaThanhToan <= TongTien),
        CONSTRAINT CK_PTM_HTTT_DongBo CHECK (
            (HinhThucTT = 'GhiNo' AND DaThanhToan = 0)
            OR (HinhThucTT IN ('TienMat', 'ChuyenKhoan') AND DaThanhToan > 0)
        );

ALTER TABLE dbo.ChiTietThuMua
    ADD CONSTRAINT UQ_CTTM_Phieu_MH UNIQUE (MaPTM, MaMH),
        CONSTRAINT CK_CTTM_SL CHECK (SoLuong > 0),
        CONSTRAINT CK_CTTM_Gia CHECK (DonGiaNhap > 0);

ALTER TABLE dbo.HoaDon
    ADD CONSTRAINT UQ_HD_SoHoaDon UNIQUE (SoHoaDon),
        CONSTRAINT CK_HD_LoaiDon CHECK (LoaiDon IN ('BanSi', 'BanLe')),
        CONSTRAINT CK_HD_TongTien CHECK (TongTien >= 0),
        CONSTRAINT CK_HD_TamThu CHECK (TienTamThu >= 0),
        CONSTRAINT CK_HD_DaTT CHECK (DaThanhToan >= 0),
        CONSTRAINT CK_HD_HTTT CHECK (HinhThucTT IS NULL OR HinhThucTT IN ('TienMat', 'VietQR', 'GhiNo')),
        CONSTRAINT CK_HD_TT CHECK (TrangThai IN (1, 2, 3, 4)),
        CONSTRAINT CK_HD_ThanhToan CHECK (DaThanhToan <= TongTien AND TienTamThu <= TongTien),
        CONSTRAINT CK_HD_ChuaChot_TT CHECK (TrangThai NOT IN (1, 2) OR DaThanhToan = 0),
        CONSTRAINT CK_HD_HTTT_DongBo CHECK (
            TrangThai <> 3
            OR (TongTien = 0 AND DaThanhToan = 0 AND HinhThucTT IS NULL)
            OR (TongTien > 0 AND DaThanhToan = 0 AND ISNULL(HinhThucTT, '') = 'GhiNo')
            OR (TongTien > 0 AND DaThanhToan > 0 AND ISNULL(HinhThucTT, '') IN ('TienMat', 'VietQR'))
        );

ALTER TABLE dbo.ChiTietHoaDon
    ADD CONSTRAINT UQ_CTHD_HD_MH UNIQUE (MaHD, MaMH),
        CONSTRAINT CK_CTHD_SLXuat CHECK (SoLuongXuat > 0),
        CONSTRAINT CK_CTHD_SLNhan CHECK (SoLuongThucNhan >= 0),
        CONSTRAINT CK_CTHD_GiaBan CHECK (DonGiaBan > 0),
        CONSTRAINT CK_CTHD_LoaiGia CHECK (LoaiGiaApDung IN ('GiaSi', 'GiaLe')),
        CONSTRAINT CK_CTHD_GiamGia CHECK (PhanTramGiamGia >= 0 AND PhanTramGiamGia <= 100),
        CONSTRAINT CK_CTHD_GiaVon CHECK (GiaVonLucBan >= 0),
        CONSTRAINT CK_CTHD_ThucNhan CHECK (SoLuongThucNhan <= SoLuongXuat);

ALTER TABLE dbo.XuLyHangHoan
    ADD CONSTRAINT CK_XLHH_SL CHECK (SoLuong > 0),
        CONSTRAINT CK_XLHH_Huong CHECK (HuongXuLy IN (1, 2, 3)),
        CONSTRAINT CK_XLHH_ThietHai CHECK (GiaTriThietHai >= 0),
        CONSTRAINT CK_XLHH_MaDich CHECK (
            (HuongXuLy = 2 AND MaMHDich IS NOT NULL)
            OR (HuongXuLy IN (1, 3) AND MaMHDich IS NULL)
        );

ALTER TABLE dbo.LichSuNghiemThu
    ADD CONSTRAINT CK_LSNT_Lan CHECK (LanThu >= 1),
        CONSTRAINT CK_LSNT_HD CHECK (HanhDong IN ('NGHIEM_THU', 'DUYET_HOAN', 'TU_CHOI')),
        CONSTRAINT CK_LSNT_KgNhan CHECK (TongKgThucNhan >= 0),
        CONSTRAINT CK_LSNT_KgHoan CHECK (TongKgHoan >= 0),
        CONSTRAINT CK_LSNT_Tien CHECK (TienTamThu >= 0);

ALTER TABLE dbo.PhieuDieuChinhTon
    ADD CONSTRAINT UQ_PDCT_SoPhieu UNIQUE (SoPhieu),
        CONSTRAINT CK_PDCT_Loai CHECK (LoaiDieuChinh IN ('TonDauKy', 'KiemKe', 'ChuyenMaThanhLy')),
        CONSTRAINT CK_PDCT_ThietHai CHECK (TongThietHai >= 0);

ALTER TABLE dbo.ChiTietDieuChinhTon
    ADD CONSTRAINT CK_CTDCT_SL CHECK (SoLuongBienDong <> 0),
        CONSTRAINT CK_CTDCT_GiaVon CHECK (DonGiaVon >= 0),
        CONSTRAINT CK_CTDCT_TH CHECK (GiaTriThietHai >= 0);

ALTER TABLE dbo.PhieuThu
    ADD CONSTRAINT UQ_PT_SoPhieu UNIQUE (SoPhieuThu),
        CONSTRAINT CK_PT_SoTien CHECK (SoTien > 0),
        CONSTRAINT CK_PT_HTTT CHECK (HinhThucTT IN ('TienMat', 'VietQR')),
        CONSTRAINT CK_PT_TT CHECK (TrangThai IN (1, 2));

ALTER TABLE dbo.PhieuChi
    ADD CONSTRAINT UQ_PC_SoPhieu UNIQUE (SoPhieuChi),
        CONSTRAINT CK_PC_SoTien CHECK (SoTien > 0),
        CONSTRAINT CK_PC_HTTT CHECK (HinhThucTT IN ('TienMat', 'ChuyenKhoan')),
        CONSTRAINT CK_PC_TT CHECK (TrangThai IN (1, 2));

ALTER TABLE dbo.TheKho
    ADD CONSTRAINT CK_TK_LoaiGD CHECK (LoaiGiaoDich IN (
            'NHAP_MUA', 'HUY_NHAP_MUA', 'XUAT_BAN', 'HOAN_NHAP_GOC', 'HOAN_CHUYEN_MA',
            'HUY_BAN', 'TON_DAU_KY', 'KIEM_KE', 'CHUYEN_MA_XUAT', 'CHUYEN_MA_NHAP'
        )),
        CONSTRAINT CK_TK_TonTruoc CHECK (TonTruoc >= 0),
        CONSTRAINT CK_TK_TonSau CHECK (TonSau >= 0),
        CONSTRAINT CK_TK_GV_Truoc CHECK (GiaVonTruoc >= 0),
        CONSTRAINT CK_TK_GV_Sau CHECK (GiaVonSau >= 0),
        CONSTRAINT CK_TK_CanDoi CHECK (TonTruoc + SoLuongBienDong = TonSau);

ALTER TABLE dbo.SoCongNo
    ADD CONSTRAINT CK_SCN_LoaiGD CHECK (LoaiGiaoDich IN (
            'HOA_DON', 'PHIEU_THU', 'HUY_HOA_DON', 'HUY_PHIEU_THU',
            'PHIEU_THU_MUA', 'PHIEU_CHI', 'HUY_PTM', 'HUY_PHIEU_CHI'
        )),
        CONSTRAINT CK_SCN_DuNoTruoc CHECK (DuNoTruoc >= 0),
        CONSTRAINT CK_SCN_Tang CHECK (PhatSinhTang >= 0),
        CONSTRAINT CK_SCN_Giam CHECK (PhatSinhGiam >= 0),
        CONSTRAINT CK_SCN_DuNoSau CHECK (DuNoSau >= 0),
        CONSTRAINT CK_SCN_DoiTuong CHECK (
            (MaKH IS NOT NULL AND MaNCC IS NULL)
            OR (MaKH IS NULL AND MaNCC IS NOT NULL)
        ),
        CONSTRAINT CK_SCN_CanDoi CHECK (DuNoTruoc + PhatSinhTang - PhatSinhGiam = DuNoSau);

ALTER TABLE dbo.NhatKyHeThong
    ADD CONSTRAINT CK_NKHT_MucDo CHECK (MucDo IN ('INFO', 'WARN', 'CRITICAL'));

PRINT N'Migration 10 hoàn tất: đã siết chặt kiểu dữ liệu 21 bảng khớp 100% ERD.';
GO
