IF DB_ID(N'QuanLyThuyHaiSan') IS NULL
BEGIN
    CREATE DATABASE QuanLyThuyHaiSan COLLATE Vietnamese_100_CI_AI;
END
GO
USE QuanLyThuyHaiSan;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================================
   NHÓM 1: QUẢN TRỊ HỆ THỐNG, DANH MỤC & BỘ ĐẾM CHỨNG TỪ (08 BẢNG)
============================================================================ */

CREATE TABLE dbo.NguoiDung (
    MaND              INT IDENTITY(1,1) CONSTRAINT PK_NguoiDung PRIMARY KEY,
    TenDangNhap       VARCHAR(50)   NOT NULL CONSTRAINT UQ_NguoiDung_TenDangNhap UNIQUE,
    MatKhauHash       VARCHAR(255)  NOT NULL,
    HoTen             NVARCHAR(100) NOT NULL,
    SoDienThoai       VARCHAR(15)   NULL,
    VaiTro            VARCHAR(20)   NOT NULL CONSTRAINT CK_ND_VaiTro CHECK (VaiTro IN ('ChuSoHuu', 'NhanVien')),
    SoLanDangNhapSai  TINYINT       NOT NULL CONSTRAINT DF_ND_SaiMK  DEFAULT 0,
    KhoaDenLuc        DATETIME2(0)  NULL,
    BatBuocDoiMatKhau BIT           NOT NULL CONSTRAINT DF_ND_DoiMK  DEFAULT 0,
    TrangThai         BIT           NOT NULL CONSTRAINT DF_ND_TT     DEFAULT 1,
    NgayTao           DATETIME2(0)  NOT NULL CONSTRAINT DF_ND_Ngay   DEFAULT SYSDATETIME()
);

CREATE TABLE dbo.KhoBe (
    MaBe      INT IDENTITY(1,1) CONSTRAINT PK_KhoBe PRIMARY KEY,
    TenBe     NVARCHAR(100) NOT NULL CONSTRAINT UQ_KhoBe_TenBe UNIQUE,
    MoTa      NVARCHAR(255) NULL,
    TrangThai BIT           NOT NULL CONSTRAINT DF_KhoBe_TT DEFAULT 1
);

CREATE TABLE dbo.NhomHang (
    MaNhom        INT IDENTITY(1,1) CONSTRAINT PK_NhomHang PRIMARY KEY,
    TenNhom       NVARCHAR(100) NOT NULL CONSTRAINT UQ_NhomHang_TenNhom UNIQUE,
    NguongKgGiaSi DECIMAL(10,3) NULL CONSTRAINT CK_NhomHang_NguongSi CHECK (NguongKgGiaSi > 0),
    MoTa          NVARCHAR(255) NULL,
    TrangThai     BIT           NOT NULL CONSTRAINT DF_NhomHang_TT DEFAULT 1
);

CREATE TABLE dbo.MatHang (
    MaMH              INT IDENTITY(1,1) CONSTRAINT PK_MatHang PRIMARY KEY,
    MaSKU             VARCHAR(30)   NOT NULL CONSTRAINT UQ_MatHang_MaSKU UNIQUE,
    TenMH             NVARCHAR(150) NOT NULL,
    MaNhom            INT           NOT NULL CONSTRAINT FK_MH_NhomHang REFERENCES dbo.NhomHang(MaNhom),
    MaBe              INT           NULL     CONSTRAINT FK_MH_KhoBe    REFERENCES dbo.KhoBe(MaBe),
    SoLuongTon        DECIMAL(10,3) NOT NULL CONSTRAINT DF_MH_Ton      DEFAULT 0
                                             CONSTRAINT CK_MH_Ton      CHECK (SoLuongTon >= 0),
    NguongTonToiThieu DECIMAL(10,3) NOT NULL CONSTRAINT DF_MH_Nguong   DEFAULT 0
                                             CONSTRAINT CK_MH_Nguong   CHECK (NguongTonToiThieu >= 0),
    GiaThuMua         DECIMAL(18,0) NOT NULL CONSTRAINT DF_MH_GiaMua   DEFAULT 0
                                             CONSTRAINT CK_MH_GiaMua   CHECK (GiaThuMua >= 0),
    GiaBanSi          DECIMAL(18,0) NOT NULL CONSTRAINT DF_MH_GiaSi    DEFAULT 0
                                             CONSTRAINT CK_MH_GiaSi    CHECK (GiaBanSi >= 0),
    GiaBanLe          DECIMAL(18,0) NOT NULL CONSTRAINT DF_MH_GiaLe    DEFAULT 0
                                             CONSTRAINT CK_MH_GiaLe    CHECK (GiaBanLe >= 0),
    GiaVonBinhQuan    DECIMAL(18,0) NOT NULL CONSTRAINT DF_MH_GiaVon   DEFAULT 0
                                             CONSTRAINT CK_MH_GiaVon   CHECK (GiaVonBinhQuan >= 0),
    TrangThai         BIT           NOT NULL CONSTRAINT DF_MH_TT       DEFAULT 1
);

