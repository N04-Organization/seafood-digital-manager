USE QuanLyThuyHaiSan;
GO
SET NOCOUNT ON;
SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* ============================================================================
   BỘ KỊCH BẢN KIỂM THỬ LOGIC CSDL (25 TEST CASES TỰ ĐỘNG PASS / FAIL)
   - Điều kiện tiên quyết: Đã chạy lần lượt 01 -> 08 (bao gồm 07_seed_data.sql).
   - Lưu ý: Script tạo giao dịch test thực tế (kèm tạo & xóa 2 user test phân quyền),
     nên chạy trên DB dev/test. Cuối script có kiểm toán tổng thể vw_KiemToan_SoDu.
============================================================================ */

IF OBJECT_ID('tempdb..#TestResults') IS NOT NULL DROP TABLE #TestResults;
CREATE TABLE #TestResults (
    STT        INT IDENTITY(1,1) PRIMARY KEY,
    MaTest     VARCHAR(10)   NOT NULL,
    NhomTest   NVARCHAR(60)  NOT NULL,
    MoTa       NVARCHAR(200) NOT NULL,
    KetQua     VARCHAR(10)   NOT NULL, -- PASS / FAIL
    ChiTiet    NVARCHAR(400) NULL
);

DECLARE @MaAdmin       INT = (SELECT MaND  FROM dbo.NguoiDung  WHERE TenDangNhap = 'admin');
DECLARE @MaNV_BanHang  INT = (SELECT MaND  FROM dbo.NguoiDung  WHERE TenDangNhap = 'nv_banhang1');
DECLARE @MaNV_ThuMua   INT = (SELECT MaND  FROM dbo.NguoiDung  WHERE TenDangNhap = 'nv_thumua1');
DECLARE @MaNV_BiKhoa   INT = (SELECT MaND  FROM dbo.NguoiDung  WHERE TenDangNhap = 'nv_nghiviec');

DECLARE @MaMH_ThitY1   INT = (SELECT MaMH  FROM dbo.MatHang    WHERE MaSKU = 'CUA-THIT-Y1');
DECLARE @MaMH_ThitY2   INT = (SELECT MaMH  FROM dbo.MatHang    WHERE MaSKU = 'CUA-THIT-Y2');
DECLARE @MaMH_GachL1   INT = (SELECT MaMH  FROM dbo.MatHang    WHERE MaSKU = 'CUA-GACH-L1');
DECLARE @MaMH_TLThit   INT = (SELECT MaMH  FROM dbo.MatHang    WHERE MaSKU = 'CUA-TL-THIT');

DECLARE @MaNCC_NamCan  INT = (SELECT MaNCC FROM dbo.NhaCungCap WHERE SoDienThoai = '0918100001');
DECLARE @MaKH_VangLai  INT = (SELECT MaKH  FROM dbo.KhachHang  WHERE LaMacDinh = 1);
DECLARE @MaKH_NhaHang  INT = (SELECT MaKH  FROM dbo.KhachHang  WHERE SoDienThoai = '0903200001');
DECLARE @MaKH_DaiLy    INT = (SELECT MaKH  FROM dbo.KhachHang  WHERE SoDienThoai = '0903200002');
DECLARE @MaKH_LeQuen   INT = (SELECT MaKH  FROM dbo.KhachHang  WHERE SoDienThoai = '0903200004');

DECLARE @ErrNum INT, @ErrMsg NVARCHAR(400);

/* ============================================================================
   NHÓM 1: XÁC THỰC & BẢO VỆ TÀI KHOẢN (VĐ 6)
============================================================================ */

-- TC01: Sai mật khẩu 5 lần tự khóa tạm 15 phút; đăng nhập đúng thì reset về 0
BEGIN TRY
    DECLARE @i INT = 1;
    WHILE @i <= 5
    BEGIN
        EXEC dbo.usp_DangNhap_GhiNhanKetQua @MaND = @MaNV_BanHang, @ThanhCong = 0;
        SET @i += 1;
    END

    DECLARE @SoLanSai TINYINT, @KhoaDen DATETIME2(0);
    SELECT @SoLanSai = SoLanDangNhapSai, @KhoaDen = KhoaDenLuc FROM dbo.NguoiDung WHERE MaND = @MaNV_BanHang;

    EXEC dbo.usp_DangNhap_GhiNhanKetQua @MaND = @MaNV_BanHang, @ThanhCong = 1;

    DECLARE @SoLanSaiSau TINYINT, @KhoaDenSau DATETIME2(0);
    SELECT @SoLanSaiSau = SoLanDangNhapSai, @KhoaDenSau = KhoaDenLuc FROM dbo.NguoiDung WHERE MaND = @MaNV_BanHang;

    IF @SoLanSai = 5 AND @KhoaDen > SYSDATETIME() AND @SoLanSaiSau = 0 AND @KhoaDenSau IS NULL
        INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
        VALUES ('TC01', N'Auth & Tài khoản', N'Khóa tạm sau 5 lần sai và reset khi đúng', 'PASS', N'Khóa 15p & reset đúng');
    ELSE
        INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
        VALUES ('TC01', N'Auth & Tài khoản', N'Khóa tạm sau 5 lần sai và reset khi đúng', 'FAIL', N'Trạng thái đếm sai/khóa không khớp');
END TRY
BEGIN CATCH
    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC01', N'Auth & Tài khoản', N'Khóa tạm sau 5 lần sai và reset khi đúng', 'FAIL', ERROR_MESSAGE());
END CATCH

-- TC02: Chủ sở hữu tự hạ quyền chính mình -> phải bị chặn 50009 (VĐ 6)
SET @ErrNum = 0; SET @ErrMsg = NULL;
BEGIN TRY
    DECLARE @OutND INT;
    EXEC dbo.usp_LuuNguoiDung_ChuSoHuu
        @MaND = @MaAdmin, @TenDangNhap = 'admin', @HoTen = N'Chủ sở hữu hệ thống',
        @VaiTro = 'NhanVien', @TrangThai = 1, @MaChuSoHuu = @MaAdmin, @MaND_Out = @OutND OUTPUT;
END TRY
BEGIN CATCH
    SET @ErrNum = ERROR_NUMBER(); SET @ErrMsg = ERROR_MESSAGE();
END CATCH
INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
VALUES ('TC02', N'Auth & Tài khoản', N'Chặn Chủ sở hữu tự hạ quyền thành NhanVien (VĐ 6)',
        CASE WHEN @ErrNum = 50009 THEN 'PASS' ELSE 'FAIL' END,
        N'Err=' + CAST(@ErrNum AS NVARCHAR(10)) + N' - ' + ISNULL(@ErrMsg, N'Không báo lỗi'));

-- TC03: Tài khoản bị khóa (TrangThai = 0) cố lập phiếu thu mua / thu nợ -> phải bị chặn (VĐ 6)
DECLARE @ErrPTM INT = 0, @ErrPTN INT = 0, @ErrPCN INT = 0;
BEGIN TRY
    DECLARE @ctLock dbo.UDT_ChiTietThuMua, @idPtmLock BIGINT, @soPtmLock VARCHAR(30);
    INSERT INTO @ctLock VALUES (@MaMH_ThitY1, 1.000, 360000);
    EXEC dbo.usp_LapPhieuThuMua
        @MaNCC = @MaNCC_NamCan, @MaNV = @MaNV_BiKhoa, @DaThanhToan = 0, @HinhThucTT = 'GhiNo',
        @ChiTiet = @ctLock, @MaPTM_Out = @idPtmLock OUTPUT, @SoPhieu_Out = @soPtmLock OUTPUT;
END TRY BEGIN CATCH SET @ErrPTM = ERROR_NUMBER(); END CATCH

BEGIN TRY
    DECLARE @idPtLock BIGINT, @soPtLock VARCHAR(30);
    EXEC dbo.usp_LapPhieuThuNo
        @MaKH = @MaKH_NhaHang, @MaNV = @MaNV_BiKhoa, @SoTien = 100000, @HinhThucTT = 'TienMat',
        @MaPT_Out = @idPtLock OUTPUT, @SoPhieuThu_Out = @soPtLock OUTPUT;
