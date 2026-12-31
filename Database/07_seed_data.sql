USE QuanLyThuyHaiSan;
GO
SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================================
   DỮ LIỆU MẪU CHUẨN CHO CỬA HÀNG / VỰA MUA BÁN CUA BIỂN CÀ MAU
   - Chạy qua chính các Stored Procedure nghiệp vụ để đảm bảo đồng bộ:
     LichSuBangGia, PhieuDieuChinhTon (TonDauKy), TheKho & GiaVonBinhQuan.
   - Idempotent: Chạy lại nhiều lần không tạo dữ liệu trùng.
============================================================================ */

DECLARE @MaAdmin INT = (SELECT MaND FROM dbo.NguoiDung WHERE TenDangNhap = 'admin');
IF @MaAdmin IS NULL
    THROW 51000, N'Chưa tìm thấy tài khoản admin khởi tạo. Vui lòng chạy 01_tables.sql trước.', 1;

-- 1. Kích hoạt mật khẩu khởi tạo cho tài khoản admin (mật khẩu dev: Admin@123 - BCrypt cost 11)
IF EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaAdmin AND MatKhauHash = 'PLACEHOLDER_MUST_INIT_PASSWORD')
BEGIN
    EXEC dbo.usp_DoiMatKhau
        @MaND           = @MaAdmin,
        @MatKhauHashMoi = '$2a$11$zZACQu4jK7h25PgW2qlFcOOspmJ1rW3S8J/.ata0yWkhNq5homAxy';
END

-- 2. Tạo tài khoản Nhân viên (mật khẩu dev: Staff@123 - 2 đang hoạt động + 1 đã khóa để test bảo mật)
DECLARE @MaND_Out INT;

IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE TenDangNhap = 'nv_banhang1')
    EXEC dbo.usp_LuuNguoiDung_ChuSoHuu
        @TenDangNhap = 'nv_banhang1',
        @MatKhauHash = '$2a$11$oG7OSi7qAbSercVMFsJSrOBBn/TRUI9co3vQEKfC3e2OJRkY/TllC',
        @HoTen       = N'Nguyễn Thị Lan',
        @SoDienThoai = '0909111222',
        @VaiTro      = 'NhanVien',
        @TrangThai   = 1,
        @MaChuSoHuu  = @MaAdmin,
        @MaND_Out    = @MaND_Out OUTPUT;

IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE TenDangNhap = 'nv_thumua1')
    EXEC dbo.usp_LuuNguoiDung_ChuSoHuu
        @TenDangNhap = 'nv_thumua1',
        @MatKhauHash = '$2a$11$oG7OSi7qAbSercVMFsJSrOBBn/TRUI9co3vQEKfC3e2OJRkY/TllC',
        @HoTen       = N'Trần Văn Hùng',
        @SoDienThoai = '0909333444',
        @VaiTro      = 'NhanVien',
        @TrangThai   = 1,
        @MaChuSoHuu  = @MaAdmin,
        @MaND_Out    = @MaND_Out OUTPUT;

IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE TenDangNhap = 'nv_nghiviec')
    EXEC dbo.usp_LuuNguoiDung_ChuSoHuu
        @TenDangNhap = 'nv_nghiviec',
        @MatKhauHash = '$2a$11$oG7OSi7qAbSercVMFsJSrOBBn/TRUI9co3vQEKfC3e2OJRkY/TllC',
        @HoTen       = N'Lê Văn Cũ',
        @SoDienThoai = '0909555666',
        @VaiTro      = 'NhanVien',
        @TrangThai   = 0,
        @MaChuSoHuu  = @MaAdmin,
        @MaND_Out    = @MaND_Out OUTPUT;

-- 3. Tạo danh mục Kho bể lưu cua (04 bể)
DECLARE @MaBe_Thit INT, @MaBe_Gach INT, @MaBe_Com INT, @MaBe_ThanhLy INT;

IF NOT EXISTS (SELECT 1 FROM dbo.KhoBe WHERE TenBe = N'Bể 1 - Cua Thịt (Y1/Y2/Tứ)')
    EXEC dbo.usp_LuuKhoBe_ChuSoHuu
        @TenBe = N'Bể 1 - Cua Thịt (Y1/Y2/Tứ)',
        @MoTa  = N'Bể nước mặn tuần hoàn oxy mạnh cho cua thịt sống',
        @TrangThai = 1, @MaChuSoHuu = @MaAdmin, @MaBe_Out = @MaBe_Thit OUTPUT;