CREATE TABLE dbo.LichSuBangGia (
    MaLSG        BIGINT IDENTITY(1,1) CONSTRAINT PK_LichSuBangGia PRIMARY KEY,
    MaMH         INT           NOT NULL CONSTRAINT FK_LSBG_MatHang   REFERENCES dbo.MatHang(MaMH),
    GiaThuMua    DECIMAL(18,0) NOT NULL CONSTRAINT CK_LSBG_GiaMua    CHECK (GiaThuMua >= 0),
    GiaBanSi     DECIMAL(18,0) NOT NULL CONSTRAINT CK_LSBG_GiaSi     CHECK (GiaBanSi >= 0),
    GiaBanLe     DECIMAL(18,0) NOT NULL CONSTRAINT CK_LSBG_GiaLe     CHECK (GiaBanLe >= 0),
    NgayApDung   DATETIME2(0)  NOT NULL CONSTRAINT DF_LSBG_Ngay      DEFAULT SYSDATETIME(),
    NguoiCapNhat INT           NOT NULL CONSTRAINT FK_LSBG_NguoiDung REFERENCES dbo.NguoiDung(MaND)
);

CREATE TABLE dbo.NhaCungCap (
    MaNCC       INT IDENTITY(1,1) CONSTRAINT PK_NhaCungCap PRIMARY KEY,
    TenNCC      NVARCHAR(150) NOT NULL,
    LoaiNCC     VARCHAR(20)   NOT NULL CONSTRAINT CK_NCC_Loai CHECK (LoaiNCC IN ('ThuongLai', 'HoNuoi')),
    SoDienThoai VARCHAR(15)   NULL,
    DiaChi      NVARCHAR(255) NULL,
    SoTaiKhoan  VARCHAR(50)   NULL,
    NganHang    NVARCHAR(100) NULL,
    DuNoPhaiTra DECIMAL(18,0) NOT NULL CONSTRAINT DF_NCC_DuNo DEFAULT 0
                                       CONSTRAINT CK_NCC_DuNo CHECK (DuNoPhaiTra >= 0),
    TrangThai   BIT           NOT NULL CONSTRAINT DF_NCC_TT   DEFAULT 1
);

CREATE TABLE dbo.KhachHang (
    MaKH          INT IDENTITY(1,1) CONSTRAINT PK_KhachHang PRIMARY KEY,
    TenKH         NVARCHAR(150) NOT NULL,
    LoaiKhachHang VARCHAR(20)   NOT NULL CONSTRAINT CK_KH_Loai    CHECK (LoaiKhachHang IN ('DaiLy', 'NhaHang', 'KhachLe')),
    SoDienThoai   VARCHAR(15)   NULL,
    DiaChi        NVARCHAR(255) NULL,
    DuNoPhaiThu   DECIMAL(18,0) NOT NULL CONSTRAINT DF_KH_DuNo    DEFAULT 0
                                         CONSTRAINT CK_KH_DuNo    CHECK (DuNoPhaiThu >= 0),
    LaMacDinh     BIT           NOT NULL CONSTRAINT DF_KH_MacDinh DEFAULT 0,
    TrangThai     BIT           NOT NULL CONSTRAINT DF_KH_TT      DEFAULT 1,
    CONSTRAINT CK_KH_KhachLe_KhongNo CHECK (NOT (LoaiKhachHang = 'KhachLe' AND DuNoPhaiThu > 0)),
    CONSTRAINT CK_KH_MacDinh_HopLe   CHECK (LaMacDinh = 0 OR (LoaiKhachHang = 'KhachLe' AND TrangThai = 1))
);

-- Ràng buộc duy nhất có điều kiện trên KhachHang (đặt ngay sau bảng để có hiệu lực trước khi seed)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_KhachHang_LaMacDinh' AND object_id = OBJECT_ID(N'dbo.KhachHang'))
    CREATE UNIQUE NONCLUSTERED INDEX UX_KhachHang_LaMacDinh
        ON dbo.KhachHang(LaMacDinh) WHERE LaMacDinh = 1;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_KhachHang_SoDienThoai' AND object_id = OBJECT_ID(N'dbo.KhachHang'))
    CREATE UNIQUE NONCLUSTERED INDEX UX_KhachHang_SoDienThoai
        ON dbo.KhachHang(SoDienThoai) WHERE SoDienThoai IS NOT NULL AND SoDienThoai <> '';

