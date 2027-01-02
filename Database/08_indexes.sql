USE QuanLyThuyHaiSan;
GO
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- Ghi chú: 02 Unique Index ràng buộc toàn vẹn trên dbo.KhachHang (UX_KhachHang_LaMacDinh, UX_KhachHang_SoDienThoai)
-- đã được đặt ngay sau CREATE TABLE dbo.KhachHang trong 01_tables.sql.

-- Danh mục & Lịch sử giá
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_NhaCungCap_SDT' AND object_id = OBJECT_ID(N'dbo.NhaCungCap'))
    CREATE NONCLUSTERED INDEX IX_NhaCungCap_SDT
        ON dbo.NhaCungCap(SoDienThoai) WHERE SoDienThoai IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_MatHang_Nhom_TrangThai' AND object_id = OBJECT_ID(N'dbo.MatHang'))
    CREATE NONCLUSTERED INDEX IX_MatHang_Nhom_TrangThai
        ON dbo.MatHang(MaNhom, TrangThai);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_LichSuBangGia_MH_Ngay' AND object_id = OBJECT_ID(N'dbo.LichSuBangGia'))
    CREATE NONCLUSTERED INDEX IX_LichSuBangGia_MH_Ngay
        ON dbo.LichSuBangGia(MaMH, NgayApDung DESC);

-- Thu mua
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PhieuThuMua_NCC_Ngay' AND object_id = OBJECT_ID(N'dbo.PhieuThuMua'))
    CREATE NONCLUSTERED INDEX IX_PhieuThuMua_NCC_Ngay
        ON dbo.PhieuThuMua(MaNCC, NgayNhap DESC)
        INCLUDE (SoPhieu, TongTien, DaThanhToan, ConNo, TrangThai);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ChiTietThuMua_MaMH' AND object_id = OBJECT_ID(N'dbo.ChiTietThuMua'))
    CREATE NONCLUSTERED INDEX IX_ChiTietThuMua_MaMH
        ON dbo.ChiTietThuMua(MaMH) INCLUDE (MaPTM, SoLuong, DonGiaNhap, ThanhTien);

-- Bán hàng, Hàng chờ xử lý, Hàng hoàn & Lịch sử nghiệm thu
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_HoaDon_NgayHoanTat_TrangThai' AND object_id = OBJECT_ID(N'dbo.HoaDon'))
    CREATE NONCLUSTERED INDEX IX_HoaDon_NgayHoanTat_TrangThai
        ON dbo.HoaDon(NgayHoanTat DESC, TrangThai)
        INCLUDE (MaKH, LoaiDon, TongTien, DaThanhToan, ConNo);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_HoaDon_ChoXuLy' AND object_id = OBJECT_ID(N'dbo.HoaDon'))
    CREATE NONCLUSTERED INDEX IX_HoaDon_ChoXuLy
        ON dbo.HoaDon(TrangThai, NgayLap DESC) WHERE TrangThai IN (1, 2);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_HoaDon_KH_Ngay' AND object_id = OBJECT_ID(N'dbo.HoaDon'))
    CREATE NONCLUSTERED INDEX IX_HoaDon_KH_Ngay
        ON dbo.HoaDon(MaKH, NgayLap DESC)
        INCLUDE (SoHoaDon, LoaiDon, TongTien, DaThanhToan, ConNo, TrangThai);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ChiTietHoaDon_MaMH' AND object_id = OBJECT_ID(N'dbo.ChiTietHoaDon'))
    CREATE NONCLUSTERED INDEX IX_ChiTietHoaDon_MaMH
        ON dbo.ChiTietHoaDon(MaMH)
        INCLUDE (MaHD, SoLuongThucNhan, DonGiaBan, LoaiGiaApDung, GiaVonLucBan, ThanhTienThucTe);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_HoaDon_NgayLap' AND object_id = OBJECT_ID(N'dbo.HoaDon'))
    CREATE NONCLUSTERED INDEX IX_HoaDon_NgayLap
        ON dbo.HoaDon(NgayLap DESC)
        INCLUDE (SoHoaDon, MaKH, LoaiDon, TongTien, DaThanhToan, ConNo, TrangThai);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_XuLyHangHoan_MaCTHD' AND object_id = OBJECT_ID(N'dbo.XuLyHangHoan'))
    CREATE NONCLUSTERED INDEX IX_XuLyHangHoan_MaCTHD
        ON dbo.XuLyHangHoan(MaCTHD) INCLUDE (SoLuong, HuongXuLy, MaMHDich, GiaTriThietHai, NgayXuLy);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_LichSuNghiemThu_HD_TG' AND object_id = OBJECT_ID(N'dbo.LichSuNghiemThu'))
    CREATE NONCLUSTERED INDEX IX_LichSuNghiemThu_HD_TG
        ON dbo.LichSuNghiemThu(MaHD, ThoiGian DESC);

