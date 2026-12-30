USE QuanLyThuyHaiSan;
GO

-- 7.1. Khai báo 06 kiểu bảng (TVP) dùng chung (Idempotent - chạy lại không lỗi)
IF TYPE_ID(N'dbo.UDT_ChiTietThuMua') IS NULL
CREATE TYPE dbo.UDT_ChiTietThuMua AS TABLE (
    MaMH       INT           NOT NULL,
    SoLuong    DECIMAL(10,3) NOT NULL,
    DonGiaNhap DECIMAL(18,0) NOT NULL
);
GO

-- Khóa cứng giá bán phía máy chủ: Client truyền MaMH, SoLuong và tùy chọn PhanTramGiamGia (NULL = tự động theo nhóm hàng)
IF TYPE_ID(N'dbo.UDT_ChiTietBanHang') IS NULL
CREATE TYPE dbo.UDT_ChiTietBanHang AS TABLE (
    MaMH            INT           NOT NULL,
    SoLuong         DECIMAL(10,3) NOT NULL,
    PhanTramGiamGia DECIMAL(5,2)  NULL
);
GO

IF TYPE_ID(N'dbo.UDT_NghiemThuChiTiet') IS NULL
CREATE TYPE dbo.UDT_NghiemThuChiTiet AS TABLE (
    MaCTHD          BIGINT        NOT NULL,
    SoLuongThucNhan DECIMAL(10,3) NOT NULL
);
GO

IF TYPE_ID(N'dbo.UDT_XuLyHangHoan') IS NULL
CREATE TYPE dbo.UDT_XuLyHangHoan AS TABLE (
    MaCTHD    BIGINT        NOT NULL,
    SoLuong   DECIMAL(10,3) NOT NULL,
    HuongXuLy TINYINT       NOT NULL, -- 1: Nhập gốc, 2: Chuyển mã thanh lý, 3: Hủy bỏ
    MaMHDich  INT           NULL,
    GhiChu    NVARCHAR(300) NULL
);
GO

IF TYPE_ID(N'dbo.UDT_DieuChinhTon') IS NULL
CREATE TYPE dbo.UDT_DieuChinhTon AS TABLE (
    MaMH            INT           NOT NULL,
    SoLuongBienDong DECIMAL(10,3) NOT NULL,
    DonGiaVon       DECIMAL(18,0) NULL
);
GO

IF TYPE_ID(N'dbo.UDT_Internal_NhapKho') IS NULL
CREATE TYPE dbo.UDT_Internal_NhapKho AS TABLE (
    MaMH         INT           NOT NULL,
    SoLuong      DECIMAL(10,3) NOT NULL,
    DonGiaVon    DECIMAL(18,0) NOT NULL,
    LoaiGiaoDich VARCHAR(30)   NOT NULL
);
GO
