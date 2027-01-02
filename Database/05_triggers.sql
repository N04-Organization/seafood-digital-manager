USE QuanLyThuyHaiSan;
GO

-- 1. Bảo vệ bản ghi mặc định Khách lẻ vãng lai
CREATE OR ALTER TRIGGER dbo.trg_KhachHang_BaoVeMacDinh
ON dbo.KhachHang AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted WHERE LaMacDinh = 1)
       AND NOT EXISTS (SELECT 1 FROM inserted WHERE LaMacDinh = 1)
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50201, N'Không được xóa hoặc gỡ cờ mặc định của bản ghi Khách lẻ vãng lai.', 1;
    END
END;
GO

-- 2. Cấm xóa vật lý & Khóa Header tài chính của HoaDon
CREATE OR ALTER TRIGGER dbo.trg_HoaDon_BaoVeToanVen
ON dbo.HoaDon AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted) AND NOT EXISTS (SELECT 1 FROM inserted)
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50202, N'Cấm xóa vật lý Hóa đơn. Vui lòng dùng chức năng Hủy của Chủ sở hữu.', 1;
    END

    IF EXISTS (SELECT 1 FROM deleted WHERE TrangThai = 4)
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50203, N'Hóa đơn đã hủy không thể chỉnh sửa bất kỳ thông tin nào.', 1;
    END

    IF EXISTS (
        SELECT 1 FROM deleted d INNER JOIN inserted i ON d.MaHD = i.MaHD
        WHERE d.TrangThai = 3
          AND (
              i.TrangThai <> 4
              OR d.SoHoaDon <> i.SoHoaDon OR d.MaKH <> i.MaKH OR d.MaNV <> i.MaNV
              OR d.LoaiDon <> i.LoaiDon OR d.NgayLap <> i.NgayLap
              OR d.TongTien <> i.TongTien OR d.DaThanhToan <> i.DaThanhToan
              OR ISNULL(d.HinhThucTT, '') <> ISNULL(i.HinhThucTT, '')
          )
    )
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50204, N'Hóa đơn đã hoàn tất bị khóa các trường tài chính, chỉ cho phép chuyển sang Đã hủy.', 1;
    END
END;
GO

-- 3. Cấm xóa vật lý & Khóa Header tài chính của PhieuThuMua
CREATE OR ALTER TRIGGER dbo.trg_PhieuThuMua_BaoVeToanVen
ON dbo.PhieuThuMua AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted) AND NOT EXISTS (SELECT 1 FROM inserted)
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50205, N'Cấm xóa vật lý Phiếu thu mua. Vui lòng dùng chức năng Hủy của Chủ sở hữu.', 1;
    END

    IF EXISTS (SELECT 1 FROM deleted WHERE TrangThai = 2)
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50206, N'Phiếu thu mua đã hủy không thể chỉnh sửa.', 1;
    END

    IF EXISTS (
        SELECT 1 FROM deleted d INNER JOIN inserted i ON d.MaPTM = i.MaPTM
        WHERE d.TrangThai = 1
          AND (
              i.TrangThai <> 2
              OR d.SoPhieu <> i.SoPhieu OR d.MaNCC <> i.MaNCC OR d.MaNV <> i.MaNV
              OR d.NgayNhap <> i.NgayNhap OR d.TongTien <> i.TongTien
              OR d.DaThanhToan <> i.DaThanhToan OR d.HinhThucTT <> i.HinhThucTT
          )
    )
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50207, N'Phiếu thu mua đã chốt bị khóa trường tài chính, chỉ cho phép chuyển sang Đã hủy.', 1;
    END
END;
GO

-- 4. Cấm xóa vật lý & Khóa Header PhieuThu (vẫn cho phép xác nhận sao kê VietQR hoặc Hủy)
CREATE OR ALTER TRIGGER dbo.trg_PhieuThu_BaoVeToanVen
ON dbo.PhieuThu AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted) AND NOT EXISTS (SELECT 1 FROM inserted)
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50208, N'Cấm xóa vật lý Phiếu thu.', 1;
    END

    IF EXISTS (SELECT 1 FROM deleted WHERE TrangThai = 2)
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50209, N'Phiếu thu đã hủy không thể chỉnh sửa.', 1;
    END

    IF EXISTS (
        SELECT 1 FROM deleted d INNER JOIN inserted i ON d.MaPT = i.MaPT
        WHERE d.SoPhieuThu <> i.SoPhieuThu OR d.MaKH <> i.MaKH
           OR ISNULL(d.MaHD, -1) <> ISNULL(i.MaHD, -1) OR d.MaNV <> i.MaNV
           OR d.NgayThu <> i.NgayThu OR d.SoTien <> i.SoTien OR d.HinhThucTT <> i.HinhThucTT
    )
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50210, N'Không được sửa số tiền hoặc thông tin gốc của Phiếu thu đã lưu.', 1;
    END
    
    IF EXISTS (
        SELECT 1 FROM deleted d INNER JOIN inserted i ON d.MaPT = i.MaPT
        WHERE d.DaXacNhanSaoKe = 1
          AND (
              i.DaXacNhanSaoKe = 0
              OR ISNULL(d.NguoiXacNhanSaoKe, -1) <> ISNULL(i.NguoiXacNhanSaoKe, -1)
              OR ISNULL(d.NgayXacNhanSaoKe, '1900-01-01') <> ISNULL(i.NgayXacNhanSaoKe, '1900-01-01')
          )
    )
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50223, N'Phiếu thu đã xác nhận sao kê không được gỡ ngược hoặc sửa dấu vết xác nhận.', 1;
    END