CREATE TABLE dbo.BoDemChungTu (
    LoaiChungTu VARCHAR(10) NOT NULL CONSTRAINT CK_BD_Loai CHECK (LoaiChungTu IN ('PTM', 'HD', 'PT', 'PC', 'DCT')),
    Ngay        DATE        NOT NULL,
    SoHienTai   INT         NOT NULL CONSTRAINT CK_BD_So   CHECK (SoHienTai >= 1),
    CONSTRAINT PK_BoDemChungTu PRIMARY KEY (LoaiChungTu, Ngay)
);

-- Tài khoản Chủ sở hữu khởi tạo: bắt buộc đặt mật khẩu thực qua ứng dụng ở lần chạy đầu
IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE TenDangNhap = 'admin')
BEGIN
    INSERT INTO dbo.NguoiDung (TenDangNhap, MatKhauHash, HoTen, VaiTro, BatBuocDoiMatKhau)
    VALUES ('admin', 'PLACEHOLDER_MUST_INIT_PASSWORD', N'Quản trị viên', 'ChuSoHuu', 1);
END

-- Bản ghi mặc định duy nhất cho Khách lẻ vãng lai (Null Object Pattern)
IF NOT EXISTS (SELECT 1 FROM dbo.KhachHang WHERE LaMacDinh = 1)
BEGIN
    INSERT INTO dbo.KhachHang (TenKH, LoaiKhachHang, LaMacDinh, TrangThai)
    VALUES (N'Khách lẻ vãng lai', 'KhachLe', 1, 1);
END
GO

/* ============================================================================
   NHÓM 2: NGHIỆP VỤ THU MUA NHẬP KHO (02 BẢNG)
============================================================================ */

CREATE TABLE dbo.PhieuThuMua (
    MaPTM       BIGINT IDENTITY(1,1) CONSTRAINT PK_PhieuThuMua PRIMARY KEY,
    SoPhieu     VARCHAR(30)   NOT NULL CONSTRAINT UQ_PTM_SoPhieu UNIQUE,
    MaNCC       INT           NOT NULL CONSTRAINT FK_PTM_NCC     REFERENCES dbo.NhaCungCap(MaNCC),
    MaNV        INT           NOT NULL CONSTRAINT FK_PTM_NV      REFERENCES dbo.NguoiDung(MaND),
    NgayNhap    DATETIME2(0)  NOT NULL CONSTRAINT DF_PTM_Ngay    DEFAULT SYSDATETIME(),
    TongTien    DECIMAL(18,0) NOT NULL CONSTRAINT CK_PTM_Tong    CHECK (TongTien > 0),
    DaThanhToan DECIMAL(18,0) NOT NULL CONSTRAINT DF_PTM_DaTT    DEFAULT 0
                                       CONSTRAINT CK_PTM_DaTT    CHECK (DaThanhToan >= 0),
    ConNo       AS (TongTien - DaThanhToan) PERSISTED,
    HinhThucTT  VARCHAR(20)   NOT NULL CONSTRAINT CK_PTM_HTTT    CHECK (HinhThucTT IN ('TienMat', 'ChuyenKhoan', 'GhiNo')),
    GhiChu      NVARCHAR(300) NULL,
    TrangThai   TINYINT       NOT NULL CONSTRAINT DF_PTM_TT      DEFAULT 1
                                       CONSTRAINT CK_PTM_TT      CHECK (TrangThai IN (1, 2)),
    NguoiHuy    INT           NULL     CONSTRAINT FK_PTM_Huy     REFERENCES dbo.NguoiDung(MaND),
    NgayHuy     DATETIME2(0)  NULL,
    LyDoHuy     NVARCHAR(300) NULL,
    CONSTRAINT CK_PTM_ThanhToan CHECK (DaThanhToan <= TongTien),
    CONSTRAINT CK_PTM_HTTT_DongBo CHECK (
        (HinhThucTT = 'GhiNo' AND DaThanhToan = 0)
        OR (HinhThucTT IN ('TienMat', 'ChuyenKhoan') AND DaThanhToan > 0)
    ),
    CONSTRAINT CK_PTM_Huy_Audit CHECK (
        (TrangThai = 1 AND NguoiHuy IS NULL AND NgayHuy IS NULL)
        OR (TrangThai = 2 AND NguoiHuy IS NOT NULL AND NgayHuy IS NOT NULL)
    )
);

CREATE TABLE dbo.ChiTietThuMua (
    MaCTTM     BIGINT IDENTITY(1,1) CONSTRAINT PK_ChiTietThuMua PRIMARY KEY,
    MaPTM      BIGINT        NOT NULL CONSTRAINT FK_CTTM_PTM     REFERENCES dbo.PhieuThuMua(MaPTM),
    MaMH       INT           NOT NULL CONSTRAINT FK_CTTM_MatHang REFERENCES dbo.MatHang(MaMH),
    SoLuong    DECIMAL(10,3) NOT NULL CONSTRAINT CK_CTTM_SL      CHECK (SoLuong > 0),
    DonGiaNhap DECIMAL(18,0) NOT NULL CONSTRAINT CK_CTTM_Gia     CHECK (DonGiaNhap > 0),
    ThanhTien  AS (CAST(ROUND(SoLuong * DonGiaNhap, 0) AS DECIMAL(18,0))) PERSISTED,
    CONSTRAINT UQ_CTTM_Phieu_MH UNIQUE (MaPTM, MaMH)
);
GO