END TRY BEGIN CATCH SET @ErrPTN = ERROR_NUMBER(); END CATCH

BEGIN TRY
    DECLARE @idPcLock BIGINT, @soPcLock VARCHAR(30);
    EXEC dbo.usp_LapPhieuChiTraNo
        @MaNCC = @MaNCC_NamCan, @MaNV = @MaNV_BiKhoa, @SoTien = 100000, @HinhThucTT = 'TienMat',
        @MaPC_Out = @idPcLock OUTPUT, @SoPhieuChi_Out = @soPcLock OUTPUT;
END TRY BEGIN CATCH SET @ErrPCN = ERROR_NUMBER(); END CATCH

INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
VALUES ('TC03', N'Auth & Tài khoản', N'Chặn NV bị khóa lập PTM / Thu nợ / Chi trả nợ (VĐ 6)',
        CASE WHEN @ErrPTM = 50116 AND @ErrPTN = 50118 AND @ErrPCN = 50119 THEN 'PASS' ELSE 'FAIL' END,
        N'PTM=' + CAST(@ErrPTM AS NVARCHAR(10)) + N', ThuNo=' + CAST(@ErrPTN AS NVARCHAR(10)) + N', ChiNo=' + CAST(@ErrPCN AS NVARCHAR(10)));

/* ============================================================================
   NHÓM 2: KHÁCH HÀNG & MẶT HÀNG (VĐ 1 & VĐ 3)
============================================================================ */

-- TC04: Nhân viên cố thêm DaiLy (50106), sửa NhaHang (50107), sửa Khách lẻ vãng lai (50011)
DECLARE @eKh1 INT = 0, @eKh2 INT = 0, @eKh3 INT = 0, @khTmp INT;
BEGIN TRY
    EXEC dbo.usp_LuuKhachHang @TenKH = N'Đại lý lậu', @LoaiKhachHang = 'DaiLy', @MaKH_Out = @khTmp OUTPUT;
END TRY BEGIN CATCH SET @eKh1 = ERROR_NUMBER(); END CATCH

BEGIN TRY
    EXEC dbo.usp_LuuKhachHang @MaKH = @MaKH_NhaHang, @TenKH = N'Đổi tên NH', @LoaiKhachHang = 'KhachLe', @MaKH_Out = @khTmp OUTPUT;
END TRY BEGIN CATCH SET @eKh2 = ERROR_NUMBER(); END CATCH

BEGIN TRY
    EXEC dbo.usp_LuuKhachHang @MaKH = @MaKH_VangLai, @TenKH = N'Đổi vãng lai', @LoaiKhachHang = 'KhachLe', @MaKH_Out = @khTmp OUTPUT;
END TRY BEGIN CATCH SET @eKh3 = ERROR_NUMBER(); END CATCH

INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
VALUES ('TC04', N'Khách hàng & Mặt hàng', N'Khóa NV thêm/sửa khách sỉ & khách mặc định (VĐ 1)',
        CASE WHEN @eKh1 = 50106 AND @eKh2 = 50107 AND @eKh3 = 50011 THEN 'PASS' ELSE 'FAIL' END,
        N'ThemSi=' + CAST(@eKh1 AS NVARCHAR(10)) + N', SuaNH=' + CAST(@eKh2 AS NVARCHAR(10)) + N', SuaMacDinh=' + CAST(@eKh3 AS NVARCHAR(10)));

-- TC05: Chủ sửa thông tin hành chính mặt hàng (VĐ 3) không ảnh hưởng tồn & giá
BEGIN TRY
    DECLARE @TonTruocSua DECIMAL(10,3), @GiaLeTruoc DECIMAL(18,0), @MaNhomY1 INT, @MaBeY1 INT;
    SELECT @TonTruocSua = SoLuongTon, @GiaLeTruoc = GiaBanLe, @MaNhomY1 = MaNhom, @MaBeY1 = MaBe
    FROM dbo.MatHang WHERE MaMH = @MaMH_ThitY1;

    EXEC dbo.usp_CapNhatMatHang_ChuSoHuu
        @MaMH = @MaMH_ThitY1, @MaSKU = 'CUA-THIT-Y1',
        @TenMH = N'Cua Thịt Y1 Cà Mau Loại Tuyển (3-4 con/kg)',
        @MaNhom = @MaNhomY1, @MaBe = @MaBeY1, @NguongTonToiThieu = 18.000,
        @TrangThai = 1, @MaChuSoHuu = @MaAdmin;

    DECLARE @TonSauSua DECIMAL(10,3), @GiaLeSau DECIMAL(18,0), @NguongSau DECIMAL(10,3);
    SELECT @TonSauSua = SoLuongTon, @GiaLeSau = GiaBanLe, @NguongSau = NguongTonToiThieu
    FROM dbo.MatHang WHERE MaMH = @MaMH_ThitY1;

    -- Khôi phục tên & ngưỡng cũ cho gọn
    EXEC dbo.usp_CapNhatMatHang_ChuSoHuu
        @MaMH = @MaMH_ThitY1, @MaSKU = 'CUA-THIT-Y1',
        @TenMH = N'Cua Thịt Y1 Cà Mau (3-4 con/kg)',
        @MaNhom = @MaNhomY1, @MaBe = @MaBeY1, @NguongTonToiThieu = 15.000,
        @TrangThai = 1, @MaChuSoHuu = @MaAdmin;

    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC05', N'Khách hàng & Mặt hàng', N'Chủ cập nhật thông tin hành chính MatHang (VĐ 3)',
            CASE WHEN @TonSauSua = @TonTruocSua AND @GiaLeSau = @GiaLeTruoc AND @NguongSau = 18.000 THEN 'PASS' ELSE 'FAIL' END,
            N'Ngưỡng mới=18kg, tồn & giá không đổi');
END TRY
BEGIN CATCH
    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC05', N'Khách hàng & Mặt hàng', N'Chủ cập nhật thông tin hành chính MatHang (VĐ 3)', 'FAIL', ERROR_MESSAGE());
END CATCH

-- TC06: Chủ cập nhật bảng giá -> ghi thêm lịch sử vào LichSuBangGia
BEGIN TRY
    DECLARE @CntLSG_Truoc INT = (SELECT COUNT(*) FROM dbo.LichSuBangGia WHERE MaMH = @MaMH_GachL1);
    EXEC dbo.usp_CapNhatBangGia_ChuSoHuu
        @MaMH = @MaMH_GachL1, @GiaThuMua = 530000, @GiaBanSi = 630000, @GiaBanLe = 710000, @MaChuSoHuu = @MaAdmin;
    DECLARE @CntLSG_Sau INT = (SELECT COUNT(*) FROM dbo.LichSuBangGia WHERE MaMH = @MaMH_GachL1);

    -- Đưa về giá niêm yết chuẩn 520/620/700
    EXEC dbo.usp_CapNhatBangGia_ChuSoHuu
        @MaMH = @MaMH_GachL1, @GiaThuMua = 520000, @GiaBanSi = 620000, @GiaBanLe = 700000, @MaChuSoHuu = @MaAdmin;

    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC06', N'Khách hàng & Mặt hàng', N'Cập nhật bảng giá tự động lưu LichSuBangGia',
            CASE WHEN @CntLSG_Sau = @CntLSG_Truoc + 1 THEN 'PASS' ELSE 'FAIL' END,
            N'Số dòng lịch sử tăng đúng (+1)');
END TRY
BEGIN CATCH
    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC06', N'Khách hàng & Mặt hàng', N'Cập nhật bảng giá tự động lưu LichSuBangGia', 'FAIL', ERROR_MESSAGE());
END CATCH

/* ============================================================================
   NHÓM 3: THU MUA, GIÁ VỐN BÌNH QUÂN GIA QUYỀN & HỦY PHIẾU THU MUA
============================================================================ */