ELSE
    SELECT @MaBe_Thit = MaBe FROM dbo.KhoBe WHERE TenBe = N'Bể 1 - Cua Thịt (Y1/Y2/Tứ)';

IF NOT EXISTS (SELECT 1 FROM dbo.KhoBe WHERE TenBe = N'Bể 2 - Cua Gạch Son')
    EXEC dbo.usp_LuuKhoBe_ChuSoHuu
        @TenBe = N'Bể 2 - Cua Gạch Son',
        @MoTa  = N'Bể riêng nhiệt độ mát cho cua gạch đầy',
        @TrangThai = 1, @MaChuSoHuu = @MaAdmin, @MaBe_Out = @MaBe_Gach OUTPUT;
ELSE
    SELECT @MaBe_Gach = MaBe FROM dbo.KhoBe WHERE TenBe = N'Bể 2 - Cua Gạch Son';

IF NOT EXISTS (SELECT 1 FROM dbo.KhoBe WHERE TenBe = N'Bể 3 - Cua Cốm Đặc Sản')
    EXEC dbo.usp_LuuKhoBe_ChuSoHuu
        @TenBe = N'Bể 3 - Cua Cốm Đặc Sản',
        @MoTa  = N'Bể VIP lưu cua cốm hai da và hàng tuyển chọn',
        @TrangThai = 1, @MaChuSoHuu = @MaAdmin, @MaBe_Out = @MaBe_Com OUTPUT;
ELSE
    SELECT @MaBe_Com = MaBe FROM dbo.KhoBe WHERE TenBe = N'Bể 3 - Cua Cốm Đặc Sản';

IF NOT EXISTS (SELECT 1 FROM dbo.KhoBe WHERE TenBe = N'Bể 4 - Cua Ngộp / Thanh Lý')
    EXEC dbo.usp_LuuKhoBe_ChuSoHuu
        @TenBe = N'Bể 4 - Cua Ngộp / Thanh Lý',
        @MoTa  = N'Thùng đá / bể tách riêng cua yếu, rụng càng cần xuất nhanh',
        @TrangThai = 1, @MaChuSoHuu = @MaAdmin, @MaBe_Out = @MaBe_ThanhLy OUTPUT;
ELSE
    SELECT @MaBe_ThanhLy = MaBe FROM dbo.KhoBe WHERE TenBe = N'Bể 4 - Cua Ngộp / Thanh Lý';

-- 4. Tạo danh mục Nhóm hàng cua (04 nhóm kèm Ngưỡng kg áp dụng giảm giá % cho khách lẻ, mặc định 0%)
DECLARE @MaNhom_Thit INT, @MaNhom_Gach INT, @MaNhom_Com INT, @MaNhom_ThanhLy INT;

IF NOT EXISTS (SELECT 1 FROM dbo.NhomHang WHERE TenNhom = N'Cua Thịt')
    EXEC dbo.usp_LuuNhomHang_ChuSoHuu
        @TenNhom = N'Cua Thịt', @NguongKgGiaSi = 5.000,
        @MoTa = N'Khách lẻ mua cộng dồn từ 5kg nhóm Cua Thịt áp dụng % giảm giá theo cấu hình nhóm',
        @TrangThai = 1, @MaChuSoHuu = @MaAdmin, @MaNhom_Out = @MaNhom_Thit OUTPUT, @PhanTramGiamGia = 0;
ELSE
    SELECT @MaNhom_Thit = MaNhom FROM dbo.NhomHang WHERE TenNhom = N'Cua Thịt';

IF NOT EXISTS (SELECT 1 FROM dbo.NhomHang WHERE TenNhom = N'Cua Gạch')
    EXEC dbo.usp_LuuNhomHang_ChuSoHuu
        @TenNhom = N'Cua Gạch', @NguongKgGiaSi = 3.000,
        @MoTa = N'Khách lẻ mua cộng dồn từ 3kg nhóm Cua Gạch áp dụng % giảm giá theo cấu hình nhóm',
        @TrangThai = 1, @MaChuSoHuu = @MaAdmin, @MaNhom_Out = @MaNhom_Gach OUTPUT, @PhanTramGiamGia = 0;