/* ============================================================================
   NHÓM 3: NGHIỆP VỤ BÁN HÀNG & NGHIỆM THU GIAO HÀNG (04 BẢNG)
============================================================================ */

CREATE TABLE dbo.HoaDon (
    MaHD           BIGINT IDENTITY(1,1) CONSTRAINT PK_HoaDon PRIMARY KEY,
    SoHoaDon       VARCHAR(30)   NOT NULL CONSTRAINT UQ_HD_SoHoaDon  UNIQUE,
    MaKH           INT           NOT NULL CONSTRAINT FK_HD_KhachHang REFERENCES dbo.KhachHang(MaKH),
    MaNV           INT           NOT NULL CONSTRAINT FK_HD_NhanVien  REFERENCES dbo.NguoiDung(MaND),
    LoaiDon        VARCHAR(10)   NOT NULL CONSTRAINT CK_HD_LoaiDon   CHECK (LoaiDon IN ('BanSi', 'BanLe')),
    NguoiGiaoHang  NVARCHAR(100) NULL, -- Ghi nhận người cầm hàng đi giao cho đơn sỉ
    NgayLap        DATETIME2(0)  NOT NULL CONSTRAINT DF_HD_NgayLap   DEFAULT SYSDATETIME(),
    TongTien       DECIMAL(18,0) NOT NULL CONSTRAINT DF_HD_TongTien  DEFAULT 0 CHECK (TongTien >= 0),
    TienTamThu     DECIMAL(18,0) NOT NULL CONSTRAINT DF_HD_TamThu    DEFAULT 0 CHECK (TienTamThu >= 0),
    DaThanhToan    DECIMAL(18,0) NOT NULL CONSTRAINT DF_HD_DaTT      DEFAULT 0 CHECK (DaThanhToan >= 0),
    ConNo          AS (CASE WHEN TrangThai = 3 THEN (TongTien - DaThanhToan) ELSE CAST(0 AS DECIMAL(18,0)) END) PERSISTED,
    HinhThucTT     VARCHAR(20)   NULL     CONSTRAINT CK_HD_HTTT      CHECK (HinhThucTT IS NULL OR HinhThucTT IN ('TienMat', 'VietQR', 'GhiNo')),
    MaVietQR       VARCHAR(200) NULL,
    GhiChu         NVARCHAR(300) NULL,
    -- 1: Đang giao (sỉ), 2: Chờ duyệt hoàn hàng, 3: Hoàn tất, 4: Đã hủy
    TrangThai      TINYINT       NOT NULL CONSTRAINT DF_HD_TT        DEFAULT 3
                                          CONSTRAINT CK_HD_TT        CHECK (TrangThai IN (1, 2, 3, 4)),
    NguoiNghiemThu INT           NULL     CONSTRAINT FK_HD_NghiemThu REFERENCES dbo.NguoiDung(MaND),
    NguoiDuyet     INT           NULL     CONSTRAINT FK_HD_NguoiDuyet REFERENCES dbo.NguoiDung(MaND),
    NgayDuyet      DATETIME2(0)  NULL,
    LyDoTuChoi     NVARCHAR(300) NULL,
    NgayHoanTat    DATETIME2(0)  NULL,
    NguoiHuy       INT           NULL     CONSTRAINT FK_HD_NguoiHuy  REFERENCES dbo.NguoiDung(MaND),
    NgayHuy        DATETIME2(0)  NULL,
    LyDoHuy        NVARCHAR(300) NULL,
    CONSTRAINT CK_HD_ThanhToan    CHECK (DaThanhToan <= TongTien AND TienTamThu <= TongTien),
    CONSTRAINT CK_HD_ChuaChot_TT  CHECK (TrangThai NOT IN (1, 2) OR DaThanhToan = 0),
    -- ĐÃ VÁ LỖI V2: Không chặn hủy ở trạng thái 2->4 và xử lý an toàn NULL bằng ISNULL
    CONSTRAINT CK_HD_HTTT_DongBo  CHECK (
        TrangThai <> 3
        OR (TongTien = 0 AND DaThanhToan = 0 AND HinhThucTT IS NULL)
        OR (TongTien > 0 AND DaThanhToan = 0 AND ISNULL(HinhThucTT, '') = 'GhiNo')
        OR (TongTien > 0 AND DaThanhToan > 0 AND ISNULL(HinhThucTT, '') IN ('TienMat', 'VietQR'))
    ),
    CONSTRAINT CK_HD_Huy_Audit CHECK (
        (TrangThai <> 4 AND NguoiHuy IS NULL AND NgayHuy IS NULL)
        OR (TrangThai = 4 AND NguoiHuy IS NOT NULL AND NgayHuy IS NOT NULL)
    )
);