-- TC07: Lập PTM mua 10kg CUA-THIT-Y1 giá 410k (tổng 4.1tr, trả 2tr tiền mặt, nợ 2.1tr)
-- Kiểm tra giá vốn bình quân: (40*360k + 10*410k)/50 = 370k
DECLARE @MaPTM_Test BIGINT, @SoPTM_Test VARCHAR(30);
DECLARE @TonY1_BanDau DECIMAL(10,3) = (SELECT SoLuongTon FROM dbo.MatHang WHERE MaMH = @MaMH_ThitY1);
DECLARE @GVY1_BanDau  DECIMAL(18,0) = (SELECT GiaVonBinhQuan FROM dbo.MatHang WHERE MaMH = @MaMH_ThitY1);
DECLARE @NoNCC_BanDau DECIMAL(18,0) = (SELECT DuNoPhaiTra FROM dbo.NhaCungCap WHERE MaNCC = @MaNCC_NamCan);

BEGIN TRY
    DECLARE @ctMua dbo.UDT_ChiTietThuMua;
    INSERT INTO @ctMua VALUES (@MaMH_ThitY1, 10.000, 410000);

    EXEC dbo.usp_LapPhieuThuMua
        @MaNCC = @MaNCC_NamCan, @MaNV = @MaNV_ThuMua,
        @DaThanhToan = 2000000, @HinhThucTT = 'TienMat',
        @GhiChu = N'Test nhập cua Năm Căn', @ChiTiet = @ctMua,
        @MaPTM_Out = @MaPTM_Test OUTPUT, @SoPhieu_Out = @SoPTM_Test OUTPUT;

    DECLARE @TonSauMua DECIMAL(10,3), @GVSauMua DECIMAL(18,0), @NoNCCSauMua DECIMAL(18,0);
    SELECT @TonSauMua = SoLuongTon, @GVSauMua = GiaVonBinhQuan FROM dbo.MatHang WHERE MaMH = @MaMH_ThitY1;
    SELECT @NoNCCSauMua = DuNoPhaiTra FROM dbo.NhaCungCap WHERE MaNCC = @MaNCC_NamCan;

    DECLARE @GVKyVong DECIMAL(18,0) = CAST(ROUND(((@TonY1_BanDau * @GVY1_BanDau) + 4100000) / (@TonY1_BanDau + 10.000), 0) AS DECIMAL(18,0));

    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC07', N'Thu mua & Kho', N'Lập PTM tính đúng giá vốn bình quân & công nợ NCC',
            CASE WHEN @TonSauMua = @TonY1_BanDau + 10.000 AND @GVSauMua = @GVKyVong AND @NoNCCSauMua = @NoNCC_BanDau + 2100000 THEN 'PASS' ELSE 'FAIL' END,
            N'SoPTM=' + @SoPTM_Test + N', Ton=' + CAST(@TonSauMua AS NVARCHAR(20)) + N', GV=' + CAST(@GVSauMua AS NVARCHAR(20)));
END TRY
BEGIN CATCH
    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC07', N'Thu mua & Kho', N'Lập PTM tính đúng giá vốn bình quân & công nợ NCC', 'FAIL', ERROR_MESSAGE());
END CATCH

-- TC08: Hủy PTM vừa lập -> tồn, giá vốn, nợ NCC hoàn về đúng số ban đầu & PhieuChi tự hủy
BEGIN TRY
    EXEC dbo.usp_HuyPhieuThuMua_ChuSoHuu
        @MaPTM = @MaPTM_Test, @MaChuSoHuu = @MaAdmin, @LyDoHuy = N'Test hủy phiếu thu mua nhập nhầm cân';

    DECLARE @TonSauHuy DECIMAL(10,3), @GVSauHuy DECIMAL(18,0), @NoSauHuy DECIMAL(18,0), @TT_PC TINYINT;
    SELECT @TonSauHuy = SoLuongTon, @GVSauHuy = GiaVonBinhQuan FROM dbo.MatHang WHERE MaMH = @MaMH_ThitY1;
    SELECT @NoSauHuy = DuNoPhaiTra FROM dbo.NhaCungCap WHERE MaNCC = @MaNCC_NamCan;
    SELECT TOP 1 @TT_PC = TrangThai FROM dbo.PhieuChi WHERE MaPTM = @MaPTM_Test;

    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC08', N'Thu mua & Kho', N'Hủy PTM hoàn nguyên tồn, giá vốn, nợ NCC & hủy Phiếu chi',
            CASE WHEN @TonSauHuy = @TonY1_BanDau AND @GVSauHuy = @GVY1_BanDau AND @NoSauHuy = @NoNCC_BanDau AND @TT_PC = 2 THEN 'PASS' ELSE 'FAIL' END,
            N'Ton=' + CAST(@TonSauHuy AS NVARCHAR(20)) + N', GV=' + CAST(@GVSauHuy AS NVARCHAR(20)) + N', TT_PC=' + CAST(ISNULL(@TT_PC,0) AS NVARCHAR(5)));
END TRY
BEGIN CATCH
    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC08', N'Thu mua & Kho', N'Hủy PTM hoàn nguyên tồn, giá vốn, nợ NCC & hủy Phiếu chi', 'FAIL', ERROR_MESSAGE());
END CATCH

/* ============================================================================
   NHÓM 4: BÁN LẺ POS & TỰ ĐỘNG GIẢM GIÁ % TRÊN THÀNH TIỀN THEO NGƯỠNG NHÓM HÀNG
============================================================================ */

-- TC09: Khách lẻ mua 3kg Y1 + 2.5kg Y2 = 5.5kg nhóm Cua Thịt (>= 5kg) -> giữ nguyên GiaLe & tự động giảm 10% thành tiền từng dòng!
-- Kỳ vọng: Y1 = 1,470,000 - 147,000 = 1,323,000; Y2 = 975,000 - 97,500 = 877,500; Tổng = 2,200,500; cả 2 dòng LoaiGiaApDung = 'GiaLe', PhanTramGiamGia = 10
DECLARE @MaHD_Le BIGINT, @SoHD_Le VARCHAR(30);
BEGIN TRY
    UPDATE dbo.NhomHang SET PhanTramGiamGia = 10 WHERE MaNhom = @MaNhom_Thit;

    DECLARE @ctBanLe dbo.UDT_ChiTietBanHang;
    INSERT INTO @ctBanLe (MaMH, SoLuong) VALUES (@MaMH_ThitY1, 3.000), (@MaMH_ThitY2, 2.500);

    EXEC dbo.usp_LapHoaDonBanHang
        @MaKH = @MaKH_VangLai, @MaNV = @MaNV_BanHang,
        @GiaoNgayTaiQuay = 1, @DaThanhToan = 2200500, @HinhThucTT = 'TienMat',
        @GhiChu = N'Test khách lẻ đạt ngưỡng giảm 10% nhóm Cua Thịt',
        @ChiTiet = @ctBanLe, @MaHD_Out = @MaHD_Le OUTPUT, @SoHoaDon_Out = @SoHD_Le OUTPUT;

    DECLARE @TongHDLe DECIMAL(18,0), @SoDongGiaLeGiam10 INT;
    SELECT @TongHDLe = TongTien FROM dbo.HoaDon WHERE MaHD = @MaHD_Le;
    SELECT @SoDongGiaLeGiam10 = COUNT(*) FROM dbo.ChiTietHoaDon
    WHERE MaHD = @MaHD_Le AND LoaiGiaApDung = 'GiaLe' AND PhanTramGiamGia = 10;

    -- Nhân viên cố tình gửi % ghi đè khác mức tự động -> bị chặn 50057
    DECLARE @ErrStaffGiam INT = 0, @idGiamTmp BIGINT, @soGiamTmp VARCHAR(30);
    DECLARE @ctStaffOverride dbo.UDT_ChiTietBanHang;
    INSERT INTO @ctStaffOverride (MaMH, SoLuong, PhanTramGiamGia) VALUES (@MaMH_ThitY1, 1.000, 20.00);
    BEGIN TRY
        EXEC dbo.usp_LapHoaDonBanHang
            @MaKH = @MaKH_VangLai, @MaNV = @MaNV_BanHang, @GiaoNgayTaiQuay = 1,
            @DaThanhToan = 392000, @HinhThucTT = 'TienMat', @ChiTiet = @ctStaffOverride,
            @MaHD_Out = @idGiamTmp OUTPUT, @SoHoaDon_Out = @soGiamTmp OUTPUT;
    END TRY BEGIN CATCH SET @ErrStaffGiam = ERROR_NUMBER(); END CATCH

    -- Đơn sỉ truyền % giảm > 0 -> bị chặn 50121
    DECLARE @ErrSiGiam INT = 0;
    DECLARE @ctSiGiam dbo.UDT_ChiTietBanHang;
    INSERT INTO @ctSiGiam (MaMH, SoLuong, PhanTramGiamGia) VALUES (@MaMH_ThitY1, 1.000, 5.00);
    BEGIN TRY
        EXEC dbo.usp_LapHoaDonBanHang
            @MaKH = @MaKH_DaiLy, @MaNV = @MaAdmin, @GiaoNgayTaiQuay = 1,
            @DaThanhToan = 0, @HinhThucTT = 'GhiNo', @ChiTiet = @ctSiGiam,
            @MaHD_Out = @idGiamTmp OUTPUT, @SoHoaDon_Out = @soGiamTmp OUTPUT;
    END TRY BEGIN CATCH SET @ErrSiGiam = ERROR_NUMBER(); END CATCH

    UPDATE dbo.NhomHang SET PhanTramGiamGia = 0 WHERE MaNhom = @MaNhom_Thit;

    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC09', N'Bán lẻ POS', N'Khách lẻ đạt 5kg giữ GiaLe, tự giảm 10%; chặn NV sửa tay (50057) & sỉ (50121)',
            CASE WHEN @TongHDLe = 2200500 AND @SoDongGiaLeGiam10 = 2 AND @ErrStaffGiam = 50057 AND @ErrSiGiam = 50121 THEN 'PASS' ELSE 'FAIL' END,
            N'SoHD=' + @SoHD_Le + N', TongTien=' + CAST(@TongHDLe AS NVARCHAR(20)) + N', DongGiaLe10=' + CAST(@SoDongGiaLeGiam10 AS NVARCHAR(5))
            + N', ErrStaff=' + CAST(@ErrStaffGiam AS NVARCHAR(10)) + N', ErrSi=' + CAST(@ErrSiGiam AS NVARCHAR(10)));