END;
GO

-- 5. Cấm xóa vật lý & Khóa Header PhieuChi
CREATE OR ALTER TRIGGER dbo.trg_PhieuChi_BaoVeToanVen
ON dbo.PhieuChi AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (SELECT 1 FROM deleted) AND NOT EXISTS (SELECT 1 FROM inserted)
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50211, N'Cấm xóa vật lý Phiếu chi.', 1;
    END

    IF EXISTS (SELECT 1 FROM deleted WHERE TrangThai = 2)
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50212, N'Phiếu chi đã hủy không thể chỉnh sửa.', 1;
    END

    IF EXISTS (
        SELECT 1 FROM deleted d INNER JOIN inserted i ON d.MaPC = i.MaPC
        WHERE d.TrangThai = 1
          AND (
              i.TrangThai <> 2
              OR d.SoPhieuChi <> i.SoPhieuChi OR d.MaNCC <> i.MaNCC
              OR ISNULL(d.MaPTM, -1) <> ISNULL(i.MaPTM, -1) OR d.MaNV <> i.MaNV
              OR d.NgayChi <> i.NgayChi OR d.SoTien <> i.SoTien OR d.HinhThucTT <> i.HinhThucTT
          )
    )
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50213, N'Phiếu chi đã lưu bị khóa trường tài chính, chỉ cho phép chuyển sang Đã hủy.', 1;
    END
END;
GO

-- 6. Khóa chi tiết Hóa đơn khi đã Hoàn tất (3) hoặc Đã hủy (4)
CREATE OR ALTER TRIGGER dbo.trg_ChiTietHoaDon_KhoaBatBien
ON dbo.ChiTietHoaDon AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS (
        SELECT 1 FROM deleted d INNER JOIN dbo.HoaDon hd ON d.MaHD = hd.MaHD
        WHERE hd.TrangThai IN (3, 4)
    )
    BEGIN
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW 50214, N'Không thể sửa hoặc xóa chi tiết của hóa đơn đã Hoàn tất hoặc Đã hủy.', 1;
    END
END;
GO

-- 7. Khóa tuyệt đối ChiTietThuMua sau khi chèn
CREATE OR ALTER TRIGGER dbo.trg_ChiTietThuMua_KhoaBatBien
ON dbo.ChiTietThuMua AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW 50215, N'Chi tiết phiếu thu mua đã chốt không được sửa hoặc xóa trực tiếp.', 1;
END;
GO

-- 8, 9, 10, 11, 12. Khóa bất biến (Append-only) cho LichSuNghiemThu, PhieuDieuChinhTon, ChiTietDieuChinhTon, TheKho & SoCongNo
CREATE OR ALTER TRIGGER dbo.trg_LichSuNghiemThu_BatBien
ON dbo.LichSuNghiemThu AFTER UPDATE, DELETE
AS BEGIN SET NOCOUNT ON; IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION; THROW 50216, N'Lịch sử nghiệm thu là bất biến, không được sửa hoặc xóa.', 1; END;
GO

CREATE OR ALTER TRIGGER dbo.trg_PhieuDieuChinhTon_BatBien
ON dbo.PhieuDieuChinhTon AFTER UPDATE, DELETE
AS BEGIN SET NOCOUNT ON; IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION; THROW 50217, N'Phiếu điều chỉnh tồn kho là bất biến, không được sửa hoặc xóa.', 1; END;
GO

CREATE OR ALTER TRIGGER dbo.trg_ChiTietDieuChinhTon_BatBien
ON dbo.ChiTietDieuChinhTon AFTER UPDATE, DELETE
AS BEGIN SET NOCOUNT ON; IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION; THROW 50218, N'Chi tiết điều chỉnh tồn kho là bất biến, không được sửa hoặc xóa.', 1; END;
GO

CREATE OR ALTER TRIGGER dbo.trg_TheKho_BatBien
ON dbo.TheKho AFTER UPDATE, DELETE
AS BEGIN SET NOCOUNT ON; IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION; THROW 50219, N'Sổ cái Thẻ kho là bất biến (append-only), không được sửa hoặc xóa.', 1; END;
GO

CREATE OR ALTER TRIGGER dbo.trg_SoCongNo_BatBien
ON dbo.SoCongNo AFTER UPDATE, DELETE
AS BEGIN SET NOCOUNT ON; IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION; THROW 50220, N'Sổ cái Công nợ là bất biến (append-only), không được sửa hoặc xóa.', 1; END;
GO

-- 13, 14. Khóa bất biến (Append-only) cho XuLyHangHoan & LichSuBangGia
CREATE OR ALTER TRIGGER dbo.trg_XuLyHangHoan_BatBien
ON dbo.XuLyHangHoan AFTER UPDATE, DELETE
AS BEGIN SET NOCOUNT ON; IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION; THROW 50221, N'Nhật ký xử lý hàng hoàn là bất biến (append-only), không được sửa hoặc xóa.', 1; END;
GO

CREATE OR ALTER TRIGGER dbo.trg_LichSuBangGia_BatBien
ON dbo.LichSuBangGia AFTER UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    -- Chỉ cho phép xóa dòng giá khởi tạo khi xóa mặt hàng chưa phát sinh giao dịch
    IF NOT EXISTS (SELECT 1 FROM inserted)
       AND TRY_CAST(SESSION_CONTEXT(N'ALLOW_DELETE_UNUSED_PRODUCT') AS INT) = 1
        RETURN;

    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW 50222, N'Lịch sử bảng giá là bất biến (append-only), không được sửa hoặc xóa.', 1;
END;
GO