CREATE TABLE dbo.ChiTietHoaDon (
    MaCTHD          BIGINT IDENTITY(1,1) CONSTRAINT PK_ChiTietHoaDon PRIMARY KEY,
    MaHD            BIGINT        NOT NULL CONSTRAINT FK_CTHD_HoaDon  REFERENCES dbo.HoaDon(MaHD),
    MaMH            INT           NOT NULL CONSTRAINT FK_CTHD_MatHang REFERENCES dbo.MatHang(MaMH),
    SoLuongXuat     DECIMAL(10,3) NOT NULL CONSTRAINT CK_CTHD_SLXuat  CHECK (SoLuongXuat > 0),
    SoLuongThucNhan DECIMAL(10,3) NOT NULL CONSTRAINT CK_CTHD_SLNhan  CHECK (SoLuongThucNhan >= 0),
    SoLuongHoan     AS (SoLuongXuat - SoLuongThucNhan) PERSISTED,
    DonGiaBan       DECIMAL(18,0) NOT NULL CONSTRAINT CK_CTHD_GiaBan  CHECK (DonGiaBan > 0),
    -- Khóa cứng theo bảng giá niêm yết (GiaSi hoặc GiaLe), bỏ hẳn giá thỏa thuận
    LoaiGiaApDung   VARCHAR(10)   NOT NULL CONSTRAINT CK_CTHD_LoaiGia CHECK (LoaiGiaApDung IN ('GiaSi', 'GiaLe')),
    GiaVonLucBan    DECIMAL(18,0) NOT NULL CONSTRAINT CK_CTHD_GiaVon  CHECK (GiaVonLucBan >= 0),
    ThanhTienThucTe AS (CAST(ROUND(SoLuongThucNhan * DonGiaBan, 0) AS DECIMAL(18,0))) PERSISTED,
    CONSTRAINT UQ_CTHD_HD_MH    UNIQUE (MaHD, MaMH),
    CONSTRAINT CK_CTHD_ThucNhan CHECK (SoLuongThucNhan <= SoLuongXuat)
);

CREATE TABLE dbo.XuLyHangHoan (
    MaXLHH         BIGINT IDENTITY(1,1) CONSTRAINT PK_XuLyHangHoan PRIMARY KEY,
    MaCTHD         BIGINT        NOT NULL CONSTRAINT FK_XLHH_CTHD      REFERENCES dbo.ChiTietHoaDon(MaCTHD),
    SoLuong        DECIMAL(10,3) NOT NULL CONSTRAINT CK_XLHH_SL        CHECK (SoLuong > 0),
    -- 1: Nhập lại mã gốc, 2: Chuyển mã thanh lý, 3: Hủy bỏ (chết hỏng)
    HuongXuLy      TINYINT       NOT NULL CONSTRAINT CK_XLHH_Huong     CHECK (HuongXuLy IN (1, 2, 3)),
    MaMHDich       INT           NULL     CONSTRAINT FK_XLHH_MaMHDich  REFERENCES dbo.MatHang(MaMH),
    GiaTriThietHai DECIMAL(18,0) NOT NULL CONSTRAINT DF_XLHH_ThietHai  DEFAULT 0 CHECK (GiaTriThietHai >= 0),
    GhiChu         NVARCHAR(300) NULL,
    NguoiXuLy      INT           NOT NULL CONSTRAINT FK_XLHH_NguoiXL   REFERENCES dbo.NguoiDung(MaND),
    NgayXuLy       DATETIME2(0)  NOT NULL CONSTRAINT DF_XLHH_NgayXL    DEFAULT SYSDATETIME(),
    CONSTRAINT CK_XLHH_MaDich CHECK (
        (HuongXuLy = 2 AND MaMHDich IS NOT NULL)
        OR (HuongXuLy IN (1, 3) AND MaMHDich IS NULL)
    )
);