END TRY
BEGIN CATCH
    UPDATE dbo.NhomHang SET PhanTramGiamGia = 0 WHERE MaNhom = @MaNhom_Thit;
    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC09', N'Bán lẻ POS', N'Khách lẻ đạt 5kg giữ GiaLe, tự giảm 10%; chặn NV sửa tay (50057) & sỉ (50121)', 'FAIL', ERROR_MESSAGE());
END CATCH

-- TC10: Khách lẻ thanh toán thiếu -> bị chặn 50050
SET @ErrNum = 0;
BEGIN TRY
    DECLARE @ctLeNo dbo.UDT_ChiTietBanHang, @idTmp BIGINT, @soTmp VARCHAR(30);
    INSERT INTO @ctLeNo (MaMH, SoLuong) VALUES (@MaMH_ThitY1, 1.000);
    EXEC dbo.usp_LapHoaDonBanHang
        @MaKH = @MaKH_LeQuen, @MaNV = @MaNV_BanHang, @GiaoNgayTaiQuay = 1,
        @DaThanhToan = 100000, @HinhThucTT = 'TienMat', @ChiTiet = @ctLeNo,
        @MaHD_Out = @idTmp OUTPUT, @SoHoaDon_Out = @soTmp OUTPUT;
END TRY BEGIN CATCH SET @ErrNum = ERROR_NUMBER(); END CATCH
INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
VALUES ('TC10', N'Bán lẻ POS', N'Chặn Khách lẻ ghi nợ / trả thiếu (50050)',
        CASE WHEN @ErrNum = 50050 THEN 'PASS' ELSE 'FAIL' END, N'Err=' + CAST(@ErrNum AS NVARCHAR(10)));

-- TC11: Bán vượt tồn kho -> bị chặn 50052 (dùng Đại lý GhiNo để qua bước kiểm tra thanh toán và chạm đúng chốt tồn kho)
SET @ErrNum = 0;
BEGIN TRY
    DECLARE @ctQuaTon dbo.UDT_ChiTietBanHang;
    INSERT INTO @ctQuaTon (MaMH, SoLuong) VALUES (@MaMH_ThitY1, 9999.000);
    EXEC dbo.usp_LapHoaDonBanHang
        @MaKH = @MaKH_DaiLy, @MaNV = @MaNV_BanHang, @GiaoNgayTaiQuay = 1,
        @DaThanhToan = 0, @HinhThucTT = 'GhiNo', @ChiTiet = @ctQuaTon,
        @MaHD_Out = @idTmp OUTPUT, @SoHoaDon_Out = @soTmp OUTPUT;
END TRY BEGIN CATCH SET @ErrNum = ERROR_NUMBER(); END CATCH
INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
VALUES ('TC11', N'Bán lẻ POS', N'Chặn xuất bán vượt tồn kho hiện tại (50052)',
        CASE WHEN @ErrNum = 50052 THEN 'PASS' ELSE 'FAIL' END, N'Err=' + CAST(@ErrNum AS NVARCHAR(10)));

/* ============================================================================
   NHÓM 5: LUỒNG ĐƠN SỈ MAKER-CHECKER (GIAO -> TỪ CHỐI -> NGHIỆM THU -> DUYỆT HOÀN)
   Bao phủ trực tiếp VĐ 1, VĐ 8 & VĐ 9
============================================================================ */

-- TC12: Xuất đơn sỉ đi giao cho Nhà hàng (10kg Y1 + 3kg TL-THIT), nghiệm thu sai -> Chủ từ chối
DECLARE @MaHD_Si BIGINT, @SoHD_Si VARCHAR(30), @MaCT_Y1 BIGINT, @MaCT_TL BIGINT;
BEGIN TRY
    DECLARE @ctSi dbo.UDT_ChiTietBanHang;
    INSERT INTO @ctSi (MaMH, SoLuong) VALUES (@MaMH_ThitY1, 10.000), (@MaMH_TLThit, 3.000);

    EXEC dbo.usp_LapHoaDonBanHang
        @MaKH = @MaKH_NhaHang, @MaNV = @MaNV_BanHang,
        @GiaoNgayTaiQuay = 0, @NguoiGiaoHang = N'Anh Tám Shipper',
        @DaThanhToan = 0, @HinhThucTT = NULL,
        @GhiChu = N'Đơn sỉ giao sáng Nhà hàng Biển Đông',
        @ChiTiet = @ctSi, @MaHD_Out = @MaHD_Si OUTPUT, @SoHoaDon_Out = @SoHD_Si OUTPUT;

    SELECT @MaCT_Y1 = MaCTHD FROM dbo.ChiTietHoaDon WHERE MaHD = @MaHD_Si AND MaMH = @MaMH_ThitY1;
    SELECT @MaCT_TL = MaCTHD FROM dbo.ChiTietHoaDon WHERE MaHD = @MaHD_Si AND MaMH = @MaMH_TLThit;

    -- Nhân viên nghiệm thu sai lần 1 (nhập lố số hoàn) -> trạng thái 2
    DECLARE @kqSai dbo.UDT_NghiemThuChiTiet;
    INSERT INTO @kqSai VALUES (@MaCT_Y1, 5.000), (@MaCT_TL, 3.000);
    EXEC dbo.usp_NghiemThuDonSi
        @MaHD = @MaHD_Si, @MaNVNghiemThu = @MaNV_BanHang,
        @SoTienKhachGui = 500000, @HinhThucTT = 'TienMat',
        @GhiChu = N'Lần 1 nhập nhầm cân hoàn', @KetQuaGiao = @kqSai;

    -- Chủ từ chối nghiệm thu -> đơn quay về trạng thái 1 & lưu TU_CHOI trong LichSuNghiemThu
    EXEC dbo.usp_TuChoiNghiemThuDonSi_ChuSoHuu
        @MaHD = @MaHD_Si, @MaChuSoHuu = @MaAdmin, @LyDoTuChoi = N'Cân sai trọng lượng cua hoàn, cân lại!';

    DECLARE @TT_SauTC TINYINT, @SLNhanReset DECIMAL(10,3), @CntTuChoi INT;
    SELECT @TT_SauTC = TrangThai FROM dbo.HoaDon WHERE MaHD = @MaHD_Si;
    SELECT @SLNhanReset = SoLuongThucNhan FROM dbo.ChiTietHoaDon WHERE MaCTHD = @MaCT_Y1;
    SELECT @CntTuChoi = COUNT(*) FROM dbo.LichSuNghiemThu WHERE MaHD = @MaHD_Si AND HanhDong = 'TU_CHOI';

    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC12', N'Đơn sỉ Maker-Checker', N'Xuất giao -> Nghiệm thu -> Chủ từ chối reset trạng thái 1',
            CASE WHEN @TT_SauTC = 1 AND @SLNhanReset = 10.000 AND @CntTuChoi = 1 THEN 'PASS' ELSE 'FAIL' END,
            N'SoHD=' + @SoHD_Si + N', TT=' + CAST(@TT_SauTC AS NVARCHAR(5)) + N', ResetNhan=' + CAST(@SLNhanReset AS NVARCHAR(10)));