ELSE
    SELECT @MaNhom_Gach = MaNhom FROM dbo.NhomHang WHERE TenNhom = N'Cua Gạch';

IF NOT EXISTS (SELECT 1 FROM dbo.NhomHang WHERE TenNhom = N'Cua Cốm & Đặc Sản')
    EXEC dbo.usp_LuuNhomHang_ChuSoHuu
        @TenNhom = N'Cua Cốm & Đặc Sản', @NguongKgGiaSi = 3.000,
        @MoTa = N'Cua cốm hai da Cà Mau tuyển chọn',
        @TrangThai = 1, @MaChuSoHuu = @MaAdmin, @MaNhom_Out = @MaNhom_Com OUTPUT, @PhanTramGiamGia = 0;
ELSE
    SELECT @MaNhom_Com = MaNhom FROM dbo.NhomHang WHERE TenNhom = N'Cua Cốm & Đặc Sản';

IF NOT EXISTS (SELECT 1 FROM dbo.NhomHang WHERE TenNhom = N'Cua Thanh Lý / Ngộp')
    EXEC dbo.usp_LuuNhomHang_ChuSoHuu
        @TenNhom = N'Cua Thanh Lý / Ngộp', @NguongKgGiaSi = NULL,
        @MoTa = N'Cua yếu, rụng càng bán thanh lý nhanh trong ngày (không áp giảm tự động theo kg)',
        @TrangThai = 1, @MaChuSoHuu = @MaAdmin, @MaNhom_Out = @MaNhom_ThanhLy OUTPUT, @PhanTramGiamGia = 0;
ELSE
    SELECT @MaNhom_ThanhLy = MaNhom FROM dbo.NhomHang WHERE TenNhom = N'Cua Thanh Lý / Ngộp';

-- 5. Tạo 08 Mặt hàng cua (SKU) & tự động ghi mốc giá ban đầu vào LichSuBangGia
DECLARE @MaMH_ThitY1 INT, @MaMH_ThitY2 INT, @MaMH_ThitTu INT,
        @MaMH_GachL1 INT, @MaMH_GachL2 INT, @MaMH_ComDB INT,
        @MaMH_TLThit INT, @MaMH_TLGach INT;

IF NOT EXISTS (SELECT 1 FROM dbo.MatHang WHERE MaSKU = 'CUA-THIT-Y1')
    EXEC dbo.usp_TaoMatHangMoi_ChuSoHuu
        @MaSKU = 'CUA-THIT-Y1', @TenMH = N'Cua Thịt Y1 Cà Mau (3-4 con/kg)',
        @MaNhom = @MaNhom_Thit, @MaBe = @MaBe_Thit, @NguongTonToiThieu = 15.000,
        @GiaThuMua = 360000, @GiaBanSi = 430000, @GiaBanLe = 490000,
        @MaChuSoHuu = @MaAdmin, @MaMH_Out = @MaMH_ThitY1 OUTPUT;
ELSE
    SELECT @MaMH_ThitY1 = MaMH FROM dbo.MatHang WHERE MaSKU = 'CUA-THIT-Y1';

IF NOT EXISTS (SELECT 1 FROM dbo.MatHang WHERE MaSKU = 'CUA-THIT-Y2')
    EXEC dbo.usp_TaoMatHangMoi_ChuSoHuu
        @MaSKU = 'CUA-THIT-Y2', @TenMH = N'Cua Thịt Y2 Cà Mau (4-5 con/kg)',
        @MaNhom = @MaNhom_Thit, @MaBe = @MaBe_Thit, @NguongTonToiThieu = 15.000,
        @GiaThuMua = 280000, @GiaBanSi = 340000, @GiaBanLe = 390000,
        @MaChuSoHuu = @MaAdmin, @MaMH_Out = @MaMH_ThitY2 OUTPUT;
ELSE
    SELECT @MaMH_ThitY2 = MaMH FROM dbo.MatHang WHERE MaSKU = 'CUA-THIT-Y2';