-- Bảng mới V3: Nhật ký các lần nghiệm thu / duyệt / từ chối (Append-only, chống mất dấu khi từ chối)
CREATE TABLE dbo.LichSuNghiemThu (
    MaLSNT         BIGINT IDENTITY(1,1) CONSTRAINT PK_LichSuNghiemThu PRIMARY KEY,
    MaHD           BIGINT        NOT NULL CONSTRAINT FK_LSNT_HoaDon REFERENCES dbo.HoaDon(MaHD),
    LanThu         INT           NOT NULL CONSTRAINT CK_LSNT_Lan    CHECK (LanThu >= 1),
    HanhDong       VARCHAR(20)   NOT NULL CONSTRAINT CK_LSNT_HD     CHECK (HanhDong IN ('NGHIEM_THU', 'DUYET_HOAN', 'TU_CHOI')),
    NguoiThucHien  INT           NOT NULL CONSTRAINT FK_LSNT_ND     REFERENCES dbo.NguoiDung(MaND),
    ThoiGian       DATETIME2(0)  NOT NULL CONSTRAINT DF_LSNT_TG     DEFAULT SYSDATETIME(),
    TongKgThucNhan DECIMAL(10,3) NOT NULL CHECK (TongKgThucNhan >= 0),
    TongKgHoan     DECIMAL(10,3) NOT NULL CHECK (TongKgHoan >= 0),
    TienTamThu     DECIMAL(18,0) NOT NULL CONSTRAINT DF_LSNT_Tien   DEFAULT 0 CHECK (TienTamThu >= 0),
    GhiChu         NVARCHAR(300) NULL
);
GO

/* ============================================================================
   NHÓM 4: ĐIỀU CHỈNH TỒN KHO & CHUYỂN MÃ THANH LÝ TẠI BỂ (02 BẢNG)
============================================================================ */

CREATE TABLE dbo.PhieuDieuChinhTon (
    MaPDCT        BIGINT IDENTITY(1,1) CONSTRAINT PK_PhieuDieuChinhTon PRIMARY KEY,
    SoPhieu       VARCHAR(30)   NOT NULL CONSTRAINT UQ_PDCT_SoPhieu  UNIQUE,
    LoaiDieuChinh VARCHAR(20)   NOT NULL CONSTRAINT CK_PDCT_Loai     CHECK (LoaiDieuChinh IN ('TonDauKy', 'KiemKe', 'ChuyenMaThanhLy')),
    NgayLap       DATETIME2(0)  NOT NULL CONSTRAINT DF_PDCT_Ngay     DEFAULT SYSDATETIME(),
    NguoiThucHien INT           NOT NULL CONSTRAINT FK_PDCT_ND       REFERENCES dbo.NguoiDung(MaND),
    LyDo          NVARCHAR(300) NOT NULL,
    TongThietHai  DECIMAL(18,0) NOT NULL CONSTRAINT DF_PDCT_ThietHai DEFAULT 0 CHECK (TongThietHai >= 0)
);

CREATE TABLE dbo.ChiTietDieuChinhTon (
    MaCTDCT         BIGINT IDENTITY(1,1) CONSTRAINT PK_ChiTietDieuChinhTon PRIMARY KEY,
    MaPDCT          BIGINT        NOT NULL CONSTRAINT FK_CTDCT_PDCT   REFERENCES dbo.PhieuDieuChinhTon(MaPDCT),
    MaMH            INT           NOT NULL CONSTRAINT FK_CTDCT_MH     REFERENCES dbo.MatHang(MaMH),
    MaMHDich        INT           NULL     CONSTRAINT FK_CTDCT_MHDich REFERENCES dbo.MatHang(MaMH),
    SoLuongBienDong DECIMAL(10,3) NOT NULL CONSTRAINT CK_CTDCT_SL     CHECK (SoLuongBienDong <> 0),
    DonGiaVon       DECIMAL(18,0) NOT NULL CONSTRAINT CK_CTDCT_GiaVon CHECK (DonGiaVon >= 0),
    GiaTriThietHai  DECIMAL(18,0) NOT NULL CONSTRAINT DF_CTDCT_TH     DEFAULT 0 CHECK (GiaTriThietHai >= 0)
);
GO

/* ============================================================================
   NHÓM 5: DÒNG TIỀN TẬP TRUNG & 02 SỔ CÁI BẤT BIẾN (04 BẢNG)
============================================================================ */