END TRY
BEGIN CATCH
    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC12', N'Đơn sỉ Maker-Checker', N'Xuất giao -> Nghiệm thu -> Chủ từ chối reset trạng thái 1', 'FAIL', ERROR_MESSAGE());
END CATCH

-- TC13: Nhân viên nghiệm thu lại lần 2 (Y1 nhận 6/10 -> hoàn 4kg; TL nhận 2/3 -> hoàn 1kg; tạm thu 1,000,000 tiền mặt)
-- Kiểm tra vw_SoQuyTienMat_Ngay hiện đúng TienMatTamGiuChoDuyet (VĐ 9)
BEGIN TRY
    DECLARE @kqDung dbo.UDT_NghiemThuChiTiet;
    INSERT INTO @kqDung VALUES (@MaCT_Y1, 6.000), (@MaCT_TL, 2.000);

    EXEC dbo.usp_NghiemThuDonSi
        @MaHD = @MaHD_Si, @MaNVNghiemThu = @MaNV_BanHang,
        @SoTienKhachGui = 1000000, @HinhThucTT = 'TienMat',
        @GhiChu = N'Khách nhận 6kg Y1 + 2kg TL, hoàn 4kg Y1 & 1kg TL', @KetQuaGiao = @kqDung;

    DECLARE @TamGiuHomNay DECIMAL(18,0) = (
        SELECT ISNULL(TienMatTamGiuChoDuyet, 0) FROM dbo.vw_SoQuyTienMat_Ngay WHERE Ngay = CAST(SYSDATETIME() AS DATE)
    );
    DECLARE @CoTrongHangDoi INT = (SELECT COUNT(*) FROM dbo.vw_HoaDon_ChoXuLy WHERE MaHD = @MaHD_Si AND TrangThai = 2);

    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC13', N'Đơn sỉ Maker-Checker', N'Nghiệm thu có hoàn hàng -> lên hàng đợi & sổ quỹ tạm giữ (VĐ 9)',
            CASE WHEN @CoTrongHangDoi = 1 AND @TamGiuHomNay >= 1000000 THEN 'PASS' ELSE 'FAIL' END,
            N'TamGiuHomNay=' + CAST(@TamGiuHomNay AS NVARCHAR(20)));
END TRY
BEGIN CATCH
    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC13', N'Đơn sỉ Maker-Checker', N'Nghiệm thu có hoàn hàng -> lên hàng đợi & sổ quỹ tạm giữ (VĐ 9)', 'FAIL', ERROR_MESSAGE());
END CATCH

-- TC14: Chủ duyệt hoàn hàng đủ cả 3 hướng + kiểm chứng VĐ 8 (CUA-TL-THIT nhận cả HOAN_NHAP_GOC lẫn HOAN_CHUYEN_MA)
-- Y1 hoàn 4kg = 1.5kg nhập gốc (1) + 1.5kg chuyển mã sang TL-THIT (2) + 1.0kg chết hủy bỏ (3)
-- TL-THIT hoàn 1kg = 1.0kg nhập gốc (1)
-- TongTien thực nhận = 6*430,000 + 2*180,000 = 2,580,000 + 360,000 = 2,940,000; chốt thu 1,000,000 -> ConNo = 1,940,000
BEGIN TRY
    DECLARE @NoNH_Truoc DECIMAL(18,0) = (SELECT DuNoPhaiThu FROM dbo.KhachHang WHERE MaKH = @MaKH_NhaHang);

    DECLARE @xlHoan dbo.UDT_XuLyHangHoan;
    INSERT INTO @xlHoan (MaCTHD, SoLuong, HuongXuLy, MaMHDich, GhiChu) VALUES
        (@MaCT_Y1, 1.500, 1, NULL,         N'Cua Y1 còn khỏe thả lại bể 1'),
        (@MaCT_Y1, 1.500, 2, @MaMH_TLThit, N'Cua Y1 yếu chuyển mã thanh lý'),
        (@MaCT_Y1, 1.000, 3, NULL,         N'Cua Y1 chết trên đường giao -> hủy bỏ'),
        (@MaCT_TL, 1.000, 1, NULL,         N'Cua thanh lý còn dùng được nhập lại bể 4');

    EXEC dbo.usp_DuyetHoanHangDonSi_ChuSoHuu
        @MaHD = @MaHD_Si, @MaNguoiDuyet = @MaAdmin,
        @DaThanhToanChot = NULL, @HinhThucTTChot = NULL,
        @GhiChuDuyet = N'Chủ duyệt hoàn 3 hướng', @DanhSachXuLy = @xlHoan;

    DECLARE @CntTL_NhapGoc   INT = (SELECT COUNT(*) FROM dbo.TheKho WHERE SoChungTu = @SoHD_Si AND MaMH = @MaMH_TLThit AND LoaiGiaoDich = 'HOAN_NHAP_GOC'  AND SoLuongBienDong = 1.000);
    DECLARE @CntTL_ChuyenMa  INT = (SELECT COUNT(*) FROM dbo.TheKho WHERE SoChungTu = @SoHD_Si AND MaMH = @MaMH_TLThit AND LoaiGiaoDich = 'HOAN_CHUYEN_MA' AND SoLuongBienDong = 1.500);
    DECLARE @NoNH_Sau        DECIMAL(18,0) = (SELECT DuNoPhaiThu FROM dbo.KhachHang WHERE MaKH = @MaKH_NhaHang);
    DECLARE @TongThietHai    DECIMAL(18,0) = (SELECT SUM(GiaTriThietHai) FROM dbo.XuLyHangHoan WHERE MaCTHD IN (@MaCT_Y1, @MaCT_TL));
    -- Thiệt hại kỳ vọng: 1.5*(360k-150k) + 1.0*360k = 315,000 + 360,000 = 675,000

    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC14', N'Đơn sỉ Maker-Checker', N'Duyệt hoàn 3 hướng tách đủ 2 dòng TheKho cho TL-THIT (VĐ 8)',
            CASE WHEN @CntTL_NhapGoc = 1 AND @CntTL_ChuyenMa = 1 AND @NoNH_Sau = @NoNH_Truoc + 1940000 AND @TongThietHai = 675000 THEN 'PASS' ELSE 'FAIL' END,
            N'NhapGoc=' + CAST(@CntTL_NhapGoc AS NVARCHAR(5)) + N', ChuyenMa=' + CAST(@CntTL_ChuyenMa AS NVARCHAR(5)) + N', NoMoi=' + CAST(@NoNH_Sau AS NVARCHAR(20)) + N', ThietHai=' + CAST(@TongThietHai AS NVARCHAR(20)));