-- Dòng tiền (Index thường trên FK MaHD / MaPTM để SP tìm bằng biến cục bộ luôn Seek)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PhieuThu_MaHD' AND object_id = OBJECT_ID(N'dbo.PhieuThu'))
    CREATE NONCLUSTERED INDEX IX_PhieuThu_MaHD
        ON dbo.PhieuThu(MaHD);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PhieuThu_KH_Ngay' AND object_id = OBJECT_ID(N'dbo.PhieuThu'))
    CREATE NONCLUSTERED INDEX IX_PhieuThu_KH_Ngay
        ON dbo.PhieuThu(MaKH, NgayThu DESC) INCLUDE (MaHD, SoTien, HinhThucTT, TrangThai);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PhieuThu_NgayThu_HieuLuc' AND object_id = OBJECT_ID(N'dbo.PhieuThu'))
    CREATE NONCLUSTERED INDEX IX_PhieuThu_NgayThu_HieuLuc
        ON dbo.PhieuThu(NgayThu DESC)
        INCLUDE (MaKH, MaHD, SoTien, HinhThucTT, DaXacNhanSaoKe)
        WHERE TrangThai = 1;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PhieuThu_VietQR_ChuaDoiSoat' AND object_id = OBJECT_ID(N'dbo.PhieuThu'))
    CREATE NONCLUSTERED INDEX IX_PhieuThu_VietQR_ChuaDoiSoat
        ON dbo.PhieuThu(NgayThu DESC)
        WHERE HinhThucTT = 'VietQR' AND TrangThai = 1 AND DaXacNhanSaoKe = 0;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PhieuChi_MaPTM' AND object_id = OBJECT_ID(N'dbo.PhieuChi'))
    CREATE NONCLUSTERED INDEX IX_PhieuChi_MaPTM
        ON dbo.PhieuChi(MaPTM);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PhieuChi_NCC_Ngay' AND object_id = OBJECT_ID(N'dbo.PhieuChi'))
    CREATE NONCLUSTERED INDEX IX_PhieuChi_NCC_Ngay
        ON dbo.PhieuChi(MaNCC, NgayChi DESC) INCLUDE (MaPTM, SoTien, HinhThucTT, TrangThai);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_PhieuChi_NgayChi_HieuLuc' AND object_id = OBJECT_ID(N'dbo.PhieuChi'))
    CREATE NONCLUSTERED INDEX IX_PhieuChi_NgayChi_HieuLuc
        ON dbo.PhieuChi(NgayChi DESC)
        INCLUDE (MaNCC, MaPTM, SoTien, HinhThucTT)
        WHERE TrangThai = 1;

-- Sổ cái Thẻ kho & Sổ công nợ (Tối ưu cả đối soát theo kỳ lẫn kiểm toán chuỗi LAG)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_TheKho_MH_MaTK' AND object_id = OBJECT_ID(N'dbo.TheKho'))
    CREATE NONCLUSTERED INDEX IX_TheKho_MH_MaTK
        ON dbo.TheKho(MaMH, MaTK DESC)
        INCLUDE (NgayGhiNhan, LoaiGiaoDich, SoChungTu, TonTruoc, SoLuongBienDong, TonSau, GiaVonSau);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SoCongNo_KH_Ngay_MaSCN' AND object_id = OBJECT_ID(N'dbo.SoCongNo'))
    CREATE NONCLUSTERED INDEX IX_SoCongNo_KH_Ngay_MaSCN
        ON dbo.SoCongNo(MaKH, NgayGhiNhan DESC, MaSCN DESC)
        INCLUDE (LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau)
        WHERE MaKH IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SoCongNo_KH_MaSCN' AND object_id = OBJECT_ID(N'dbo.SoCongNo'))
    CREATE NONCLUSTERED INDEX IX_SoCongNo_KH_MaSCN
        ON dbo.SoCongNo(MaKH, MaSCN DESC)
        INCLUDE (DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau)
        WHERE MaKH IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SoCongNo_NCC_Ngay_MaSCN' AND object_id = OBJECT_ID(N'dbo.SoCongNo'))
    CREATE NONCLUSTERED INDEX IX_SoCongNo_NCC_Ngay_MaSCN
        ON dbo.SoCongNo(MaNCC, NgayGhiNhan DESC, MaSCN DESC)
        INCLUDE (LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau)
        WHERE MaNCC IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_SoCongNo_NCC_MaSCN' AND object_id = OBJECT_ID(N'dbo.SoCongNo'))
    CREATE NONCLUSTERED INDEX IX_SoCongNo_NCC_MaSCN
        ON dbo.SoCongNo(MaNCC, MaSCN DESC)
        INCLUDE (DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau)
        WHERE MaNCC IS NOT NULL;

IF OBJECT_ID(N'dbo.NhatKyHeThong', N'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_NhatKyHeThong_ThoiGian_PhanHe' AND object_id = OBJECT_ID(N'dbo.NhatKyHeThong'))
    CREATE NONCLUSTERED INDEX IX_NhatKyHeThong_ThoiGian_PhanHe
        ON dbo.NhatKyHeThong(ThoiGian DESC, PhanHe, MucDo)
        INCLUDE (MaND, TenDangNhap, HoTenNguoiThucHien, HanhDong, DoiTuong);
GO