IF NOT EXISTS (SELECT 1 FROM dbo.MatHang WHERE MaSKU = 'CUA-THIT-TU')
    EXEC dbo.usp_TaoMatHangMoi_ChuSoHuu
        @MaSKU = 'CUA-THIT-TU', @TenMH = N'Cua Thịt Tứ / Xô nhỏ (5-6 con/kg)',
        @MaNhom = @MaNhom_Thit, @MaBe = @MaBe_Thit, @NguongTonToiThieu = 10.000,
        @GiaThuMua = 210000, @GiaBanSi = 260000, @GiaBanLe = 310000,
        @MaChuSoHuu = @MaAdmin, @MaMH_Out = @MaMH_ThitTu OUTPUT;
ELSE
    SELECT @MaMH_ThitTu = MaMH FROM dbo.MatHang WHERE MaSKU = 'CUA-THIT-TU';

IF NOT EXISTS (SELECT 1 FROM dbo.MatHang WHERE MaSKU = 'CUA-GACH-L1')
    EXEC dbo.usp_TaoMatHangMoi_ChuSoHuu
        @MaSKU = 'CUA-GACH-L1', @TenMH = N'Cua Gạch Son Loại 1 (3 con/kg)',
        @MaNhom = @MaNhom_Gach, @MaBe = @MaBe_Gach, @NguongTonToiThieu = 10.000,
        @GiaThuMua = 520000, @GiaBanSi = 620000, @GiaBanLe = 700000,
        @MaChuSoHuu = @MaAdmin, @MaMH_Out = @MaMH_GachL1 OUTPUT;
ELSE
    SELECT @MaMH_GachL1 = MaMH FROM dbo.MatHang WHERE MaSKU = 'CUA-GACH-L1';

IF NOT EXISTS (SELECT 1 FROM dbo.MatHang WHERE MaSKU = 'CUA-GACH-L2')
    EXEC dbo.usp_TaoMatHangMoi_ChuSoHuu
        @MaSKU = 'CUA-GACH-L2', @TenMH = N'Cua Gạch Son Loại 2 (4 con/kg)',
        @MaNhom = @MaNhom_Gach, @MaBe = @MaBe_Gach, @NguongTonToiThieu = 10.000,
        @GiaThuMua = 420000, @GiaBanSi = 500000, @GiaBanLe = 570000,
        @MaChuSoHuu = @MaAdmin, @MaMH_Out = @MaMH_GachL2 OUTPUT;
ELSE
    SELECT @MaMH_GachL2 = MaMH FROM dbo.MatHang WHERE MaSKU = 'CUA-GACH-L2';

IF NOT EXISTS (SELECT 1 FROM dbo.MatHang WHERE MaSKU = 'CUA-COM-DB')
    EXEC dbo.usp_TaoMatHangMoi_ChuSoHuu
        @MaSKU = 'CUA-COM-DB', @TenMH = N'Cua Cốm Hai Da Đặc Biệt',
        @MaNhom = @MaNhom_Com, @MaBe = @MaBe_Com, @NguongTonToiThieu = 5.000,
        @GiaThuMua = 650000, @GiaBanSi = 780000, @GiaBanLe = 880000,
        @MaChuSoHuu = @MaAdmin, @MaMH_Out = @MaMH_ComDB OUTPUT;
ELSE
    SELECT @MaMH_ComDB = MaMH FROM dbo.MatHang WHERE MaSKU = 'CUA-COM-DB';

IF NOT EXISTS (SELECT 1 FROM dbo.MatHang WHERE MaSKU = 'CUA-TL-THIT')
    EXEC dbo.usp_TaoMatHangMoi_ChuSoHuu
        @MaSKU = 'CUA-TL-THIT', @TenMH = N'Cua Thịt Ngộp / Yếu (Thanh lý)',
        @MaNhom = @MaNhom_ThanhLy, @MaBe = @MaBe_ThanhLy, @NguongTonToiThieu = 0.000,
        @GiaThuMua = 150000, @GiaBanSi = 180000, @GiaBanLe = 220000,
        @MaChuSoHuu = @MaAdmin, @MaMH_Out = @MaMH_TLThit OUTPUT;
ELSE
    SELECT @MaMH_TLThit = MaMH FROM dbo.MatHang WHERE MaSKU = 'CUA-TL-THIT';