END TRY
BEGIN CATCH
    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC14', N'Đơn sỉ Maker-Checker', N'Duyệt hoàn 3 hướng tách đủ 2 dòng TheKho cho TL-THIT (VĐ 8)', 'FAIL', ERROR_MESSAGE());
END CATCH

-- TC15: Chủ cố chuyển Nhà hàng (đã có hóa đơn/công nợ) sang KhachLe -> phải bị chặn 50110 (VĐ 1)
SET @ErrNum = 0;
BEGIN TRY
    EXEC dbo.usp_LuuKhachHang_ChuSoHuu
        @MaKH = @MaKH_NhaHang, @TenKH = N'Nhà Hàng Hải Sản Biển Đông',
        @LoaiKhachHang = 'KhachLe', @SoDienThoai = '0903200001',
        @TrangThai = 1, @MaChuSoHuu = @MaAdmin, @MaKH_Out = @khTmp OUTPUT;
END TRY BEGIN CATCH SET @ErrNum = ERROR_NUMBER(); END CATCH
INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
VALUES ('TC15', N'Khách hàng & Mặt hàng', N'Chặn Chủ đổi NhaHang đã có giao dịch sang KhachLe (VĐ 1)',
        CASE WHEN @ErrNum = 50110 THEN 'PASS' ELSE 'FAIL' END, N'Err=' + CAST(@ErrNum AS NVARCHAR(10)));

/* ============================================================================
   NHÓM 6: ĐIỀU CHỈNH TỒN KHO, CHUYỂN MÃ THANH LÝ TẠI BỂ & BÁO CÁO P&L
============================================================================ */

-- TC16: Cố nhập lại TonDauKy cho mặt hàng đã có lịch sử TheKho -> bị chặn 50077
SET @ErrNum = 0;
BEGIN TRY
    DECLARE @ctTDKLai dbo.UDT_DieuChinhTon, @soDctTmp VARCHAR(30);
    INSERT INTO @ctTDKLai VALUES (@MaMH_ThitY1, 5.000, 360000);
    EXEC dbo.usp_DieuChinhTonKho_ChuSoHuu
        @LoaiDieuChinh = 'TonDauKy', @MaChuSoHuu = @MaAdmin,
        @LyDo = N'Thử nhập lại tồn đầu kỳ', @ChiTiet = @ctTDKLai, @SoPhieu_Out = @soDctTmp OUTPUT;
END TRY BEGIN CATCH SET @ErrNum = ERROR_NUMBER(); END CATCH
INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
VALUES ('TC16', N'Kho & P&L', N'Chặn nhập lại TonDauKy khi đã có TheKho (50077)',
        CASE WHEN @ErrNum = 50077 THEN 'PASS' ELSE 'FAIL' END, N'Err=' + CAST(@ErrNum AS NVARCHAR(10)));

-- TC17: Kiểm kê thiếu 1kg CUA-THIT-Y2 & Chuyển 2kg CUA-THIT-Y1 yếu sang CUA-TL-THIT -> lên vw_BaoCao_PnL_TheoNgay
BEGIN TRY
    DECLARE @ctKK dbo.UDT_DieuChinhTon, @soKK VARCHAR(30), @soCM VARCHAR(30);
    INSERT INTO @ctKK VALUES (@MaMH_ThitY2, -1.000, NULL); -- Thiệt hại 280,000

    EXEC dbo.usp_DieuChinhTonKho_ChuSoHuu
        @LoaiDieuChinh = 'KiemKe', @MaChuSoHuu = @MaAdmin,
        @LyDo = N'Kiểm kê cuối ngày cua Y2 chết 1kg tại bể', @ChiTiet = @ctKK, @SoPhieu_Out = @soKK OUTPUT;

    EXEC dbo.usp_ChuyenMaThanhLy_ChuSoHuu
        @MaMHGoc = @MaMH_ThitY1, @MaMHDich = @MaMH_TLThit, @SoLuong = 2.000,
        @MaChuSoHuu = @MaAdmin, @LyDo = N'Cua Y1 yếu rụng càng chuyển thanh lý', @SoPhieu_Out = @soCM OUTPUT;
    -- Thiệt hại chuyển mã: 2 * (360k - 150k) = 420,000 -> Tổng ThietHaiDieuChinhBe >= 700,000

    DECLARE @ThietHaiBe DECIMAL(18,0) = (
        SELECT ISNULL(ThietHaiDieuChinhBe, 0) FROM dbo.vw_BaoCao_PnL_TheoNgay WHERE Ngay = CAST(SYSDATETIME() AS DATE)
    );

    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC17', N'Kho & P&L', N'Kiểm kê thiếu & Chuyển mã thanh lý ghi nhận đúng P&L',
            CASE WHEN @ThietHaiBe >= 700000 THEN 'PASS' ELSE 'FAIL' END,
            N'SoKK=' + @soKK + N', SoCM=' + @soCM + N', ThietHaiBe=' + CAST(@ThietHaiBe AS NVARCHAR(20)));
END TRY
BEGIN CATCH
    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC17', N'Kho & P&L', N'Kiểm kê thiếu & Chuyển mã thanh lý ghi nhận đúng P&L', 'FAIL', ERROR_MESSAGE());
END CATCH

/* ============================================================================
   NHÓM 7: CÔNG NỢ 2 CHIỀU, ĐỐI SOÁT VIETQR, HỦY PHIẾU THU/CHI & HỦY HÓA ĐƠN
============================================================================ */

-- TC18: Thu nợ bằng VietQR -> lên vw_VietQR_ChuaDoiSoat -> Chủ xác nhận sao kê -> hết chờ đối soát
DECLARE @MaPT_VietQR BIGINT, @SoPT_VietQR VARCHAR(30);
BEGIN TRY
    EXEC dbo.usp_LapPhieuThuNo
        @MaKH = @MaKH_NhaHang, @MaNV = @MaNV_BanHang,
        @SoTien = 940000, @HinhThucTT = 'VietQR',
        @GhiChu = N'Nhà hàng chuyển khoản trả bớt công nợ',
        @MaPT_Out = @MaPT_VietQR OUTPUT, @SoPhieuThu_Out = @SoPT_VietQR OUTPUT;

    DECLARE @ChuaDoiSoat_Truoc INT = (SELECT COUNT(*) FROM dbo.vw_VietQR_ChuaDoiSoat WHERE MaPT = @MaPT_VietQR);

    EXEC dbo.usp_XacNhanSaoKeVietQR_ChuSoHuu @MaPT = @MaPT_VietQR, @MaChuSoHuu = @MaAdmin;

    DECLARE @ChuaDoiSoat_Sau INT = (SELECT COUNT(*) FROM dbo.vw_VietQR_ChuaDoiSoat WHERE MaPT = @MaPT_VietQR);

    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC18', N'Công nợ & Dòng tiền', N'Thu nợ VietQR & Chủ đối chiếu xác nhận sao kê',
            CASE WHEN @ChuaDoiSoat_Truoc = 1 AND @ChuaDoiSoat_Sau = 0 THEN 'PASS' ELSE 'FAIL' END,
            N'SoPT=' + @SoPT_VietQR + N', Truoc=' + CAST(@ChuaDoiSoat_Truoc AS NVARCHAR(5)) + N', Sau=' + CAST(@ChuaDoiSoat_Sau AS NVARCHAR(5)));
END TRY
BEGIN CATCH
    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC18', N'Công nợ & Dòng tiền', N'Thu nợ VietQR & Chủ đối chiếu xác nhận sao kê', 'FAIL', ERROR_MESSAGE());
END CATCH