CREATE TABLE dbo.PhieuThu (
    MaPT              BIGINT IDENTITY(1,1) CONSTRAINT PK_PhieuThu PRIMARY KEY,
    SoPhieuThu        VARCHAR(30)   NOT NULL CONSTRAINT UQ_PT_SoPhieu   UNIQUE,
    MaKH              INT           NOT NULL CONSTRAINT FK_PT_KhachHang REFERENCES dbo.KhachHang(MaKH),
    MaHD              BIGINT        NULL     CONSTRAINT FK_PT_HoaDon    REFERENCES dbo.HoaDon(MaHD),
    MaNV              INT           NOT NULL CONSTRAINT FK_PT_NhanVien  REFERENCES dbo.NguoiDung(MaND),
    NgayThu           DATETIME2(0)  NOT NULL CONSTRAINT DF_PT_NgayThu   DEFAULT SYSDATETIME(),
    SoTien            DECIMAL(18,0) NOT NULL CONSTRAINT CK_PT_SoTien    CHECK (SoTien > 0),
    HinhThucTT        VARCHAR(20)   NOT NULL CONSTRAINT CK_PT_HTTT      CHECK (HinhThucTT IN ('TienMat', 'VietQR')),
    DaXacNhanSaoKe    BIT           NOT NULL CONSTRAINT DF_PT_SaoKe     DEFAULT 0,
    NguoiXacNhanSaoKe INT           NULL     CONSTRAINT FK_PT_NDSaoKe   REFERENCES dbo.NguoiDung(MaND),
    NgayXacNhanSaoKe  DATETIME2(0)  NULL,
    GhiChu            NVARCHAR(300) NULL,
    TrangThai         TINYINT       NOT NULL CONSTRAINT DF_PT_TT        DEFAULT 1
                                             CONSTRAINT CK_PT_TT        CHECK (TrangThai IN (1, 2)),
    NguoiHuy          INT           NULL     CONSTRAINT FK_PT_NguoiHuy  REFERENCES dbo.NguoiDung(MaND),
    NgayHuy           DATETIME2(0)  NULL,
    LyDoHuy           NVARCHAR(300) NULL,
    CONSTRAINT CK_PT_SaoKe_Audit CHECK (
        (DaXacNhanSaoKe = 0 AND NguoiXacNhanSaoKe IS NULL AND NgayXacNhanSaoKe IS NULL)
        OR (DaXacNhanSaoKe = 1 AND HinhThucTT = 'VietQR' AND NguoiXacNhanSaoKe IS NOT NULL AND NgayXacNhanSaoKe IS NOT NULL)
    ),
    CONSTRAINT CK_PT_Huy_Audit CHECK (
        (TrangThai = 1 AND NguoiHuy IS NULL AND NgayHuy IS NULL)
        OR (TrangThai = 2 AND NguoiHuy IS NOT NULL AND NgayHuy IS NOT NULL)
    )
);

CREATE TABLE dbo.PhieuChi (
    MaPC       BIGINT IDENTITY(1,1) CONSTRAINT PK_PhieuChi PRIMARY KEY,
    SoPhieuChi VARCHAR(30)   NOT NULL CONSTRAINT UQ_PC_SoPhieu  UNIQUE,
    MaNCC      INT           NOT NULL CONSTRAINT FK_PC_NCC      REFERENCES dbo.NhaCungCap(MaNCC),
    MaPTM      BIGINT        NULL     CONSTRAINT FK_PC_PTM      REFERENCES dbo.PhieuThuMua(MaPTM),
    MaNV       INT           NOT NULL CONSTRAINT FK_PC_NhanVien REFERENCES dbo.NguoiDung(MaND),
    NgayChi    DATETIME2(0)  NOT NULL CONSTRAINT DF_PC_NgayChi  DEFAULT SYSDATETIME(),
    SoTien     DECIMAL(18,0) NOT NULL CONSTRAINT CK_PC_SoTien   CHECK (SoTien > 0),
    HinhThucTT VARCHAR(20)   NOT NULL CONSTRAINT CK_PC_HTTT     CHECK (HinhThucTT IN ('TienMat', 'ChuyenKhoan')),
    GhiChu     NVARCHAR(300) NULL,
    TrangThai  TINYINT       NOT NULL CONSTRAINT DF_PC_TT       DEFAULT 1
                                      CONSTRAINT CK_PC_TT       CHECK (TrangThai IN (1, 2)),
    NguoiHuy   INT           NULL     CONSTRAINT FK_PC_NguoiHuy REFERENCES dbo.NguoiDung(MaND),
    NgayHuy    DATETIME2(0)  NULL,
    LyDoHuy    NVARCHAR(300) NULL,
    CONSTRAINT CK_PC_Huy_Audit CHECK (
        (TrangThai = 1 AND NguoiHuy IS NULL AND NgayHuy IS NULL)
        OR (TrangThai = 2 AND NguoiHuy IS NOT NULL AND NgayHuy IS NOT NULL)
    )
);

CREATE TABLE dbo.TheKho (
    MaTK            BIGINT IDENTITY(1,1) CONSTRAINT PK_TheKho PRIMARY KEY,
    MaMH            INT           NOT NULL CONSTRAINT FK_TK_MatHang REFERENCES dbo.MatHang(MaMH),
    NgayGhiNhan     DATETIME2(0)  NOT NULL CONSTRAINT DF_TK_Ngay    DEFAULT SYSDATETIME(),
    LoaiGiaoDich    VARCHAR(30)   NOT NULL CONSTRAINT CK_TK_LoaiGD  CHECK (LoaiGiaoDich IN (
                        'NHAP_MUA', 'HUY_NHAP_MUA', 'XUAT_BAN', 'HOAN_NHAP_GOC', 'HOAN_CHUYEN_MA',
                        'HUY_BAN', 'TON_DAU_KY', 'KIEM_KE', 'CHUYEN_MA_XUAT', 'CHUYEN_MA_NHAP'
                    )),
    SoChungTu       VARCHAR(30)   NOT NULL,
    TonTruoc        DECIMAL(10,3) NOT NULL CHECK (TonTruoc >= 0),
    SoLuongBienDong DECIMAL(10,3) NOT NULL,
    TonSau          DECIMAL(10,3) NOT NULL CHECK (TonSau >= 0),
    GiaVonTruoc     DECIMAL(18,0) NOT NULL CHECK (GiaVonTruoc >= 0),
    GiaVonSau       DECIMAL(18,0) NOT NULL CHECK (GiaVonSau >= 0),
    NguoiThucHien   INT           NOT NULL CONSTRAINT FK_TK_ND      REFERENCES dbo.NguoiDung(MaND),
    GhiChu          NVARCHAR(300) NULL,
    CONSTRAINT CK_TK_CanDoi CHECK (TonTruoc + SoLuongBienDong = TonSau)
);