IF NOT EXISTS (SELECT 1 FROM dbo.MatHang WHERE MaSKU = 'CUA-TL-GACH')
    EXEC dbo.usp_TaoMatHangMoi_ChuSoHuu
        @MaSKU = 'CUA-TL-GACH', @TenMH = N'Cua Gạch Ngộp / Yếu (Thanh lý)',
        @MaNhom = @MaNhom_ThanhLy, @MaBe = @MaBe_ThanhLy, @NguongTonToiThieu = 0.000,
        @GiaThuMua = 240000, @GiaBanSi = 290000, @GiaBanLe = 340000,
        @MaChuSoHuu = @MaAdmin, @MaMH_Out = @MaMH_TLGach OUTPUT;
ELSE
    SELECT @MaMH_TLGach = MaMH FROM dbo.MatHang WHERE MaSKU = 'CUA-TL-GACH';

-- 6. Tạo 03 Nhà cung cấp cua (Thương lái & Hộ nuôi Cà Mau)
DECLARE @MaNCC_Out INT;

IF NOT EXISTS (SELECT 1 FROM dbo.NhaCungCap WHERE SoDienThoai = '0918100001')
    EXEC dbo.usp_LuuNhaCungCap
        @TenNCC = N'Vựa Thương Lái Năm Căn - Anh Út', @LoaiNCC = 'ThuongLai',
        @SoDienThoai = '0918100001', @DiaChi = N'TT. Năm Căn, H. Năm Căn, Cà Mau',
        @SoTaiKhoan = '190368881001', @NganHang = N'Techcombank',
        @TrangThai = 1, @MaNCC_Out = @MaNCC_Out OUTPUT;

IF NOT EXISTS (SELECT 1 FROM dbo.NhaCungCap WHERE SoDienThoai = '0918100002')
    EXEC dbo.usp_LuuNhaCungCap
        @TenNCC = N'Hộ Nuôi Cua Đầm Dơi - Chú Bảy', @LoaiNCC = 'HoNuoi',
        @SoDienThoai = '0918100002', @DiaChi = N'Xã Tân Duyệt, H. Đầm Dơi, Cà Mau',
        @SoTaiKhoan = '0121000889900', @NganHang = N'Vietcombank',
        @TrangThai = 1, @MaNCC_Out = @MaNCC_Out OUTPUT;

IF NOT EXISTS (SELECT 1 FROM dbo.NhaCungCap WHERE SoDienThoai = '0918100003')
    EXEC dbo.usp_LuuNhaCungCap
        @TenNCC = N'Thương Lái Cái Nước - Chị Ba', @LoaiNCC = 'ThuongLai',
        @SoDienThoai = '0918100003', @DiaChi = N'TT. Cái Nước, H. Cái Nước, Cà Mau',
        @SoTaiKhoan = '102870001122', @NganHang = N'VietinBank',
        @TrangThai = 1, @MaNCC_Out = @MaNCC_Out OUTPUT;

-- 7. Tạo Khách hàng (Chủ sở hữu tạo Đại lý / Nhà hàng; Nhân viên tạo Khách lẻ lưu SĐT)
DECLARE @MaKH_Out INT;

IF NOT EXISTS (SELECT 1 FROM dbo.KhachHang WHERE SoDienThoai = '0903200001')
    EXEC dbo.usp_LuuKhachHang_ChuSoHuu
        @TenKH = N'Nhà Hàng Hải Sản Biển Đông', @LoaiKhachHang = 'NhaHang',
        @SoDienThoai = '0903200001', @DiaChi = N'120 Nguyễn Văn Linh, Q.7, TP.HCM',
        @TrangThai = 1, @MaChuSoHuu = @MaAdmin, @MaKH_Out = @MaKH_Out OUTPUT;

IF NOT EXISTS (SELECT 1 FROM dbo.KhachHang WHERE SoDienThoai = '0903200002')
    EXEC dbo.usp_LuuKhachHang_ChuSoHuu
        @TenKH = N'Đại Lý Cua Miền Tây - Chợ Bình Điền', @LoaiKhachHang = 'DaiLy',
        @SoDienThoai = '0903200002', @DiaChi = N'Khu F Chợ Đầu Mối Bình Điền, Q.8, TP.HCM',
        @TrangThai = 1, @MaChuSoHuu = @MaAdmin, @MaKH_Out = @MaKH_Out OUTPUT;