-- TC19: Hủy phiếu thu nợ độc lập thành công; thử hủy phiếu thu gắn MaHD bị chặn 50100
BEGIN TRY
    DECLARE @NoTruocHuyPT DECIMAL(18,0) = (SELECT DuNoPhaiThu FROM dbo.KhachHang WHERE MaKH = @MaKH_NhaHang);

    EXEC dbo.usp_HuyPhieuThuChi_ChuSoHuu
        @LoaiPhieu = 'PhieuThu', @MaPhieu = @MaPT_VietQR,
        @MaChuSoHuu = @MaAdmin, @LyDoHuy = N'Test hủy phiếu thu nợ độc lập';

    DECLARE @NoSauHuyPT DECIMAL(18,0) = (SELECT DuNoPhaiThu FROM dbo.KhachHang WHERE MaKH = @MaKH_NhaHang);

    DECLARE @MaPT_GanHD BIGINT = (SELECT TOP 1 MaPT FROM dbo.PhieuThu WHERE MaHD = @MaHD_Si AND TrangThai = 1);
    SET @ErrNum = 0;
    BEGIN TRY
        EXEC dbo.usp_HuyPhieuThuChi_ChuSoHuu
            @LoaiPhieu = 'PhieuThu', @MaPhieu = @MaPT_GanHD,
            @MaChuSoHuu = @MaAdmin, @LyDoHuy = N'Thử hủy phiếu thu gắn hóa đơn';
    END TRY BEGIN CATCH SET @ErrNum = ERROR_NUMBER(); END CATCH

    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC19', N'Công nợ & Dòng tiền', N'Hủy PT độc lập tăng lại nợ & chặn hủy PT gắn Hóa đơn (50100)',
            CASE WHEN @NoSauHuyPT = @NoTruocHuyPT + 940000 AND @ErrNum = 50100 THEN 'PASS' ELSE 'FAIL' END,
            N'NoSauHuyPT=' + CAST(@NoSauHuyPT AS NVARCHAR(20)) + N', ErrGanHD=' + CAST(@ErrNum AS NVARCHAR(10)));
END TRY
BEGIN CATCH
    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC19', N'Công nợ & Dòng tiền', N'Hủy PT độc lập tăng lại nợ & chặn hủy PT gắn Hóa đơn (50100)', 'FAIL', ERROR_MESSAGE());
END CATCH

-- TC20: Hủy hóa đơn sỉ đã hoàn tất (@MaHD_Si) -> hoàn đúng SoLuongThucNhan (6kg Y1 + 2kg TL), hoàn nợ & hủy PT gắn kèm
BEGIN TRY
    DECLARE @TonY1_TruocHuyHD DECIMAL(10,3) = (SELECT SoLuongTon FROM dbo.MatHang WHERE MaMH = @MaMH_ThitY1);
    DECLARE @NoNH_TruocHuyHD  DECIMAL(18,0) = (SELECT DuNoPhaiThu FROM dbo.KhachHang WHERE MaKH = @MaKH_NhaHang);

    EXEC dbo.usp_HuyHoaDon_ChuSoHuu
        @MaHD = @MaHD_Si, @MaChuSoHuu = @MaAdmin, @LyDoHuy = N'Test hủy hóa đơn sỉ đã hoàn tất';

    DECLARE @TonY1_SauHuyHD DECIMAL(10,3) = (SELECT SoLuongTon FROM dbo.MatHang WHERE MaMH = @MaMH_ThitY1);
    DECLARE @NoNH_SauHuyHD  DECIMAL(18,0) = (SELECT DuNoPhaiThu FROM dbo.KhachHang WHERE MaKH = @MaKH_NhaHang);
    DECLARE @TT_HDSauHuy    TINYINT       = (SELECT TrangThai FROM dbo.HoaDon WHERE MaHD = @MaHD_Si);

    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC20', N'Công nợ & Dòng tiền', N'Hủy Hóa đơn hoàn tất hoàn kho SoLuongThucNhan & đảo SoCongNo',
            CASE WHEN @TonY1_SauHuyHD = @TonY1_TruocHuyHD + 6.000 AND @NoNH_SauHuyHD = @NoNH_TruocHuyHD - 1940000 AND @TT_HDSauHuy = 4 THEN 'PASS' ELSE 'FAIL' END,
            N'TonY1 +' + CAST(@TonY1_SauHuyHD - @TonY1_TruocHuyHD AS NVARCHAR(10)) + N'kg, NoNH=' + CAST(@NoNH_SauHuyHD AS NVARCHAR(20)));
END TRY
BEGIN CATCH
    INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
    VALUES ('TC20', N'Công nợ & Dòng tiền', N'Hủy Hóa đơn hoàn tất hoàn kho SoLuongThucNhan & đảo SoCongNo', 'FAIL', ERROR_MESSAGE());
END CATCH

/* ============================================================================
   NHÓM 8: KIỂM THỬ 14 TRIGGER BẤT BIẾN (BAO GỒM VĐ 7)
============================================================================ */

-- TC21: Thử sửa/xóa trái phép kích hoạt đúng Trigger (KhachMacDinh, HD hoàn tất/đã hủy, TheKho, SoCongNo, XuLyHangHoan, LichSuBangGia)
-- (Lưu ý: DELETE KhachHang/HoaDon đã có bản ghi con sẽ bị FK chặn lỗi 547 trước khi tới AFTER Trigger, nên test UPDATE để đi thẳng vào Trigger)
DECLARE @eT1 INT=0, @eT2 INT=0, @eT2b INT=0, @eT3 INT=0, @eT4 INT=0, @eT5 INT=0, @eT6 INT=0;

BEGIN TRY UPDATE dbo.KhachHang SET LaMacDinh = 0 WHERE LaMacDinh = 1; END TRY BEGIN CATCH SET @eT1 = ERROR_NUMBER(); END CATCH
BEGIN TRY UPDATE dbo.HoaDon SET TongTien = TongTien + 1000 WHERE MaHD = @MaHD_Le; END TRY BEGIN CATCH SET @eT2 = ERROR_NUMBER(); END CATCH
BEGIN TRY UPDATE dbo.HoaDon SET GhiChu = N'Sửa đơn đã hủy' WHERE MaHD = @MaHD_Si; END TRY BEGIN CATCH SET @eT2b = ERROR_NUMBER(); END CATCH
BEGIN TRY UPDATE dbo.TheKho SET GhiChu = N'Sửa lén' WHERE MaTK = (SELECT TOP 1 MaTK FROM dbo.TheKho); END TRY BEGIN CATCH SET @eT3 = ERROR_NUMBER(); END CATCH
BEGIN TRY DELETE FROM dbo.SoCongNo WHERE MaSCN = (SELECT TOP 1 MaSCN FROM dbo.SoCongNo); END TRY BEGIN CATCH SET @eT4 = ERROR_NUMBER(); END CATCH
BEGIN TRY UPDATE dbo.XuLyHangHoan SET GiaTriThietHai = 0 WHERE MaXLHH = (SELECT TOP 1 MaXLHH FROM dbo.XuLyHangHoan); END TRY BEGIN CATCH SET @eT5 = ERROR_NUMBER(); END CATCH
BEGIN TRY DELETE FROM dbo.LichSuBangGia WHERE MaLSG = (SELECT TOP 1 MaLSG FROM dbo.LichSuBangGia); END TRY BEGIN CATCH SET @eT6 = ERROR_NUMBER(); END CATCH

INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
VALUES ('TC21', N'Trigger bất biến', N'Chặn sửa/xóa KhachMacDinh, HD, TheKho, SoCongNo, XLHH, LSGB (VĐ 7)',
        CASE WHEN @eT1=50201 AND @eT2=50204 AND @eT2b=50203 AND @eT3=50219 AND @eT4=50220 AND @eT5=50221 AND @eT6=50222 THEN 'PASS' ELSE 'FAIL' END,
        N'Codes=' + CAST(@eT1 AS NVARCHAR(10)) + N',' + CAST(@eT2 AS NVARCHAR(10)) + N',' + CAST(@eT2b AS NVARCHAR(10))
        + N',' + CAST(@eT3 AS NVARCHAR(10)) + N',' + CAST(@eT4 AS NVARCHAR(10)) + N',' + CAST(@eT5 AS NVARCHAR(10)) + N',' + CAST(@eT6 AS NVARCHAR(10)));