-- ĐÃ NÂNG CẤP V3: Tách 2 khóa ngoại thật MaKH / MaNCC + ràng buộc đúng 1 cột có giá trị
CREATE TABLE dbo.SoCongNo (
    MaSCN         BIGINT IDENTITY(1,1) CONSTRAINT PK_SoCongNo PRIMARY KEY,
    MaKH          INT           NULL     CONSTRAINT FK_SCN_KH REFERENCES dbo.KhachHang(MaKH),
    MaNCC         INT           NULL     CONSTRAINT FK_SCN_NCC REFERENCES dbo.NhaCungCap(MaNCC),
    LoaiDoiTuong  AS (CASE WHEN MaKH IS NOT NULL THEN 'KhachHang' ELSE 'NhaCungCap' END) PERSISTED,
    NgayGhiNhan   DATETIME2(0)  NOT NULL CONSTRAINT DF_SCN_Ngay DEFAULT SYSDATETIME(),
    LoaiGiaoDich  VARCHAR(30)   NOT NULL CONSTRAINT CK_SCN_LoaiGD CHECK (LoaiGiaoDich IN (
                      'HOA_DON', 'PHIEU_THU', 'HUY_HOA_DON', 'HUY_PHIEU_THU',
                      'PHIEU_THU_MUA', 'PHIEU_CHI', 'HUY_PTM', 'HUY_PHIEU_CHI'
                  )),
    SoChungTu     VARCHAR(30)   NOT NULL,
    DuNoTruoc     DECIMAL(18,0) NOT NULL CHECK (DuNoTruoc >= 0),
    PhatSinhTang  DECIMAL(18,0) NOT NULL CONSTRAINT DF_SCN_Tang DEFAULT 0 CHECK (PhatSinhTang >= 0),
    PhatSinhGiam  DECIMAL(18,0) NOT NULL CONSTRAINT DF_SCN_Giam DEFAULT 0 CHECK (PhatSinhGiam >= 0),
    DuNoSau       DECIMAL(18,0) NOT NULL CHECK (DuNoSau >= 0),
    NguoiThucHien INT           NOT NULL CONSTRAINT FK_SCN_ND   REFERENCES dbo.NguoiDung(MaND),
    GhiChu        NVARCHAR(300) NULL,
    CONSTRAINT CK_SCN_DoiTuong CHECK (
        (MaKH IS NOT NULL AND MaNCC IS NULL)
        OR (MaKH IS NULL AND MaNCC IS NOT NULL)
    ),
    CONSTRAINT CK_SCN_CanDoi CHECK (DuNoTruoc + PhatSinhTang - PhatSinhGiam = DuNoSau)
);
GO

/* ============================================================================
   NHÓM 6: NHẬT KÝ HOẠT ĐỘNG HỆ THỐNG (AUDIT LOG)
============================================================================ */

IF OBJECT_ID(N'dbo.NhatKyHeThong', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.NhatKyHeThong (
        MaNK              BIGINT IDENTITY(1,1) CONSTRAINT PK_NhatKyHeThong PRIMARY KEY,
        ThoiGian          DATETIME2(0)  NOT NULL CONSTRAINT DF_NKHT_ThoiGian DEFAULT SYSDATETIME(),
        MaND              INT           NULL     CONSTRAINT FK_NKHT_ND       REFERENCES dbo.NguoiDung(MaND),
        TenDangNhap       VARCHAR(50)   NULL,
        HoTenNguoiThucHien NVARCHAR(100) NULL,
        PhanHe            VARCHAR(30)   NOT NULL,
        HanhDong          VARCHAR(60)   NOT NULL,
        DoiTuong          NVARCHAR(120) NULL,
        MoTa              NVARCHAR(500) NOT NULL,
        MucDo             VARCHAR(15)   NOT NULL CONSTRAINT DF_NKHT_MucDo    DEFAULT 'INFO'
                                                 CONSTRAINT CK_NKHT_MucDo    CHECK (MucDo IN ('INFO', 'WARN', 'CRITICAL'))
    );
END
GO