IF NOT EXISTS (SELECT 1 FROM dbo.KhachHang WHERE SoDienThoai = '0903200003')
    EXEC dbo.usp_LuuKhachHang_ChuSoHuu
        @TenKH = N'Quán Lẩu Cua Đất Mũi', @LoaiKhachHang = 'NhaHang',
        @SoDienThoai = '0903200003', @DiaChi = N'45 Phan Xích Long, Q. Phú Nhuận, TP.HCM',
        @TrangThai = 1, @MaChuSoHuu = @MaAdmin, @MaKH_Out = @MaKH_Out OUTPUT;

IF NOT EXISTS (SELECT 1 FROM dbo.KhachHang WHERE SoDienThoai = '0903200004')
    EXEC dbo.usp_LuuKhachHang
        @TenKH = N'Anh Minh (Khách lẻ Q.7)', @LoaiKhachHang = 'KhachLe',
        @SoDienThoai = '0903200004', @DiaChi = N'Phú Mỹ Hưng, Q.7, TP.HCM',
        @TrangThai = 1, @MaKH_Out = @MaKH_Out OUTPUT;

-- 8. Nhập Tồn đầu kỳ qua SP chuẩn (chỉ chạy cho mặt hàng chưa từng phát sinh TheKho)
-- Ghi chú: CUA-COM-DB cố tình để 4.5kg (< ngưỡng 5.0kg) để hiển thị ngay trên vw_CanhBaoTonKho.
DECLARE @TonDauKy dbo.UDT_DieuChinhTon;

INSERT INTO @TonDauKy (MaMH, SoLuongBienDong, DonGiaVon)
SELECT v.MaMH, v.SoLuong, v.GiaVon
FROM (VALUES
    (@MaMH_ThitY1, CAST(40.000 AS DECIMAL(10,3)), CAST(360000 AS DECIMAL(18,0))),
    (@MaMH_ThitY2, CAST(35.000 AS DECIMAL(10,3)), CAST(280000 AS DECIMAL(18,0))),
    (@MaMH_ThitTu, CAST(25.000 AS DECIMAL(10,3)), CAST(210000 AS DECIMAL(18,0))),
    (@MaMH_GachL1, CAST(20.000 AS DECIMAL(10,3)), CAST(520000 AS DECIMAL(18,0))),
    (@MaMH_GachL2, CAST(18.000 AS DECIMAL(10,3)), CAST(420000 AS DECIMAL(18,0))),
    (@MaMH_ComDB,  CAST(4.500  AS DECIMAL(10,3)), CAST(650000 AS DECIMAL(18,0))),
    (@MaMH_TLThit, CAST(6.000  AS DECIMAL(10,3)), CAST(150000 AS DECIMAL(18,0)))
) v(MaMH, SoLuong, GiaVon)
WHERE NOT EXISTS (SELECT 1 FROM dbo.TheKho tk WHERE tk.MaMH = v.MaMH);

IF EXISTS (SELECT 1 FROM @TonDauKy)
BEGIN
    DECLARE @SoPhieuTDK VARCHAR(30);
    EXEC dbo.usp_DieuChinhTonKho_ChuSoHuu
        @LoaiDieuChinh = 'TonDauKy',
        @MaChuSoHuu    = @MaAdmin,
        @LyDo          = N'Nhập tồn đầu kỳ khai trương vựa cua biển Cà Mau',
        @ChiTiet       = @TonDauKy,
        @SoPhieu_Out   = @SoPhieuTDK OUTPUT;

    PRINT N'Đã khởi tạo tồn đầu kỳ thành công: ' + @SoPhieuTDK;
END
ELSE
BEGIN
    PRINT N'Dữ liệu tồn đầu kỳ đã tồn tại từ trước - bỏ qua bước nhập đầu kỳ.';
END

-- Kiểm tra nhanh trạng thái sạch sau seed (phải trả về 0 dòng)
SELECT N'KiemToanSauSeed_SoDongBatThuong' AS HangMuc, COUNT(*) AS GiaTri
FROM dbo.vw_KiemToan_SoDu;
GO