/* ============================================================================
   NHÓM 9: KIỂM THỬ PHÂN QUYỀN THỰC TẾ role_Staff & role_Owner (VĐ 5)
   Lưu ý: Dùng Dynamic SQL (sp_executesql) bên trong EXECUTE AS USER
   để SQL Server kiểm tra quyền tại runtime và CATCH được lỗi 229/230.
============================================================================ */

IF DATABASE_PRINCIPAL_ID(N'test_staff_user') IS NULL CREATE USER test_staff_user WITHOUT LOGIN;
IF DATABASE_PRINCIPAL_ID(N'test_owner_user') IS NULL CREATE USER test_owner_user WITHOUT LOGIN;
ALTER ROLE role_Staff ADD MEMBER test_staff_user;
ALTER ROLE role_Owner ADD MEMBER test_owner_user;

-- TC22: role_Staff đọc được View POS, cột an toàn NguoiDung & ChiTietHoaDon (ẩn GiaVonLucBan)
DECLARE @StaffReadOK BIT = 1, @StaffReadErr NVARCHAR(400) = N'OK';
EXECUTE AS USER = 'test_staff_user';
BEGIN TRY
    EXEC sp_executesql N'
        DECLARE @c1 INT = (SELECT COUNT(*) FROM dbo.vw_MatHang_BanHang);
        DECLARE @c2 INT = (SELECT COUNT(MaND) FROM dbo.NguoiDung WHERE TrangThai = 1);
        DECLARE @c3 INT = (SELECT COUNT(HoTen) FROM dbo.NguoiDung);
        DECLARE @c4 INT = (SELECT COUNT(ThanhTienThucTe) FROM dbo.ChiTietHoaDon);
    ';
END TRY
BEGIN CATCH
    SET @StaffReadOK = 0;
    SET @StaffReadErr = ERROR_MESSAGE();
END CATCH
REVERT;

INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
VALUES ('TC22', N'Phân quyền Role', N'role_Staff đọc View POS, NguoiDung(an toàn), ChiTietHoaDon(ẩn giá vốn)',
        CASE WHEN @StaffReadOK = 1 THEN 'PASS' ELSE 'FAIL' END, @StaffReadErr);

-- TC23: role_Staff bị CHẶN đọc GiaVonLucBan (230), MatHang (229), gọi SP ChuSoHuu (229), gọi SP Internal (229)
DECLARE @eS1 INT = 0, @eS2 INT = 0, @eS3 INT = 0, @eS4 INT = 0;
EXECUTE AS USER = 'test_staff_user';
BEGIN TRY EXEC sp_executesql N'SELECT TOP 1 GiaVonLucBan FROM dbo.ChiTietHoaDon;'; END TRY BEGIN CATCH SET @eS1 = ERROR_NUMBER(); END CATCH
BEGIN TRY EXEC sp_executesql N'SELECT TOP 1 GiaVonBinhQuan FROM dbo.MatHang;'; END TRY BEGIN CATCH SET @eS2 = ERROR_NUMBER(); END CATCH
BEGIN TRY EXEC sp_executesql N'EXEC dbo.usp_CapNhatBangGia_ChuSoHuu 1, 100000, 200000, 300000, 1;'; END TRY BEGIN CATCH SET @eS3 = ERROR_NUMBER(); END CATCH
BEGIN TRY EXEC sp_executesql N'DECLARE @s VARCHAR(30); EXEC dbo.usp_Internal_SinhSoChungTu ''HD'', @s OUTPUT;'; END TRY BEGIN CATCH SET @eS4 = ERROR_NUMBER(); END CATCH
REVERT;

INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
VALUES ('TC23', N'Phân quyền Role', N'Chặn role_Staff xem GiaVonLucBan, MatHang & gọi SP Chủ/Nội bộ (VĐ 5)',
        CASE WHEN @eS1 IN (229, 230) AND @eS2 IN (229, 230) AND @eS3 = 229 AND @eS4 = 229 THEN 'PASS' ELSE 'FAIL' END,
        N'GiaVonCTHD=' + CAST(@eS1 AS NVARCHAR(10)) + N', MatHang=' + CAST(@eS2 AS NVARCHAR(10))
        + N', SPChu=' + CAST(@eS3 AS NVARCHAR(10)) + N', SPInternal=' + CAST(@eS4 AS NVARCHAR(10)));

-- TC24: role_Owner bị CHẶN UPDATE bảng trực tiếp (229), đọc MatKhauHash (230) & gọi SP nội bộ (229)
DECLARE @eO1 INT = 0, @eO2 INT = 0, @eO3 INT = 0;
EXECUTE AS USER = 'test_owner_user';
BEGIN TRY EXEC sp_executesql N'UPDATE dbo.MatHang SET SoLuongTon = 999 WHERE MaMH = 1;'; END TRY BEGIN CATCH SET @eO1 = ERROR_NUMBER(); END CATCH
BEGIN TRY EXEC sp_executesql N'SELECT TOP 1 MatKhauHash FROM dbo.NguoiDung;'; END TRY BEGIN CATCH SET @eO2 = ERROR_NUMBER(); END CATCH
BEGIN TRY EXEC sp_executesql N'DECLARE @s VARCHAR(30); EXEC dbo.usp_Internal_SinhSoChungTu ''HD'', @s OUTPUT;'; END TRY BEGIN CATCH SET @eO3 = ERROR_NUMBER(); END CATCH
REVERT;

INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
VALUES ('TC24', N'Phân quyền Role', N'Chặn role_Owner UPDATE bảng trực tiếp, xem MatKhauHash & gọi SP nội bộ',
        CASE WHEN @eO1 = 229 AND @eO2 IN (229, 230) AND @eO3 = 229 THEN 'PASS' ELSE 'FAIL' END,
        N'UpdateMH=' + CAST(@eO1 AS NVARCHAR(10)) + N', MatKhauHash=' + CAST(@eO2 AS NVARCHAR(10)) + N', SPInternal=' + CAST(@eO3 AS NVARCHAR(10)));

-- Dọn sạch 2 user test tạm
DROP USER test_staff_user;
DROP USER test_owner_user;

/* ============================================================================
   NHÓM 10: TỰ KIỂM TOÁN TỔNG THỂ SỔ CÁI (VĐ 9)
============================================================================ */

-- TC25: Sau toàn bộ 24 kịch bản giao dịch/hủy/hoàn/chuyển mã -> vw_KiemToan_SoDu PHẢI = 0 dòng!
DECLARE @SoBatThuong INT = (SELECT COUNT(*) FROM dbo.vw_KiemToan_SoDu);
INSERT INTO #TestResults (MaTest, NhomTest, MoTa, KetQua, ChiTiet)
VALUES ('TC25', N'Kiểm toán tổng thể', N'vw_KiemToan_SoDu = 0 dòng bất thường sau toàn bộ kịch bản (VĐ 9)',
        CASE WHEN @SoBatThuong = 0 THEN 'PASS' ELSE 'FAIL' END,
        N'SoDongBatThuong=' + CAST(@SoBatThuong AS NVARCHAR(10)));

/* ============================================================================
   BÁO CÁO KẾT QUẢ TEST TỔNG HỢP
============================================================================ */
SELECT STT, MaTest, NhomTest, MoTa, KetQua, ChiTiet
FROM #TestResults
ORDER BY STT;

SELECT
    COUNT(*) AS TongSoTest,
    SUM(CASE WHEN KetQua = 'PASS' THEN 1 ELSE 0 END) AS SoPass,
    SUM(CASE WHEN KetQua = 'FAIL' THEN 1 ELSE 0 END) AS SoFail
FROM #TestResults;

-- Nếu có bất thường sổ cái thì in chi tiết ngay
IF EXISTS (SELECT 1 FROM dbo.vw_KiemToan_SoDu)
    SELECT * FROM dbo.vw_KiemToan_SoDu;

-- Xem nhanh các View báo cáo sau khi chạy kịch bản
SELECT * FROM dbo.vw_CanhBaoTonKho;
SELECT * FROM dbo.vw_SoQuyTienMat_Ngay ORDER BY Ngay DESC;
SELECT * FROM dbo.vw_BaoCao_PnL_TheoNgay ORDER BY Ngay DESC;
GO
