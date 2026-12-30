USE QuanLyThuyHaiSan;
GO

-- SP 1 (Internal): Sinh số chứng từ nguyên tử theo ngày (không quay vòng nếu vượt 9999)
CREATE OR ALTER PROCEDURE dbo.usp_Internal_SinhSoChungTu
    @LoaiChungTu VARCHAR(10),
    @SoChungTu   VARCHAR(30) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @HomNay DATE = CAST(SYSDATETIME() AS DATE);
    DECLARE @KetQua TABLE (SoMoi INT);

    MERGE dbo.BoDemChungTu WITH (HOLDLOCK) AS target
    USING (SELECT @LoaiChungTu AS LoaiChungTu, @HomNay AS Ngay) AS src
       ON target.LoaiChungTu = src.LoaiChungTu AND target.Ngay = src.Ngay
    WHEN MATCHED THEN
        UPDATE SET SoHienTai = target.SoHienTai + 1
    WHEN NOT MATCHED THEN
        INSERT (LoaiChungTu, Ngay, SoHienTai) VALUES (src.LoaiChungTu, src.Ngay, 1)
    OUTPUT inserted.SoHienTai INTO @KetQua(SoMoi);

    DECLARE @SoMoi INT = (SELECT TOP 1 SoMoi FROM @KetQua);
    DECLARE @ChuoiSo VARCHAR(10) = CASE
        WHEN @SoMoi < 10000 THEN RIGHT('0000' + CAST(@SoMoi AS VARCHAR(10)), 4)
        ELSE CAST(@SoMoi AS VARCHAR(10))
    END;

    SET @SoChungTu = @LoaiChungTu + CONVERT(CHAR(8), @HomNay, 112) + '-' + @ChuoiSo;
END;
GO

-- SP 2 (Internal): Nhập/Hoàn tồn kho, tính lại Giá vốn bình quân gia quyền & ghi TheKho thống nhất
CREATE OR ALTER PROCEDURE dbo.usp_Internal_NhapKhoVaTheKho
    @SoChungTu           VARCHAR(30),
    @NguoiThucHien       INT,
    @GhiChu              NVARCHAR(300) = NULL,
    @ChoPhepHangNgungBan BIT = 0,
    @DanhSach            dbo.UDT_Internal_NhapKho READONLY
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM @DanhSach) RETURN;

    DECLARE @SoMaCanCapNhat INT = (SELECT COUNT(DISTINCT MaMH) FROM @DanhSach);
    DECLARE @LogKho TABLE (
        MaMH INT, LoaiGD VARCHAR(30), TonTruoc DECIMAL(10,3), BienDong DECIMAL(10,3),
        TonSau DECIMAL(10,3), GV_Truoc DECIMAL(18,0), GV_Sau DECIMAL(18,0)
    );

    ;WITH Agg AS (
        SELECT
            MaMH,
            MIN(LoaiGiaoDich) AS LoaiGD,
            SUM(SoLuong) AS TongSL,
            SUM(CAST(ROUND(SoLuong * DonGiaVon, 0) AS DECIMAL(18,0))) AS TongGiaTri
        FROM @DanhSach
        GROUP BY MaMH
    )
    UPDATE mh
    SET
        GiaVonBinhQuan = CAST(ROUND(
            ((mh.SoLuongTon * mh.GiaVonBinhQuan) + a.TongGiaTri) / (mh.SoLuongTon + a.TongSL), 0
        ) AS DECIMAL(18,0)),
        SoLuongTon = mh.SoLuongTon + a.TongSL
    OUTPUT inserted.MaMH, a.LoaiGD, deleted.SoLuongTon, a.TongSL, inserted.SoLuongTon,
           deleted.GiaVonBinhQuan, inserted.GiaVonBinhQuan
    INTO @LogKho
    FROM dbo.MatHang mh
    INNER JOIN Agg a ON mh.MaMH = a.MaMH
    WHERE mh.TrangThai = 1 OR @ChoPhepHangNgungBan = 1;

    DECLARE @rc INT = @@ROWCOUNT;
    IF @rc < @SoMaCanCapNhat
        THROW 50025, N'Một hoặc nhiều mặt hàng không tồn tại hoặc đã ngừng kinh doanh.', 1;

    INSERT INTO dbo.TheKho (MaMH, LoaiGiaoDich, SoChungTu, TonTruoc, SoLuongBienDong, TonSau, GiaVonTruoc, GiaVonSau, NguoiThucHien, GhiChu)
    SELECT MaMH, LoaiGD, @SoChungTu, TonTruoc, BienDong, TonSau, GV_Truoc, GV_Sau, @NguoiThucHien, @GhiChu
    FROM @LogKho;
END;
GO

-- SP 3 (Internal): Ghi nhận Phiếu thu, Công nợ Khách hàng & Sổ cái SoCongNo khi Hóa đơn hoàn tất
-- Thứ tự khóa nhất quán: KhachHang TRƯỚC -> BoDemChungTu ('PT') SAU (triệt tiêu AB-BA deadlock với usp_LapPhieuThuNo)
CREATE OR ALTER PROCEDURE dbo.usp_Internal_GhiNhanThuVaCongNoKH
    @MaHD        BIGINT,
    @SoHoaDon    VARCHAR(30),
    @MaKH        INT,
    @LoaiDon     VARCHAR(10),
    @MaNV        INT,
    @TongTien    DECIMAL(18,0),
    @DaThanhToan DECIMAL(18,0),
    @HinhThucTT  VARCHAR(20),
    @GhiChuThu   NVARCHAR(300)
AS
BEGIN
    SET NOCOUNT ON;

    IF @TongTien <= 0 RETURN;

    DECLARE @ConNo  DECIMAL(18,0) = @TongTien - @DaThanhToan;
    DECLARE @DuNoCu DECIMAL(18,0) = 0;

    -- 1. Khóa & cập nhật KhachHang TRƯỚC (đồng nhất thứ tự khóa với usp_LapPhieuThuNo)
    IF @LoaiDon = 'BanSi'
    BEGIN
        DECLARE @LogNo TABLE (DuNoTruoc DECIMAL(18,0), DuNoSau DECIMAL(18,0));

        UPDATE dbo.KhachHang
        SET DuNoPhaiThu = DuNoPhaiThu + @ConNo
        OUTPUT deleted.DuNoPhaiThu, inserted.DuNoPhaiThu INTO @LogNo
        WHERE MaKH = @MaKH;

        SET @DuNoCu = (SELECT TOP 1 DuNoTruoc FROM @LogNo);

        INSERT INTO dbo.SoCongNo (MaKH, MaNCC, LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien)
        VALUES (@MaKH, NULL, 'HOA_DON', @SoHoaDon, @DuNoCu, @TongTien, 0, @DuNoCu + @TongTien, @MaNV);
    END

    -- 2. Sinh số chứng từ PT & ghi Phiếu thu SAU
    IF @DaThanhToan > 0
    BEGIN
        DECLARE @SoPT VARCHAR(30) = NULL;
        EXEC dbo.usp_Internal_SinhSoChungTu @LoaiChungTu = 'PT', @SoChungTu = @SoPT OUTPUT;

        INSERT INTO dbo.PhieuThu (SoPhieuThu, MaKH, MaHD, MaNV, SoTien, HinhThucTT, GhiChu, TrangThai)
        VALUES (@SoPT, @MaKH, @MaHD, @MaNV, @DaThanhToan, @HinhThucTT, @GhiChuThu, 1);

        IF @LoaiDon = 'BanSi'
            INSERT INTO dbo.SoCongNo (MaKH, MaNCC, LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien)
            VALUES (@MaKH, NULL, 'PHIEU_THU', @SoPT, @DuNoCu + @TongTien, 0, @DaThanhToan, @DuNoCu + @ConNo, @MaNV);
    END
END;
GO

-- 7.2. Xác thực tài khoản, Khóa đăng nhập sai & CRUD Danh mục (SP 4 – SP 13)
-- SP 4: Lấy thông tin xác thực khi đăng nhập (Ứng dụng WPF so khớp BCrypt hash)
CREATE OR ALTER PROCEDURE dbo.usp_DangNhap_LayThongTin
    @TenDangNhap VARCHAR(50)
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        MaND, TenDangNhap, MatKhauHash, HoTen, VaiTro,
        SoLanDangNhapSai, KhoaDenLuc, BatBuocDoiMatKhau, TrangThai,
        CAST(CASE WHEN MatKhauHash = 'PLACEHOLDER_MUST_INIT_PASSWORD' THEN 1 ELSE 0 END AS BIT) AS CanKhoiTaoMatKhauLanDau,
        CAST(CASE WHEN KhoaDenLuc IS NOT NULL AND KhoaDenLuc > SYSDATETIME() THEN 1 ELSE 0 END AS BIT) AS DangBiKhoaTam
    FROM dbo.NguoiDung
    WHERE TenDangNhap = @TenDangNhap;
END;
GO

-- SP 5: Ghi nhận kết quả đăng nhập (Sai 5 lần khóa tạm 15 phút; đúng thì reset đếm)
CREATE OR ALTER PROCEDURE dbo.usp_DangNhap_GhiNhanKetQua
    @MaND      INT,
    @ThanhCong BIT
AS
BEGIN
    SET NOCOUNT ON;

    IF @ThanhCong = 1
    BEGIN
        UPDATE dbo.NguoiDung
        SET SoLanDangNhapSai = 0, KhoaDenLuc = NULL
        WHERE MaND = @MaND;
    END
    ELSE
    BEGIN
        UPDATE dbo.NguoiDung
        SET
            SoLanDangNhapSai = CASE WHEN SoLanDangNhapSai >= 5 THEN 5 ELSE SoLanDangNhapSai + 1 END,
            KhoaDenLuc = CASE WHEN SoLanDangNhapSai + 1 >= 5 THEN DATEADD(MINUTE, 15, SYSDATETIME()) ELSE KhoaDenLuc END
        WHERE MaND = @MaND;
    END
END;
GO

-- SP 6: Đổi mật khẩu (Cũng dùng cho khởi tạo mật khẩu admin lần đầu)
CREATE OR ALTER PROCEDURE dbo.usp_DoiMatKhau
    @MaND           INT,
    @MatKhauHashMoi VARCHAR(255)
AS
BEGIN
    SET NOCOUNT ON;

    IF NULLIF(LTRIM(RTRIM(@MatKhauHashMoi)), '') IS NULL OR @MatKhauHashMoi = 'PLACEHOLDER_MUST_INIT_PASSWORD'
        THROW 50001, N'Mật khẩu băm mới không hợp lệ.', 1;

    UPDATE dbo.NguoiDung
    SET MatKhauHash = @MatKhauHashMoi,
        BatBuocDoiMatKhau = 0,
        SoLanDangNhapSai = 0,
        KhoaDenLuc = NULL
    WHERE MaND = @MaND AND TrangThai = 1;

    DECLARE @rc INT = @@ROWCOUNT;
    IF @rc = 0
        THROW 50002, N'Tài khoản không tồn tại hoặc đã bị khóa.', 1;
END;
GO

-- SP 7: Thêm/Sửa Nhóm hàng & Ngưỡng giảm giá (%) theo kg (Chỉ Chủ sở hữu)
CREATE OR ALTER PROCEDURE dbo.usp_LuuNhomHang_ChuSoHuu
    @MaNhom          INT = NULL,
    @TenNhom         NVARCHAR(100),
    @NguongKgGiaSi   DECIMAL(10,3) = NULL,
    @MoTa            NVARCHAR(255) = NULL,
    @TrangThai       BIT = 1,
    @MaChuSoHuu      INT,
    @MaNhom_Out      INT OUTPUT,
    @PhanTramGiamGia DECIMAL(5,2) = 0
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaChuSoHuu AND VaiTro = 'ChuSoHuu' AND TrangThai = 1)
        THROW 50003, N'Chỉ Chủ sở hữu mới có quyền quản lý nhóm hàng.', 1;

    IF @PhanTramGiamGia < 0 OR @PhanTramGiamGia > 100
        THROW 50120, N'Phần trăm giảm giá phải nằm trong khoảng từ 0% đến 100%.', 1;

    SET @PhanTramGiamGia = ROUND(@PhanTramGiamGia, 2);

    IF @MaNhom IS NULL
    BEGIN
        INSERT INTO dbo.NhomHang (TenNhom, NguongKgGiaSi, PhanTramGiamGia, MoTa, TrangThai)
        VALUES (@TenNhom, @NguongKgGiaSi, @PhanTramGiamGia, @MoTa, @TrangThai);
        SET @MaNhom_Out = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        UPDATE dbo.NhomHang
        SET TenNhom = @TenNhom, NguongKgGiaSi = @NguongKgGiaSi, PhanTramGiamGia = @PhanTramGiamGia, MoTa = @MoTa, TrangThai = @TrangThai
        WHERE MaNhom = @MaNhom;
        IF @@ROWCOUNT = 0 THROW 50004, N'Nhóm hàng không tồn tại.', 1;
        SET @MaNhom_Out = @MaNhom;
    END
END;
GO

-- SP 8: Thêm/Sửa Kho bể trưng bày (Chỉ Chủ sở hữu)
CREATE OR ALTER PROCEDURE dbo.usp_LuuKhoBe_ChuSoHuu
    @MaBe       INT = NULL,
    @TenBe      NVARCHAR(100),
    @MoTa       NVARCHAR(255) = NULL,
    @TrangThai  BIT = 1,
    @MaChuSoHuu INT,
    @MaBe_Out   INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaChuSoHuu AND VaiTro = 'ChuSoHuu' AND TrangThai = 1)
        THROW 50005, N'Chỉ Chủ sở hữu mới có quyền quản lý danh mục bể chứa.', 1;

    IF @MaBe IS NULL
    BEGIN
        INSERT INTO dbo.KhoBe (TenBe, MoTa, TrangThai) VALUES (@TenBe, @MoTa, @TrangThai);
        SET @MaBe_Out = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        UPDATE dbo.KhoBe SET TenBe = @TenBe, MoTa = @MoTa, TrangThai = @TrangThai WHERE MaBe = @MaBe;
        IF @@ROWCOUNT = 0 THROW 50006, N'Kho bể không tồn tại.', 1;
        SET @MaBe_Out = @MaBe;
    END
END;
GO

-- SP 9: Quản lý tài khoản nhân viên / Chủ (Chỉ Chủ sở hữu)
CREATE OR ALTER PROCEDURE dbo.usp_LuuNguoiDung_ChuSoHuu
    @MaND        INT = NULL,
    @TenDangNhap VARCHAR(50),
    @MatKhauHash VARCHAR(255) = NULL, -- Bắt buộc khi tạo mới; NULL nếu chỉ sửa thông tin
    @HoTen       NVARCHAR(100),
    @SoDienThoai VARCHAR(15) = NULL,
    @VaiTro      VARCHAR(20),
    @TrangThai   BIT = 1,
    @MaChuSoHuu  INT,
    @MaND_Out    INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaChuSoHuu AND VaiTro = 'ChuSoHuu' AND TrangThai = 1)
        THROW 50007, N'Chỉ Chủ sở hữu mới có quyền quản lý người dùng.', 1;

    IF @MaND IS NULL
    BEGIN
        IF NULLIF(LTRIM(RTRIM(@MatKhauHash)), '') IS NULL
            THROW 50008, N'Bắt buộc truyền mật khẩu băm khi tạo tài khoản mới.', 1;

        INSERT INTO dbo.NguoiDung (TenDangNhap, MatKhauHash, HoTen, SoDienThoai, VaiTro, TrangThai)
        VALUES (@TenDangNhap, @MatKhauHash, @HoTen, @SoDienThoai, @VaiTro, @TrangThai);
        SET @MaND_Out = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        IF @MaND = @MaChuSoHuu AND (@TrangThai = 0 OR @VaiTro <> 'ChuSoHuu')
            THROW 50009, N'Không thể tự khóa hoặc tự hạ quyền tài khoản Chủ sở hữu đang đăng nhập.', 1;

        UPDATE dbo.NguoiDung
        SET HoTen = @HoTen,
            SoDienThoai = @SoDienThoai,
            VaiTro = @VaiTro,
            TrangThai = @TrangThai,
            MatKhauHash = COALESCE(NULLIF(LTRIM(RTRIM(@MatKhauHash)), ''), MatKhauHash),
            SoLanDangNhapSai = CASE WHEN @TrangThai = 1 THEN 0 ELSE SoLanDangNhapSai END,
            KhoaDenLuc = CASE WHEN @TrangThai = 1 THEN NULL ELSE KhoaDenLuc END
        WHERE MaND = @MaND;

        IF @@ROWCOUNT = 0 THROW 50010, N'Tài khoản người dùng không tồn tại.', 1;
        SET @MaND_Out = @MaND;
    END
END;
GO

-- SP 10: Thêm/Sửa Khách lẻ (Nhân viên chỉ được thêm/sửa Khách lẻ, KHÔNG được đổi loại hay sửa Đại lý/Nhà hàng)
CREATE OR ALTER PROCEDURE dbo.usp_LuuKhachHang
    @MaKH          INT = NULL,
    @TenKH         NVARCHAR(150),
    @LoaiKhachHang VARCHAR(20) = 'KhachLe',
    @SoDienThoai   VARCHAR(15) = NULL,
    @DiaChi        NVARCHAR(255) = NULL,
    @TrangThai     BIT = 1,
    @MaKH_Out      INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    IF @MaKH IS NULL
    BEGIN
        IF ISNULL(@LoaiKhachHang, '') <> 'KhachLe'
            THROW 50106, N'Nhân viên chỉ được thêm Khách lẻ. Việc thêm Đại lý / Nhà hàng thuộc quyền Chủ sở hữu.', 1;

        INSERT INTO dbo.KhachHang (TenKH, LoaiKhachHang, SoDienThoai, DiaChi, TrangThai)
        VALUES (@TenKH, 'KhachLe', NULLIF(LTRIM(RTRIM(@SoDienThoai)), ''), @DiaChi, @TrangThai);
        SET @MaKH_Out = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        DECLARE @LoaiCu VARCHAR(20), @LaMacDinh BIT;
        SELECT @LoaiCu = LoaiKhachHang, @LaMacDinh = LaMacDinh
        FROM dbo.KhachHang
        WHERE MaKH = @MaKH;

        IF @LoaiCu IS NULL
            THROW 50012, N'Khách hàng không tồn tại.', 1;

        IF @LaMacDinh = 1
            THROW 50011, N'Không được phép chỉnh sửa bản ghi hệ thống Khách lẻ vãng lai.', 1;

        IF @LoaiCu <> 'KhachLe' OR ISNULL(@LoaiKhachHang, '') <> 'KhachLe'
            THROW 50107, N'Nhân viên không được chỉnh sửa Đại lý / Nhà hàng hoặc thay đổi loại khách hàng.', 1;

        UPDATE dbo.KhachHang
        SET TenKH = @TenKH,
            SoDienThoai = NULLIF(LTRIM(RTRIM(@SoDienThoai)), ''),
            DiaChi = @DiaChi,
            TrangThai = @TrangThai
        WHERE MaKH = @MaKH;

        SET @MaKH_Out = @MaKH;
    END
END;
GO

-- SP 10b: Thêm/Sửa Khách hàng sỉ & lẻ (Chỉ Chủ sở hữu – quản lý Đại lý / Nhà hàng; chặn đổi nhóm khi đã có hóa đơn/công nợ)
CREATE OR ALTER PROCEDURE dbo.usp_LuuKhachHang_ChuSoHuu
    @MaKH          INT = NULL,
    @TenKH         NVARCHAR(150),
    @LoaiKhachHang VARCHAR(20),
    @SoDienThoai   VARCHAR(15) = NULL,
    @DiaChi        NVARCHAR(255) = NULL,
    @TrangThai     BIT = 1,
    @MaChuSoHuu    INT,
    @MaKH_Out      INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaChuSoHuu AND VaiTro = 'ChuSoHuu' AND TrangThai = 1)
        THROW 50108, N'Chỉ Chủ sở hữu mới có quyền quản lý Đại lý / Nhà hàng.', 1;

    IF ISNULL(@LoaiKhachHang, '') NOT IN ('DaiLy', 'NhaHang', 'KhachLe')
        THROW 50109, N'Loại khách hàng không hợp lệ (chỉ nhận DaiLy, NhaHang hoặc KhachLe).', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF @MaKH IS NULL
        BEGIN
            INSERT INTO dbo.KhachHang (TenKH, LoaiKhachHang, SoDienThoai, DiaChi, TrangThai)
            VALUES (@TenKH, @LoaiKhachHang, NULLIF(LTRIM(RTRIM(@SoDienThoai)), ''), @DiaChi, @TrangThai);
            SET @MaKH_Out = SCOPE_IDENTITY();
        END
        ELSE
        BEGIN
            DECLARE @LoaiCu VARCHAR(20), @LaMacDinh BIT, @DuNoHienTai DECIMAL(18,0);
            SELECT @LoaiCu = LoaiKhachHang, @LaMacDinh = LaMacDinh, @DuNoHienTai = DuNoPhaiThu
            FROM dbo.KhachHang WITH (UPDLOCK, ROWLOCK)
            WHERE MaKH = @MaKH;

            IF @LoaiCu IS NULL
                THROW 50012, N'Khách hàng không tồn tại.', 1;

            IF @LaMacDinh = 1
                THROW 50011, N'Không được phép chỉnh sửa bản ghi hệ thống Khách lẻ vãng lai.', 1;

            -- Chặn chuyển chéo giữa nhóm lẻ (KhachLe) và nhóm sỉ (DaiLy/NhaHang) nếu đã phát sinh giao dịch hoặc công nợ
            DECLARE @LaNhomSiCu  BIT = CASE WHEN @LoaiCu IN ('DaiLy', 'NhaHang') THEN 1 ELSE 0 END;
            DECLARE @LaNhomSiMoi BIT = CASE WHEN @LoaiKhachHang IN ('DaiLy', 'NhaHang') THEN 1 ELSE 0 END;

            IF @LaNhomSiCu <> @LaNhomSiMoi
               AND (
                   @DuNoHienTai > 0
                   OR EXISTS (SELECT 1 FROM dbo.HoaDon WHERE MaKH = @MaKH AND TrangThai IN (1, 2, 3))
                   OR EXISTS (SELECT 1 FROM dbo.SoCongNo WHERE MaKH = @MaKH)
               )
                THROW 50110, N'Không thể chuyển đổi giữa Khách lẻ và Đại lý/Nhà hàng khi khách hàng đã có hóa đơn hoặc công nợ.', 1;

            UPDATE dbo.KhachHang
            SET TenKH = @TenKH,
                LoaiKhachHang = @LoaiKhachHang,
                SoDienThoai = NULLIF(LTRIM(RTRIM(@SoDienThoai)), ''),
                DiaChi = @DiaChi,
                TrangThai = @TrangThai
            WHERE MaKH = @MaKH;

            SET @MaKH_Out = @MaKH;
        END

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- SP 11: Thêm/Sửa Nhà cung cấp (Nhân viên & Chủ đều dùng được)
CREATE OR ALTER PROCEDURE dbo.usp_LuuNhaCungCap
    @MaNCC       INT = NULL,
    @TenNCC      NVARCHAR(150),
    @LoaiNCC     VARCHAR(20),
    @SoDienThoai VARCHAR(15) = NULL,
    @DiaChi      NVARCHAR(255) = NULL,
    @SoTaiKhoan  VARCHAR(50) = NULL,
    @NganHang    NVARCHAR(100) = NULL,
    @TrangThai   BIT = 1,
    @MaNCC_Out   INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    IF @MaNCC IS NULL
    BEGIN
        INSERT INTO dbo.NhaCungCap (TenNCC, LoaiNCC, SoDienThoai, DiaChi, SoTaiKhoan, NganHang, TrangThai)
        VALUES (@TenNCC, @LoaiNCC, NULLIF(LTRIM(RTRIM(@SoDienThoai)), ''), @DiaChi, @SoTaiKhoan, @NganHang, @TrangThai);
        SET @MaNCC_Out = SCOPE_IDENTITY();
    END
    ELSE
    BEGIN
        UPDATE dbo.NhaCungCap
        SET TenNCC = @TenNCC, LoaiNCC = @LoaiNCC,
            SoDienThoai = NULLIF(LTRIM(RTRIM(@SoDienThoai)), ''),
            DiaChi = @DiaChi, SoTaiKhoan = @SoTaiKhoan, NganHang = @NganHang, TrangThai = @TrangThai
        WHERE MaNCC = @MaNCC;

        IF @@ROWCOUNT = 0 THROW 50013, N'Nhà cung cấp không tồn tại.', 1;
        SET @MaNCC_Out = @MaNCC;
    END
END;
GO

-- SP 12: Tạo mặt hàng mới & ghi mốc giá khởi tạo (Chỉ Chủ sở hữu)
CREATE OR ALTER PROCEDURE dbo.usp_TaoMatHangMoi_ChuSoHuu
    @MaSKU             VARCHAR(30),
    @TenMH             NVARCHAR(150),
    @MaNhom            INT,
    @MaBe              INT = NULL,
    @NguongTonToiThieu DECIMAL(10,3),
    @GiaThuMua         DECIMAL(18,0),
    @GiaBanSi          DECIMAL(18,0),
    @GiaBanLe          DECIMAL(18,0),
    @MaChuSoHuu        INT,
    @MaMH_Out          INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @GiaThuMua < 0 OR @GiaBanSi <= 0 OR @GiaBanLe <= 0
        THROW 50014, N'Giá bán sỉ/lẻ phải > 0 và giá thu mua không được âm.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaChuSoHuu AND VaiTro = 'ChuSoHuu' AND TrangThai = 1)
            THROW 50015, N'Chỉ Chủ sở hữu mới có quyền tạo mặt hàng mới.', 1;

        INSERT INTO dbo.MatHang (MaSKU, TenMH, MaNhom, MaBe, NguongTonToiThieu, GiaThuMua, GiaBanSi, GiaBanLe)
        VALUES (@MaSKU, @TenMH, @MaNhom, @MaBe, @NguongTonToiThieu, @GiaThuMua, @GiaBanSi, @GiaBanLe);

        SET @MaMH_Out = SCOPE_IDENTITY();

        INSERT INTO dbo.LichSuBangGia (MaMH, GiaThuMua, GiaBanSi, GiaBanLe, NguoiCapNhat)
        VALUES (@MaMH_Out, @GiaThuMua, @GiaBanSi, @GiaBanLe, @MaChuSoHuu);

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- SP 12b: Cập nhật thông tin hành chính mặt hàng (Chỉ Chủ sở hữu – không chạm tồn kho & giá)
CREATE OR ALTER PROCEDURE dbo.usp_CapNhatMatHang_ChuSoHuu
    @MaMH              INT,
    @MaSKU             VARCHAR(30),
    @TenMH             NVARCHAR(150),
    @MaNhom            INT,
    @MaBe              INT = NULL,
    @NguongTonToiThieu DECIMAL(10,3),
    @TrangThai         BIT = 1,
    @MaChuSoHuu        INT
AS
BEGIN
    SET NOCOUNT ON;

    IF @NguongTonToiThieu < 0
        THROW 50111, N'Ngưỡng tồn tối thiểu không được âm.', 1;

    IF NULLIF(LTRIM(RTRIM(@MaSKU)), '') IS NULL OR NULLIF(LTRIM(RTRIM(@TenMH)), N'') IS NULL
        THROW 50112, N'Mã SKU và tên mặt hàng không được để trống.', 1;

    IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaChuSoHuu AND VaiTro = 'ChuSoHuu' AND TrangThai = 1)
        THROW 50113, N'Chỉ Chủ sở hữu mới có quyền cập nhật thông tin mặt hàng.', 1;

    IF @TrangThai = 1 AND NOT EXISTS (SELECT 1 FROM dbo.NhomHang WHERE MaNhom = @MaNhom AND TrangThai = 1)
        THROW 50114, N'Nhóm hàng không tồn tại hoặc đã ngưng sử dụng.', 1;

    IF @TrangThai = 1 AND @MaBe IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.KhoBe WHERE MaBe = @MaBe AND TrangThai = 1)
        THROW 50115, N'Kho bể không tồn tại hoặc đã ngưng sử dụng.', 1;

    UPDATE dbo.MatHang
    SET MaSKU             = LTRIM(RTRIM(@MaSKU)),
        TenMH             = LTRIM(RTRIM(@TenMH)),
        MaNhom            = @MaNhom,
        MaBe              = @MaBe,
        NguongTonToiThieu = @NguongTonToiThieu,
        TrangThai         = @TrangThai
    WHERE MaMH = @MaMH;

    IF @@ROWCOUNT = 0
        THROW 50018, N'Mặt hàng không tồn tại.', 1;
END;
GO

-- SP 13: Cập nhật bảng giá đầu ngày & lưu lịch sử giá (Chỉ Chủ sở hữu)
CREATE OR ALTER PROCEDURE dbo.usp_CapNhatBangGia_ChuSoHuu
    @MaMH       INT,
    @GiaThuMua  DECIMAL(18,0),
    @GiaBanSi   DECIMAL(18,0),
    @GiaBanLe   DECIMAL(18,0),
    @MaChuSoHuu INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @GiaThuMua < 0 OR @GiaBanSi <= 0 OR @GiaBanLe <= 0
        THROW 50016, N'Giá bán sỉ/lẻ phải > 0 và giá thu mua không được âm.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaChuSoHuu AND VaiTro = 'ChuSoHuu' AND TrangThai = 1)
            THROW 50017, N'Chỉ Chủ sở hữu mới có quyền cập nhật bảng giá.', 1;

        UPDATE dbo.MatHang
        SET GiaThuMua = @GiaThuMua, GiaBanSi = @GiaBanSi, GiaBanLe = @GiaBanLe
        WHERE MaMH = @MaMH;

        DECLARE @rc INT = @@ROWCOUNT;
        IF @rc = 0
            THROW 50018, N'Mặt hàng không tồn tại.', 1;

        INSERT INTO dbo.LichSuBangGia (MaMH, GiaThuMua, GiaBanSi, GiaBanLe, NguoiCapNhat)
        VALUES (@MaMH, @GiaThuMua, @GiaBanSi, @GiaBanLe, @MaChuSoHuu);

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- 7.3. Nghiệp vụ Thu mua & Hủy phiếu thu mua (SP 14 – SP 15)
-- SP 14: Lập phiếu thu mua (Thứ tự khóa: MatHang -> NhaCungCap)
CREATE OR ALTER PROCEDURE dbo.usp_LapPhieuThuMua
    @MaNCC       INT,
    @MaNV        INT,
    @DaThanhToan DECIMAL(18,0),
    @HinhThucTT  VARCHAR(20),
    @GhiChu      NVARCHAR(300) = NULL,
    @ChiTiet     dbo.UDT_ChiTietThuMua READONLY,
    @MaPTM_Out   BIGINT      OUTPUT,
    @SoPhieu_Out VARCHAR(30) OUTPUT,
    @NgayNhap    DATETIME2(0) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM @ChiTiet)
        THROW 50020, N'Phiếu thu mua phải có ít nhất 1 mặt hàng.', 1;

    IF EXISTS (SELECT 1 FROM @ChiTiet WHERE SoLuong <= 0 OR DonGiaNhap <= 0)
        THROW 50021, N'Trọng lượng nhập và đơn giá thu mua phải lớn hơn 0.', 1;

    IF EXISTS (SELECT MaMH FROM @ChiTiet GROUP BY MaMH HAVING COUNT(*) > 1)
        THROW 50022, N'Phiếu thu mua có mã mặt hàng bị trùng dòng.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaNV AND TrangThai = 1)
            THROW 50116, N'Tài khoản người lập phiếu thu mua không hợp lệ hoặc đã bị khóa.', 1;

        IF NOT EXISTS (SELECT 1 FROM dbo.NhaCungCap WHERE MaNCC = @MaNCC AND TrangThai = 1)
            THROW 50023, N'Nhà cung cấp không tồn tại hoặc đã ngưng hoạt động.', 1;

        DECLARE @TongTien DECIMAL(18,0) = (
            SELECT SUM(CAST(ROUND(SoLuong * DonGiaNhap, 0) AS DECIMAL(18,0))) FROM @ChiTiet
        );

        IF @DaThanhToan < 0 OR @DaThanhToan > @TongTien
            THROW 50024, N'Số tiền thanh toán không hợp lệ.', 1;

        IF (ISNULL(@HinhThucTT, '') = 'GhiNo' AND @DaThanhToan <> 0)
           OR (ISNULL(@HinhThucTT, '') IN ('TienMat', 'ChuyenKhoan') AND @DaThanhToan = 0)
           OR ISNULL(@HinhThucTT, '') NOT IN ('TienMat', 'ChuyenKhoan', 'GhiNo')
            THROW 50026, N'Hình thức thanh toán không khớp với số tiền thanh toán ngay.', 1;

        DECLARE @NgayNhapChot DATETIME2(0) = ISNULL(@NgayNhap, SYSDATETIME());
        IF CAST(@NgayNhapChot AS DATE) > CAST(SYSDATETIME() AS DATE)
            THROW 50025, N'Ngày nhập phiếu thu mua không được lớn hơn ngày hiện tại.', 1;

        EXEC dbo.usp_Internal_SinhSoChungTu @LoaiChungTu = 'PTM', @SoChungTu = @SoPhieu_Out OUTPUT;

        INSERT INTO dbo.PhieuThuMua (SoPhieu, MaNCC, MaNV, NgayNhap, TongTien, DaThanhToan, HinhThucTT, GhiChu, TrangThai)
        VALUES (@SoPhieu_Out, @MaNCC, @MaNV, @NgayNhapChot, @TongTien, @DaThanhToan, @HinhThucTT, @GhiChu, 1);

        SET @MaPTM_Out = SCOPE_IDENTITY();

        INSERT INTO dbo.ChiTietThuMua (MaPTM, MaMH, SoLuong, DonGiaNhap)
        SELECT @MaPTM_Out, MaMH, SoLuong, DonGiaNhap FROM @ChiTiet;

        -- 1. Nhập kho, tính lại giá vốn bình quân & ghi TheKho qua SP nội bộ
        DECLARE @DanhSachNhap dbo.UDT_Internal_NhapKho;
        INSERT INTO @DanhSachNhap (MaMH, SoLuong, DonGiaVon, LoaiGiaoDich)
        SELECT MaMH, SoLuong, DonGiaNhap, 'NHAP_MUA' FROM @ChiTiet;

        EXEC dbo.usp_Internal_NhapKhoVaTheKho
            @SoChungTu = @SoPhieu_Out, @NguoiThucHien = @MaNV,
            @GhiChu = @GhiChu, @ChoPhepHangNgungBan = 0, @DanhSach = @DanhSachNhap;

        -- 2. Cập nhật công nợ phải trả NCC, sinh Phiếu chi & ghi SoCongNo
        DECLARE @ConNo DECIMAL(18,0) = @TongTien - @DaThanhToan;
        DECLARE @LogNo TABLE (DuNoTruoc DECIMAL(18,0), DuNoSau DECIMAL(18,0));

        UPDATE dbo.NhaCungCap
        SET DuNoPhaiTra = DuNoPhaiTra + @ConNo
        OUTPUT deleted.DuNoPhaiTra, inserted.DuNoPhaiTra INTO @LogNo
        WHERE MaNCC = @MaNCC;

        DECLARE @DuNoCu DECIMAL(18,0) = (SELECT TOP 1 DuNoTruoc FROM @LogNo);

        INSERT INTO dbo.SoCongNo (MaKH, MaNCC, LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien)
        VALUES (NULL, @MaNCC, 'PHIEU_THU_MUA', @SoPhieu_Out, @DuNoCu, @TongTien, 0, @DuNoCu + @TongTien, @MaNV);

        IF @DaThanhToan > 0
        BEGIN
            DECLARE @SoPC VARCHAR(30);
            EXEC dbo.usp_Internal_SinhSoChungTu @LoaiChungTu = 'PC', @SoChungTu = @SoPC OUTPUT;

            INSERT INTO dbo.PhieuChi (SoPhieuChi, MaNCC, MaPTM, MaNV, SoTien, HinhThucTT, GhiChu, TrangThai)
            VALUES (@SoPC, @MaNCC, @MaPTM_Out, @MaNV, @DaThanhToan, @HinhThucTT, N'Thanh toán ngay theo ' + @SoPhieu_Out, 1);

            INSERT INTO dbo.SoCongNo (MaKH, MaNCC, LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien)
            VALUES (NULL, @MaNCC, 'PHIEU_CHI', @SoPC, @DuNoCu + @TongTien, 0, @DaThanhToan, @DuNoCu + @ConNo, @MaNV);
        END

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- SP 15: Hủy phiếu thu mua (Chỉ Chủ sở hữu – Thứ tự khóa nhất quán: MatHang -> NhaCungCap)
CREATE OR ALTER PROCEDURE dbo.usp_HuyPhieuThuMua_ChuSoHuu
    @MaPTM      BIGINT,
    @MaChuSoHuu INT,
    @LyDoHuy    NVARCHAR(300)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NULLIF(LTRIM(RTRIM(@LyDoHuy)), N'') IS NULL
        THROW 50027, N'Vui lòng nhập lý do hủy phiếu thu mua.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaChuSoHuu AND VaiTro = 'ChuSoHuu' AND TrangThai = 1)
            THROW 50028, N'Chỉ Chủ sở hữu mới có quyền hủy phiếu thu mua.', 1;

        DECLARE @TrangThai TINYINT, @MaNCC INT, @SoPhieu VARCHAR(30),
                @TongTien DECIMAL(18,0), @DaThanhToan DECIMAL(18,0), @ConNo DECIMAL(18,0);

        SELECT @TrangThai = TrangThai, @MaNCC = MaNCC, @SoPhieu = SoPhieu,
               @TongTien = TongTien, @DaThanhToan = DaThanhToan, @ConNo = ConNo
        FROM dbo.PhieuThuMua WITH (UPDLOCK, ROWLOCK)
        WHERE MaPTM = @MaPTM;

        IF @TrangThai IS NULL OR @TrangThai = 2
            THROW 50029, N'Phiếu thu mua không tồn tại hoặc đã bị hủy.', 1;

        -- 1. Khóa & trừ ngược MatHang trước
        DECLARE @SoDongCT INT = (SELECT COUNT(*) FROM dbo.ChiTietThuMua WHERE MaPTM = @MaPTM);
        DECLARE @LogKho TABLE (
            MaMH INT, TonTruoc DECIMAL(10,3), BienDong DECIMAL(10,3), TonSau DECIMAL(10,3),
            GV_Truoc DECIMAL(18,0), GV_Sau DECIMAL(18,0)
        );

        UPDATE mh
        SET
            GiaVonBinhQuan = CASE
                WHEN (mh.SoLuongTon - ct.SoLuong) = 0 THEN 0
                WHEN ((mh.SoLuongTon * mh.GiaVonBinhQuan) - ct.ThanhTien) < 0 THEN mh.GiaVonBinhQuan
                ELSE CAST(ROUND(((mh.SoLuongTon * mh.GiaVonBinhQuan) - ct.ThanhTien) / (mh.SoLuongTon - ct.SoLuong), 0) AS DECIMAL(18,0))
            END,
            SoLuongTon = mh.SoLuongTon - ct.SoLuong
        OUTPUT inserted.MaMH, deleted.SoLuongTon, -ct.SoLuong, inserted.SoLuongTon,
               deleted.GiaVonBinhQuan, inserted.GiaVonBinhQuan
        INTO @LogKho
        FROM dbo.MatHang mh
        INNER JOIN dbo.ChiTietThuMua ct ON mh.MaMH = ct.MaMH
        WHERE ct.MaPTM = @MaPTM AND mh.SoLuongTon >= ct.SoLuong;

        DECLARE @rcKho INT = @@ROWCOUNT;
        IF @rcKho < @SoDongCT
            THROW 50030, N'Không thể hủy phiếu thu mua vì một phần hàng hóa đã xuất bán, tồn kho không đủ để hoàn trừ.', 1;

        INSERT INTO dbo.TheKho (MaMH, LoaiGiaoDich, SoChungTu, TonTruoc, SoLuongBienDong, TonSau, GiaVonTruoc, GiaVonSau, NguoiThucHien, GhiChu)
        SELECT MaMH, 'HUY_NHAP_MUA', @SoPhieu, TonTruoc, BienDong, TonSau, GV_Truoc, GV_Sau, @MaChuSoHuu, @LyDoHuy
        FROM @LogKho;

        -- 2. Khóa & trừ ngược NhaCungCap sau
        DECLARE @LogNo TABLE (DuNoTruoc DECIMAL(18,0), DuNoSau DECIMAL(18,0));
        UPDATE dbo.NhaCungCap
        SET DuNoPhaiTra = DuNoPhaiTra - @ConNo
        OUTPUT deleted.DuNoPhaiTra, inserted.DuNoPhaiTra INTO @LogNo
        WHERE MaNCC = @MaNCC AND DuNoPhaiTra >= @ConNo;

        DECLARE @rcNo INT = @@ROWCOUNT;
        IF @rcNo = 0
            THROW 50031, N'Công nợ của phiếu này đã được chi trả bằng phiếu chi khác. Vui lòng hủy phiếu chi liên quan trước.', 1;

        DECLARE @DuNoCu DECIMAL(18,0) = (SELECT TOP 1 DuNoTruoc FROM @LogNo);
        DECLARE @SoPCLienQuan VARCHAR(30);
        SELECT TOP 1 @SoPCLienQuan = SoPhieuChi FROM dbo.PhieuChi WHERE MaPTM = @MaPTM AND TrangThai = 1;

        IF @SoPCLienQuan IS NOT NULL
        BEGIN
            UPDATE dbo.PhieuChi
            SET TrangThai = 2, NguoiHuy = @MaChuSoHuu, NgayHuy = SYSDATETIME(),
                LyDoHuy = N'Hủy tự động do hủy ' + @SoPhieu + N': ' + @LyDoHuy
            WHERE MaPTM = @MaPTM AND TrangThai = 1;

            INSERT INTO dbo.SoCongNo (MaKH, MaNCC, LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu)
            VALUES (NULL, @MaNCC, 'HUY_PHIEU_CHI', @SoPCLienQuan, @DuNoCu, @DaThanhToan, 0, @DuNoCu + @DaThanhToan, @MaChuSoHuu, @LyDoHuy);
        END

        INSERT INTO dbo.SoCongNo (MaKH, MaNCC, LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu)
        VALUES (NULL, @MaNCC, 'HUY_PTM', @SoPhieu, @DuNoCu + @DaThanhToan, 0, @TongTien, @DuNoCu - @ConNo, @MaChuSoHuu, @LyDoHuy);

        UPDATE dbo.PhieuThuMua
        SET TrangThai = 2, NguoiHuy = @MaChuSoHuu, NgayHuy = SYSDATETIME(), LyDoHuy = @LyDoHuy
        WHERE MaPTM = @MaPTM;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- 7.4. Bán hàng (Khóa cứng giá), Nghiệm thu, Duyệt / Từ chối & Hủy hóa đơn (SP 16 – SP 20)
-- SP 16: Lập hóa đơn bán hàng (Khóa cứng giá từ máy chủ; tự động giá sỉ theo đối tác hoặc ngưỡng NhomHang)
CREATE OR ALTER PROCEDURE dbo.usp_LapHoaDonBanHang
    @MaKH            INT,
    @MaNV            INT,
    @GiaoNgayTaiQuay BIT = 1,          -- 1: Hoàn tất ngay (3); 0: Xuất giao sỉ (1)
    @NguoiGiaoHang   NVARCHAR(100) = NULL,
    @DaThanhToan     DECIMAL(18,0),
    @HinhThucTT      VARCHAR(20) = NULL,
    @MaVietQR        NVARCHAR(500) = NULL,
    @GhiChu          NVARCHAR(300) = NULL,
    @ChiTiet         dbo.UDT_ChiTietBanHang READONLY,
    @MaHD_Out        BIGINT      OUTPUT,
    @SoHoaDon_Out    VARCHAR(30) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NOT EXISTS (SELECT 1 FROM @ChiTiet)
        THROW 50040, N'Hóa đơn phải có ít nhất 1 mặt hàng.', 1;

    IF EXISTS (SELECT 1 FROM @ChiTiet WHERE SoLuong <= 0)
        THROW 50041, N'Trọng lượng bán phải lớn hơn 0.', 1;

    IF EXISTS (SELECT MaMH FROM @ChiTiet GROUP BY MaMH HAVING COUNT(*) > 1)
        THROW 50042, N'Giỏ hàng có mã mặt hàng bị trùng dòng.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @VaiTro VARCHAR(20);
        SELECT @VaiTro = VaiTro FROM dbo.NguoiDung WHERE MaND = @MaNV AND TrangThai = 1;
        IF @VaiTro IS NULL
            THROW 50043, N'Tài khoản người lập hóa đơn không hợp lệ hoặc đã bị khóa.', 1;

        DECLARE @LoaiKH VARCHAR(20);
        SELECT @LoaiKH = LoaiKhachHang FROM dbo.KhachHang WHERE MaKH = @MaKH AND TrangThai = 1;
        IF @LoaiKH IS NULL
            THROW 50044, N'Khách hàng không tồn tại hoặc đã bị vô hiệu hóa.', 1;

        IF @LoaiKH = 'KhachLe' AND @GiaoNgayTaiQuay = 0
            THROW 50045, N'Luồng xuất đi giao nghiệm thu sau chỉ áp dụng cho Đại lý / Nhà hàng.', 1;

        DECLARE @LoaiDon   VARCHAR(10) = CASE WHEN @LoaiKH IN ('DaiLy', 'NhaHang') THEN 'BanSi' ELSE 'BanLe' END;
        DECLARE @TrangThai TINYINT     = CASE WHEN @LoaiDon = 'BanSi' AND @GiaoNgayTaiQuay = 0 THEN 1 ELSE 3 END;

        IF @TrangThai = 1 AND NULLIF(LTRIM(RTRIM(@NguoiGiaoHang)), N'') IS NULL
            THROW 50046, N'Đơn xuất đi giao bắt buộc nhập tên Người giao hàng để kiểm soát nghiệm thu.', 1;

        IF EXISTS (SELECT 1 FROM @ChiTiet WHERE PhanTramGiamGia IS NOT NULL AND (PhanTramGiamGia < 0 OR PhanTramGiamGia > 100))
            THROW 50120, N'Phần trăm giảm giá từng dòng phải nằm trong khoảng từ 0% đến 100%.', 1;

        IF @LoaiDon = 'BanSi' AND EXISTS (SELECT 1 FROM @ChiTiet WHERE ISNULL(PhanTramGiamGia, 0) > 0)
            THROW 50121, N'Đơn bán sỉ đã áp dụng giá sỉ riêng, không hỗ trợ giảm giá % từng dòng.', 1;

        -- Tính giá niêm yết & giảm giá % trên thành tiền từng dòng hoàn toàn từ máy chủ
        DECLARE @DonGiaTinh TABLE (
            MaMH            INT PRIMARY KEY,
            SoLuong         DECIMAL(10,3),
            DonGiaBan       DECIMAL(18,0),
            LoaiGiaApDung   VARCHAR(10),
            PhanTramTuDong  DECIMAL(5,2),
            PhanTramGiamGia DECIMAL(5,2),
            PhanTramGuiLen  DECIMAL(5,2) NULL,
            ThanhTienGoc    DECIMAL(18,0),
            ThanhTien       DECIMAL(18,0)
        );

        ;WITH TongKgTheoNhom AS (
            SELECT mh.MaNhom, SUM(ct.SoLuong) AS TongKgNhom
            FROM @ChiTiet ct
            INNER JOIN dbo.MatHang mh ON ct.MaMH = mh.MaMH
            GROUP BY mh.MaNhom
        ),
        DongTinh AS (
            SELECT
                ct.MaMH,
                ct.SoLuong,
                CASE WHEN @LoaiKH IN ('DaiLy', 'NhaHang') THEN mh.GiaBanSi ELSE mh.GiaBanLe END AS DonGiaBan,
                CASE WHEN @LoaiKH IN ('DaiLy', 'NhaHang') THEN 'GiaSi' ELSE 'GiaLe' END AS LoaiGiaApDung,
                CASE
                    WHEN @LoaiKH = 'KhachLe'
                     AND nh.NguongKgGiaSi IS NOT NULL
                     AND tn.TongKgNhom >= nh.NguongKgGiaSi
                     AND nh.PhanTramGiamGia > 0
                    THEN ROUND(nh.PhanTramGiamGia, 2)
                    ELSE CAST(0 AS DECIMAL(5,2))
                END AS PhanTramTuDong,
                ct.PhanTramGiamGia AS PhanTramGuiLen
            FROM @ChiTiet ct
            INNER JOIN dbo.MatHang mh ON ct.MaMH = mh.MaMH
            INNER JOIN dbo.NhomHang nh ON mh.MaNhom = nh.MaNhom
            INNER JOIN TongKgTheoNhom tn ON mh.MaNhom = tn.MaNhom
        )
        INSERT INTO @DonGiaTinh (MaMH, SoLuong, DonGiaBan, LoaiGiaApDung, PhanTramTuDong, PhanTramGiamGia, PhanTramGuiLen, ThanhTienGoc, ThanhTien)
        SELECT
            d.MaMH,
            d.SoLuong,
            d.DonGiaBan,
            d.LoaiGiaApDung,
            d.PhanTramTuDong,
            CASE
                WHEN @LoaiDon = 'BanSi' THEN CAST(0 AS DECIMAL(5,2))
                WHEN d.PhanTramGuiLen IS NOT NULL THEN ROUND(d.PhanTramGuiLen, 2)
                ELSE d.PhanTramTuDong
            END AS PhanTramGiamGia,
            d.PhanTramGuiLen,
            CAST(ROUND(d.SoLuong * d.DonGiaBan, 0) AS DECIMAL(18,0)) AS ThanhTienGoc,
            CAST(ROUND(d.SoLuong * d.DonGiaBan, 0) AS DECIMAL(18,0))
                - CAST(ROUND(CAST(ROUND(d.SoLuong * d.DonGiaBan, 0) AS DECIMAL(18,0))
                    * (CASE
                        WHEN @LoaiDon = 'BanSi' THEN CAST(0 AS DECIMAL(5,2))
                        WHEN d.PhanTramGuiLen IS NOT NULL THEN ROUND(d.PhanTramGuiLen, 2)
                        ELSE d.PhanTramTuDong
                    END) / 100.0, 0) AS DECIMAL(18,0)) AS ThanhTien
        FROM DongTinh d;

        IF @VaiTro <> 'ChuSoHuu' AND EXISTS (
            SELECT 1 FROM @DonGiaTinh
            WHERE PhanTramGuiLen IS NOT NULL AND ROUND(PhanTramGuiLen, 2) <> PhanTramTuDong
        )
            THROW 50057, N'Chỉ Chủ sở hữu mới có quyền chỉnh sửa tay phần trăm giảm giá.', 1;

        IF (SELECT COUNT(*) FROM @DonGiaTinh) < (SELECT COUNT(*) FROM @ChiTiet)
            THROW 50047, N'Một hoặc nhiều mặt hàng không tồn tại trong hệ thống.', 1;

        IF EXISTS (SELECT 1 FROM @DonGiaTinh WHERE DonGiaBan <= 0)
            THROW 50048, N'Có mặt hàng chưa được thiết lập đơn giá bán (> 0). Vui lòng báo Chủ sở hữu cập nhật bảng giá.', 1;

        DECLARE @TongTien DECIMAL(18,0) = (SELECT SUM(ThanhTien) FROM @DonGiaTinh);

        IF @TrangThai = 1
        BEGIN
            SET @DaThanhToan = 0;
            SET @HinhThucTT  = NULL;
        END
        ELSE
        BEGIN
            IF @DaThanhToan < 0 OR @DaThanhToan > @TongTien
                THROW 50049, N'Số tiền thanh toán không hợp lệ.', 1;

            IF @LoaiKH = 'KhachLe' AND @DaThanhToan < @TongTien
                THROW 50050, N'Khách lẻ bắt buộc thanh toán đủ 100%, không được phép ghi nợ.', 1;

            IF @TongTien = 0
            BEGIN
                SET @DaThanhToan = 0;
                SET @HinhThucTT  = NULL;
            END
            ELSE IF (ISNULL(@HinhThucTT, '') = 'GhiNo' AND @DaThanhToan <> 0)
                 OR (ISNULL(@HinhThucTT, '') IN ('TienMat', 'VietQR') AND @DaThanhToan = 0)
                 OR ISNULL(@HinhThucTT, '') NOT IN ('TienMat', 'VietQR', 'GhiNo')
                THROW 50051, N'Hình thức thanh toán không khớp với số tiền thanh toán ngay.', 1;
        END

        -- 1. Sinh số hóa đơn & Trừ tồn MatHang TRƯỚC (Thứ tự khóa: MatHang -> KhachHang)
        EXEC dbo.usp_Internal_SinhSoChungTu @LoaiChungTu = 'HD', @SoChungTu = @SoHoaDon_Out OUTPUT;

        DECLARE @LogKho TABLE (
            MaMH INT PRIMARY KEY, TonTruoc DECIMAL(10,3), BienDong DECIMAL(10,3), TonSau DECIMAL(10,3),
            GV_LucBan DECIMAL(18,0)
        );

        UPDATE mh
        SET SoLuongTon = mh.SoLuongTon - dg.SoLuong
        OUTPUT inserted.MaMH, deleted.SoLuongTon, -dg.SoLuong, inserted.SoLuongTon, deleted.GiaVonBinhQuan
        INTO @LogKho
        FROM dbo.MatHang mh
        INNER JOIN @DonGiaTinh dg ON mh.MaMH = dg.MaMH
        WHERE mh.SoLuongTon >= dg.SoLuong AND mh.TrangThai = 1;

        DECLARE @rcKho INT = @@ROWCOUNT;
        IF @rcKho < (SELECT COUNT(*) FROM @DonGiaTinh)
        BEGIN
            DECLARE @ErrMsg NVARCHAR(400);
            SELECT TOP 1 @ErrMsg = N'Mặt hàng "' + mh.TenMH + N'" chỉ còn '
                + CAST(mh.SoLuongTon AS NVARCHAR(20)) + N' kg, không đủ xuất '
                + CAST(dg.SoLuong AS NVARCHAR(20)) + N' kg.'
            FROM @DonGiaTinh dg
            INNER JOIN dbo.MatHang mh ON mh.MaMH = dg.MaMH
            WHERE mh.SoLuongTon < dg.SoLuong OR mh.TrangThai = 0;

            IF @ErrMsg IS NULL SET @ErrMsg = N'Mặt hàng không khả dụng để xuất bán.';
            THROW 50052, @ErrMsg, 1;
        END

        INSERT INTO dbo.TheKho (MaMH, LoaiGiaoDich, SoChungTu, TonTruoc, SoLuongBienDong, TonSau, GiaVonTruoc, GiaVonSau, NguoiThucHien)
        SELECT MaMH, 'XUAT_BAN', @SoHoaDon_Out, TonTruoc, BienDong, TonSau, GV_LucBan, GV_LucBan, @MaNV
        FROM @LogKho;

        -- 2. Lưu Hóa đơn & Chi tiết Hóa đơn
        INSERT INTO dbo.HoaDon (
            SoHoaDon, MaKH, MaNV, LoaiDon, NguoiGiaoHang, TongTien, TienTamThu, DaThanhToan,
            HinhThucTT, MaVietQR, GhiChu, TrangThai, NgayHoanTat
        )
        VALUES (
            @SoHoaDon_Out, @MaKH, @MaNV, @LoaiDon,
            CASE WHEN @TrangThai = 1 THEN LTRIM(RTRIM(@NguoiGiaoHang)) ELSE NULL END,
            @TongTien, 0, @DaThanhToan, @HinhThucTT, @MaVietQR, @GhiChu, @TrangThai,
            CASE WHEN @TrangThai = 3 THEN SYSDATETIME() ELSE NULL END
        );

        SET @MaHD_Out = SCOPE_IDENTITY();

        INSERT INTO dbo.ChiTietHoaDon (MaHD, MaMH, SoLuongXuat, SoLuongThucNhan, DonGiaBan, LoaiGiaApDung, PhanTramGiamGia, GiaVonLucBan)
        SELECT @MaHD_Out, dg.MaMH, dg.SoLuong, dg.SoLuong, dg.DonGiaBan, dg.LoaiGiaApDung, dg.PhanTramGiamGia, lk.GV_LucBan
        FROM @DonGiaTinh dg
        INNER JOIN @LogKho lk ON dg.MaMH = lk.MaMH;

        -- 3. Khóa KhachHang & ghi thu/công nợ qua SP nội bộ nếu hoàn tất ngay
        IF @TrangThai = 3
        BEGIN
            DECLARE @GhiChuThu NVARCHAR(300) = N'Thu ngay theo ' + @SoHoaDon_Out;
            EXEC dbo.usp_Internal_GhiNhanThuVaCongNoKH
                @MaHD = @MaHD_Out, @SoHoaDon = @SoHoaDon_Out, @MaKH = @MaKH, @LoaiDon = @LoaiDon,
                @MaNV = @MaNV, @TongTien = @TongTien, @DaThanhToan = @DaThanhToan,
                @HinhThucTT = @HinhThucTT, @GhiChuThu = @GhiChuThu;
        END

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- SP 17 (MAKER - Nhân viên): Nghiệm thu đơn sỉ (ĐÃ VÁ LỖI NULL & GHI LichSuNghiemThu)
CREATE OR ALTER PROCEDURE dbo.usp_NghiemThuDonSi
    @MaHD           BIGINT,
    @MaNVNghiemThu  INT,
    @SoTienKhachGui DECIMAL(18,0),
    @HinhThucTT     VARCHAR(20) = NULL,
    @GhiChu         NVARCHAR(300) = NULL,
    @KetQuaGiao     dbo.UDT_NghiemThuChiTiet READONLY
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaNVNghiemThu AND TrangThai = 1)
            THROW 50117, N'Tài khoản người nghiệm thu không hợp lệ hoặc đã bị khóa.', 1;

        DECLARE @TrangThai TINYINT, @MaKH INT, @SoHoaDon VARCHAR(30), @LoaiDon VARCHAR(10);
        SELECT @TrangThai = hd.TrangThai, @MaKH = hd.MaKH, @SoHoaDon = hd.SoHoaDon, @LoaiDon = hd.LoaiDon
        FROM dbo.HoaDon hd WITH (UPDLOCK, ROWLOCK)
        WHERE hd.MaHD = @MaHD;

        IF @TrangThai IS NULL OR @TrangThai <> 1
            THROW 50053, N'Chỉ được nghiệm thu hóa đơn sỉ đang ở trạng thái Đang giao.', 1;

        IF EXISTS (
            SELECT 1 FROM @KetQuaGiao kq
            LEFT JOIN dbo.ChiTietHoaDon ct ON kq.MaCTHD = ct.MaCTHD AND ct.MaHD = @MaHD
            WHERE ct.MaCTHD IS NULL
        )
            THROW 50054, N'Chi tiết nghiệm thu không thuộc hóa đơn đang chọn.', 1;

        UPDATE ct
        SET ct.SoLuongThucNhan = kq.SoLuongThucNhan
        FROM dbo.ChiTietHoaDon ct
        INNER JOIN @KetQuaGiao kq ON ct.MaCTHD = kq.MaCTHD
        WHERE ct.MaHD = @MaHD;

        DECLARE @TongTienThucTe DECIMAL(18,0), @TongKgNhan DECIMAL(10,3), @TongKgHoan DECIMAL(10,3);
        SELECT
            @TongTienThucTe = SUM(ThanhTienThucTe),
            @TongKgNhan     = SUM(SoLuongThucNhan),
            @TongKgHoan     = SUM(SoLuongHoan)
        FROM dbo.ChiTietHoaDon WHERE MaHD = @MaHD;

        IF @SoTienKhachGui < 0 OR @SoTienKhachGui > @TongTienThucTe
            THROW 50055, N'Số tiền khách gửi vượt quá tổng tiền thực nhận.', 1;

        DECLARE @HT_Chuan VARCHAR(20) = CASE
            WHEN @TongTienThucTe = 0 THEN NULL
            WHEN @SoTienKhachGui = 0 THEN 'GhiNo'
            ELSE @HinhThucTT
        END;

        -- ĐÃ VÁ LỖI V2: Dùng ISNULL để không lọt NULL qua NOT IN
        IF @SoTienKhachGui > 0 AND ISNULL(@HT_Chuan, '') NOT IN ('TienMat', 'VietQR')
            THROW 50056, N'Vui lòng chọn hình thức thanh toán (Tiền mặt hoặc VietQR) cho số tiền khách gửi.', 1;

        DECLARE @LanThu INT = ISNULL((SELECT MAX(LanThu) FROM dbo.LichSuNghiemThu WHERE MaHD = @MaHD), 0) + 1;

        IF @TongKgHoan = 0
        BEGIN
            UPDATE dbo.HoaDon
            SET TongTien = @TongTienThucTe, TienTamThu = 0, DaThanhToan = @SoTienKhachGui,
                HinhThucTT = @HT_Chuan, NguoiNghiemThu = @MaNVNghiemThu,
                NgayHoanTat = SYSDATETIME(), LyDoTuChoi = NULL, TrangThai = 3
            WHERE MaHD = @MaHD;

            DECLARE @GhiChuThu NVARCHAR(300) = N'Thu khi nghiệm thu ' + @SoHoaDon;
            EXEC dbo.usp_Internal_GhiNhanThuVaCongNoKH
                @MaHD = @MaHD, @SoHoaDon = @SoHoaDon, @MaKH = @MaKH, @LoaiDon = @LoaiDon,
                @MaNV = @MaNVNghiemThu, @TongTien = @TongTienThucTe, @DaThanhToan = @SoTienKhachGui,
                @HinhThucTT = @HT_Chuan, @GhiChuThu = @GhiChuThu;
        END
        ELSE
        BEGIN
            UPDATE dbo.HoaDon
            SET TongTien = @TongTienThucTe, TienTamThu = @SoTienKhachGui, DaThanhToan = 0,
                HinhThucTT = @HT_Chuan, NguoiNghiemThu = @MaNVNghiemThu,
                LyDoTuChoi = NULL, TrangThai = 2
            WHERE MaHD = @MaHD;
        END

        INSERT INTO dbo.LichSuNghiemThu (MaHD, LanThu, HanhDong, NguoiThucHien, TongKgThucNhan, TongKgHoan, TienTamThu, GhiChu)
        VALUES (@MaHD, @LanThu, 'NGHIEM_THU', @MaNVNghiemThu, @TongKgNhan, @TongKgHoan, @SoTienKhachGui, @GhiChu);

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- SP 18 (CHECKER - Chủ sở hữu): Duyệt hàng hoàn (Dùng SP nội bộ nhập kho & ghi công nợ)
CREATE OR ALTER PROCEDURE dbo.usp_DuyetHoanHangDonSi_ChuSoHuu
    @MaHD            BIGINT,
    @MaNguoiDuyet    INT,
    @DaThanhToanChot DECIMAL(18,0) = NULL,
    @HinhThucTTChot  VARCHAR(20)   = NULL,
    @GhiChuDuyet     NVARCHAR(300) = NULL,
    @DanhSachXuLy    dbo.UDT_XuLyHangHoan READONLY
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaNguoiDuyet AND VaiTro = 'ChuSoHuu' AND TrangThai = 1)
            THROW 50057, N'Chỉ Chủ sở hữu mới có quyền phê duyệt hàng hoàn.', 1;

        DECLARE @TrangThai TINYINT, @MaKH INT, @LoaiDon VARCHAR(10), @SoHoaDon VARCHAR(30),
                @TongTien DECIMAL(18,0), @TienTamThu DECIMAL(18,0), @HinhThucCu VARCHAR(20);

        SELECT @TrangThai = hd.TrangThai, @MaKH = hd.MaKH, @LoaiDon = hd.LoaiDon,
               @SoHoaDon = hd.SoHoaDon, @TongTien = hd.TongTien,
               @TienTamThu = hd.TienTamThu, @HinhThucCu = hd.HinhThucTT
        FROM dbo.HoaDon hd WITH (UPDLOCK, ROWLOCK)
        WHERE hd.MaHD = @MaHD;

        IF @TrangThai IS NULL OR @TrangThai <> 2
            THROW 50058, N'Hóa đơn không ở trạng thái Chờ duyệt hoàn hàng.', 1;

        IF EXISTS (
            SELECT 1 FROM @DanhSachXuLy xl
            LEFT JOIN dbo.ChiTietHoaDon ct ON xl.MaCTHD = ct.MaCTHD AND ct.MaHD = @MaHD
            WHERE ct.MaCTHD IS NULL
        )
            THROW 50059, N'Danh sách xử lý chứa dòng chi tiết không thuộc hóa đơn này.', 1;

        -- Đối chiếu MỌI dòng của hóa đơn (dòng SoLuongHoan = 0 bắt buộc tổng xử lý = 0)
        IF EXISTS (
            SELECT ct.MaCTHD
            FROM dbo.ChiTietHoaDon ct
            LEFT JOIN (
                SELECT MaCTHD, SUM(SoLuong) AS TongSLXuLy
                FROM @DanhSachXuLy
                GROUP BY MaCTHD
            ) xl ON ct.MaCTHD = xl.MaCTHD
            WHERE ct.MaHD = @MaHD
              AND ISNULL(xl.TongSLXuLy, 0) <> ct.SoLuongHoan
        )
            THROW 50060, N'Tổng trọng lượng xử lý hàng hoàn không khớp với số lượng hoàn trên từng dòng hóa đơn.', 1;

        IF EXISTS (
            SELECT 1 FROM @DanhSachXuLy xl
            LEFT JOIN dbo.MatHang mhDich ON xl.MaMHDich = mhDich.MaMH
            WHERE xl.HuongXuLy = 2
              AND (mhDich.MaMH IS NULL OR mhDich.TrangThai = 0 OR mhDich.GiaThuMua <= 0)
        )
            THROW 50061, N'Mã hàng thanh lý đích không hợp lệ hoặc chưa cấu hình Giá thu mua (> 0).', 1;

        DECLARE @TT_Chot DECIMAL(18,0) = COALESCE(@DaThanhToanChot, @TienTamThu);
        IF @TT_Chot < 0 OR @TT_Chot > @TongTien
            THROW 50062, N'Số tiền thanh toán chốt vượt quá tổng tiền thực nhận.', 1;

        DECLARE @HT_Chot VARCHAR(20) = CASE
            WHEN @TongTien = 0 THEN NULL
            WHEN @TT_Chot  = 0 THEN 'GhiNo'
            ELSE COALESCE(@HinhThucTTChot, @HinhThucCu)
        END;

        -- ĐÃ VÁ LỖI V2: Chặn an toàn khi @HT_Chot là NULL
        IF @TT_Chot > 0 AND ISNULL(@HT_Chot, '') NOT IN ('TienMat', 'VietQR')
            THROW 50063, N'Hình thức thanh toán chốt phải là Tiền mặt hoặc VietQR.', 1;

        -- 1. Lưu XuLyHangHoan (Giả định: giá thu hồi hàng chuyển thanh lý = MIN(GiaVonLucBan, mhDich.GiaThuMua))
        INSERT INTO dbo.XuLyHangHoan (MaCTHD, SoLuong, HuongXuLy, MaMHDich, GiaTriThietHai, GhiChu, NguoiXuLy)
        SELECT
            xl.MaCTHD, xl.SoLuong, xl.HuongXuLy, xl.MaMHDich,
            CASE
                WHEN xl.HuongXuLy = 3 THEN CAST(ROUND(xl.SoLuong * ct.GiaVonLucBan, 0) AS DECIMAL(18,0))
                WHEN xl.HuongXuLy = 2 THEN
                    CASE WHEN ct.GiaVonLucBan > mhDich.GiaThuMua
                         THEN CAST(ROUND(xl.SoLuong * (ct.GiaVonLucBan - mhDich.GiaThuMua), 0) AS DECIMAL(18,0))
                         ELSE 0 END
                ELSE 0
            END,
            xl.GhiChu, @MaNguoiDuyet
        FROM @DanhSachXuLy xl
        INNER JOIN dbo.ChiTietHoaDon ct ON xl.MaCTHD = ct.MaCTHD
        LEFT  JOIN dbo.MatHang mhDich   ON xl.MaMHDich = mhDich.MaMH;

        -- 2. Nhập lại kho qua SP nội bộ thành 2 lượt tách bạch nhãn TheKho (Thứ tự khóa: MatHang -> KhachHang)
        -- Lượt 1: Nhập lại mã gốc (HuongXuLy = 1, cho phép mặt hàng gốc đã ngừng bán)
        DECLARE @DanhSachNhapGoc dbo.UDT_Internal_NhapKho;
        INSERT INTO @DanhSachNhapGoc (MaMH, SoLuong, DonGiaVon, LoaiGiaoDich)
        SELECT ct.MaMH, xl.SoLuong, ct.GiaVonLucBan, 'HOAN_NHAP_GOC'
        FROM @DanhSachXuLy xl
        INNER JOIN dbo.ChiTietHoaDon ct ON xl.MaCTHD = ct.MaCTHD
        WHERE xl.HuongXuLy = 1;

        IF EXISTS (SELECT 1 FROM @DanhSachNhapGoc)
            EXEC dbo.usp_Internal_NhapKhoVaTheKho
                @SoChungTu = @SoHoaDon, @NguoiThucHien = @MaNguoiDuyet,
                @GhiChu = @GhiChuDuyet, @ChoPhepHangNgungBan = 1, @DanhSach = @DanhSachNhapGoc;

        -- Lượt 2: Chuyển sang mã thanh lý đích (HuongXuLy = 2, mã đích bắt buộc đang hoạt động)
        DECLARE @DanhSachChuyenMa dbo.UDT_Internal_NhapKho;
        INSERT INTO @DanhSachChuyenMa (MaMH, SoLuong, DonGiaVon, LoaiGiaoDich)
        SELECT
            xl.MaMHDich,
            xl.SoLuong,
            CASE WHEN ct.GiaVonLucBan < mhDich.GiaThuMua THEN ct.GiaVonLucBan ELSE mhDich.GiaThuMua END,
            'HOAN_CHUYEN_MA'
        FROM @DanhSachXuLy xl
        INNER JOIN dbo.ChiTietHoaDon ct ON xl.MaCTHD = ct.MaCTHD
        INNER JOIN dbo.MatHang mhDich   ON xl.MaMHDich = mhDich.MaMH
        WHERE xl.HuongXuLy = 2;

        IF EXISTS (SELECT 1 FROM @DanhSachChuyenMa)
            EXEC dbo.usp_Internal_NhapKhoVaTheKho
                @SoChungTu = @SoHoaDon, @NguoiThucHien = @MaNguoiDuyet,
                @GhiChu = @GhiChuDuyet, @ChoPhepHangNgungBan = 0, @DanhSach = @DanhSachChuyenMa;

        -- 3. Chốt Hóa đơn & ghi thu/công nợ qua SP nội bộ
        UPDATE dbo.HoaDon
        SET TienTamThu = 0, DaThanhToan = @TT_Chot, HinhThucTT = @HT_Chot,
            NguoiDuyet = @MaNguoiDuyet, NgayDuyet = SYSDATETIME(),
            NgayHoanTat = SYSDATETIME(), TrangThai = 3
        WHERE MaHD = @MaHD;

        DECLARE @GhiChuThu NVARCHAR(300) = N'Thu sau duyệt nghiệm thu ' + @SoHoaDon;
        EXEC dbo.usp_Internal_GhiNhanThuVaCongNoKH
            @MaHD = @MaHD, @SoHoaDon = @SoHoaDon, @MaKH = @MaKH, @LoaiDon = @LoaiDon,
            @MaNV = @MaNguoiDuyet, @TongTien = @TongTien, @DaThanhToan = @TT_Chot,
            @HinhThucTT = @HT_Chot, @GhiChuThu = @GhiChuThu;

        -- 4. Lưu nhật ký duyệt nghiệm thu
        DECLARE @TongKgNhan DECIMAL(10,3), @TongKgHoan DECIMAL(10,3);
        SELECT @TongKgNhan = SUM(SoLuongThucNhan), @TongKgHoan = SUM(SoLuongHoan)
        FROM dbo.ChiTietHoaDon WHERE MaHD = @MaHD;

        DECLARE @LanThu INT = ISNULL((SELECT MAX(LanThu) FROM dbo.LichSuNghiemThu WHERE MaHD = @MaHD), 0) + 1;
        INSERT INTO dbo.LichSuNghiemThu (MaHD, LanThu, HanhDong, NguoiThucHien, TongKgThucNhan, TongKgHoan, TienTamThu, GhiChu)
        VALUES (@MaHD, @LanThu, 'DUYET_HOAN', @MaNguoiDuyet, @TongKgNhan, @TongKgHoan, @TT_Chot, @GhiChuDuyet);

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- SP 19 (CHECKER - Chủ sở hữu): Từ chối nghiệm thu sai & lưu lịch sử trước khi reset
CREATE OR ALTER PROCEDURE dbo.usp_TuChoiNghiemThuDonSi_ChuSoHuu
    @MaHD       BIGINT,
    @MaChuSoHuu INT,
    @LyDoTuChoi NVARCHAR(300)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NULLIF(LTRIM(RTRIM(@LyDoTuChoi)), N'') IS NULL
        THROW 50064, N'Vui lòng nhập lý do từ chối nghiệm thu.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaChuSoHuu AND VaiTro = 'ChuSoHuu' AND TrangThai = 1)
            THROW 50065, N'Chỉ Chủ sở hữu mới có quyền từ chối nghiệm thu.', 1;

        DECLARE @TrangThai TINYINT, @TienTamThuCu DECIMAL(18,0);
        SELECT @TrangThai = TrangThai, @TienTamThuCu = TienTamThu
        FROM dbo.HoaDon WITH (UPDLOCK, ROWLOCK) WHERE MaHD = @MaHD;

        IF @TrangThai IS NULL OR @TrangThai <> 2
            THROW 50066, N'Chỉ được từ chối hóa đơn đang ở trạng thái Chờ duyệt hoàn hàng.', 1;

        -- Chụp số liệu bị từ chối vào LichSuNghiemThu TRƯỚC khi khôi phục lại chi tiết
        DECLARE @TongKgNhanCu DECIMAL(10,3), @TongKgHoanCu DECIMAL(10,3);
        SELECT @TongKgNhanCu = SUM(SoLuongThucNhan), @TongKgHoanCu = SUM(SoLuongHoan)
        FROM dbo.ChiTietHoaDon WHERE MaHD = @MaHD;

        DECLARE @LanThu INT = ISNULL((SELECT MAX(LanThu) FROM dbo.LichSuNghiemThu WHERE MaHD = @MaHD), 0) + 1;
        INSERT INTO dbo.LichSuNghiemThu (MaHD, LanThu, HanhDong, NguoiThucHien, TongKgThucNhan, TongKgHoan, TienTamThu, GhiChu)
        VALUES (@MaHD, @LanThu, 'TU_CHOI', @MaChuSoHuu, @TongKgNhanCu, @TongKgHoanCu, @TienTamThuCu, @LyDoTuChoi);

        UPDATE dbo.ChiTietHoaDon SET SoLuongThucNhan = SoLuongXuat WHERE MaHD = @MaHD;

        DECLARE @TongTienGoc DECIMAL(18,0) = (SELECT SUM(ThanhTienThucTe) FROM dbo.ChiTietHoaDon WHERE MaHD = @MaHD);

        UPDATE dbo.HoaDon
        SET TrangThai = 1, TongTien = @TongTienGoc, TienTamThu = 0, HinhThucTT = NULL,
            NguoiDuyet = @MaChuSoHuu, NgayDuyet = SYSDATETIME(), LyDoTuChoi = @LyDoTuChoi
        WHERE MaHD = @MaHD;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- SP 20: Hủy hóa đơn (Chỉ Chủ sở hữu – ĐÃ SỬA THỨ TỰ KHÓA: MatHang TRƯỚC -> KhachHang SAU & tính lại giá vốn nhất quán)
CREATE OR ALTER PROCEDURE dbo.usp_HuyHoaDon_ChuSoHuu
    @MaHD       BIGINT,
    @MaChuSoHuu INT,
    @LyDoHuy    NVARCHAR(300)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NULLIF(LTRIM(RTRIM(@LyDoHuy)), N'') IS NULL
        THROW 50067, N'Vui lòng nhập lý do hủy hóa đơn.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaChuSoHuu AND VaiTro = 'ChuSoHuu' AND TrangThai = 1)
            THROW 50068, N'Chỉ Chủ sở hữu mới có quyền hủy hóa đơn.', 1;

        DECLARE @TrangThai TINYINT, @MaKH INT, @LoaiDon VARCHAR(10), @SoHoaDon VARCHAR(30),
                @TongTien DECIMAL(18,0), @DaThanhToan DECIMAL(18,0), @ConNo DECIMAL(18,0);

        SELECT @TrangThai = hd.TrangThai, @MaKH = hd.MaKH, @LoaiDon = hd.LoaiDon,
               @SoHoaDon = hd.SoHoaDon, @TongTien = hd.TongTien,
               @DaThanhToan = hd.DaThanhToan, @ConNo = hd.ConNo
        FROM dbo.HoaDon hd WITH (UPDLOCK, ROWLOCK)
        WHERE hd.MaHD = @MaHD;

        IF @TrangThai IS NULL OR @TrangThai = 4
            THROW 50069, N'Hóa đơn không tồn tại hoặc đã bị hủy trước đó.', 1;

        -- BƯỚC 1: LUÔN KHÓA & HOÀN KHO MatHang TRƯỚC (Tính lại giá vốn bình quân theo GiaVonLucBan)
        DECLARE @DanhSachHoan dbo.UDT_Internal_NhapKho;

        IF @TrangThai IN (1, 2)
        BEGIN
            INSERT INTO @DanhSachHoan (MaMH, SoLuong, DonGiaVon, LoaiGiaoDich)
            SELECT MaMH, SoLuongXuat, GiaVonLucBan, 'HUY_BAN'
            FROM dbo.ChiTietHoaDon WHERE MaHD = @MaHD;
        END
        ELSE IF @TrangThai = 3
        BEGIN
            -- Với đơn đã hoàn tất, chỉ hoàn phần SoLuongThucNhan (hàng hoàn trước đó đã xử lý qua XuLyHangHoan)
            INSERT INTO @DanhSachHoan (MaMH, SoLuong, DonGiaVon, LoaiGiaoDich)
            SELECT MaMH, SoLuongThucNhan, GiaVonLucBan, 'HUY_BAN'
            FROM dbo.ChiTietHoaDon WHERE MaHD = @MaHD AND SoLuongThucNhan > 0;
        END

        EXEC dbo.usp_Internal_NhapKhoVaTheKho
            @SoChungTu = @SoHoaDon, @NguoiThucHien = @MaChuSoHuu,
            @GhiChu = @LyDoHuy, @ChoPhepHangNgungBan = 1, @DanhSach = @DanhSachHoan;

        -- BƯỚC 2: KHÓA & HOÀN TRỪ CÔNG NỢ KhachHang SAU (Đúng thứ tự MatHang -> KhachHang, tránh AB-BA Deadlock)
        IF @TrangThai = 3
        BEGIN
            IF @LoaiDon = 'BanSi' AND @TongTien > 0
            BEGIN
                DECLARE @LogNo TABLE (DuNoTruoc DECIMAL(18,0), DuNoSau DECIMAL(18,0));
                UPDATE dbo.KhachHang
                SET DuNoPhaiThu = DuNoPhaiThu - @ConNo
                OUTPUT deleted.DuNoPhaiThu, inserted.DuNoPhaiThu INTO @LogNo
                WHERE MaKH = @MaKH AND DuNoPhaiThu >= @ConNo;

                DECLARE @rcNo INT = @@ROWCOUNT;
                IF @rcNo = 0
                    THROW 50070, N'Công nợ của hóa đơn này đã được khách gạch nợ bằng phiếu thu khác. Vui lòng hủy phiếu thu liên quan trước.', 1;

                DECLARE @DuNoCu DECIMAL(18,0) = (SELECT TOP 1 DuNoTruoc FROM @LogNo);
                DECLARE @SoPTLienQuan VARCHAR(30);
                SELECT TOP 1 @SoPTLienQuan = SoPhieuThu FROM dbo.PhieuThu WHERE MaHD = @MaHD AND TrangThai = 1;

                IF @SoPTLienQuan IS NOT NULL
                BEGIN
                    UPDATE dbo.PhieuThu
                    SET TrangThai = 2, NguoiHuy = @MaChuSoHuu, NgayHuy = SYSDATETIME(),
                        LyDoHuy = N'Hủy tự động do hủy ' + @SoHoaDon + N': ' + @LyDoHuy
                    WHERE MaHD = @MaHD AND TrangThai = 1;

                    INSERT INTO dbo.SoCongNo (MaKH, MaNCC, LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu)
                    VALUES (@MaKH, NULL, 'HUY_PHIEU_THU', @SoPTLienQuan, @DuNoCu, @DaThanhToan, 0, @DuNoCu + @DaThanhToan, @MaChuSoHuu, @LyDoHuy);
                END

                INSERT INTO dbo.SoCongNo (MaKH, MaNCC, LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu)
                VALUES (@MaKH, NULL, 'HUY_HOA_DON', @SoHoaDon, @DuNoCu + @DaThanhToan, 0, @TongTien, @DuNoCu - @ConNo, @MaChuSoHuu, @LyDoHuy);
            END
            ELSE IF @DaThanhToan > 0
            BEGIN
                UPDATE dbo.PhieuThu
                SET TrangThai = 2, NguoiHuy = @MaChuSoHuu, NgayHuy = SYSDATETIME(),
                    LyDoHuy = N'Hủy tự động do hủy ' + @SoHoaDon + N': ' + @LyDoHuy
                WHERE MaHD = @MaHD AND TrangThai = 1;
            END
        END

        -- BƯỚC 3: Chuyển Hóa đơn sang Đã hủy (4)
        UPDATE dbo.HoaDon
        SET TrangThai = 4, TienTamThu = 0, NguoiHuy = @MaChuSoHuu, NgayHuy = SYSDATETIME(), LyDoHuy = @LyDoHuy
        WHERE MaHD = @MaHD;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- 7.5. Điều chỉnh tồn kho & Chuyển mã thanh lý tại bể (SP 21 – SP 22)
-- SP 21: Nhập Tồn đầu kỳ (chỉ 1 lần khi SKU chưa có giao dịch) hoặc Điều chỉnh kiểm kê (Chỉ Chủ sở hữu)
CREATE OR ALTER PROCEDURE dbo.usp_DieuChinhTonKho_ChuSoHuu
    @LoaiDieuChinh VARCHAR(20), -- 'TonDauKy' hoặc 'KiemKe'
    @MaChuSoHuu    INT,
    @LyDo          NVARCHAR(300),
    @ChiTiet       dbo.UDT_DieuChinhTon READONLY,
    @SoPhieu_Out   VARCHAR(30) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @LoaiDieuChinh NOT IN ('TonDauKy', 'KiemKe')
        THROW 50071, N'Loại điều chỉnh chỉ chấp nhận TonDauKy hoặc KiemKe.', 1;

    IF NULLIF(LTRIM(RTRIM(@LyDo)), N'') IS NULL OR NOT EXISTS (SELECT 1 FROM @ChiTiet)
        THROW 50072, N'Vui lòng nhập đầy đủ lý do và danh sách mặt hàng điều chỉnh.', 1;

    IF EXISTS (SELECT 1 FROM @ChiTiet WHERE SoLuongBienDong = 0)
        THROW 50073, N'Số lượng biến động điều chỉnh không được bằng 0.', 1;

    IF EXISTS (SELECT MaMH FROM @ChiTiet GROUP BY MaMH HAVING COUNT(*) > 1)
        THROW 50074, N'Danh sách điều chỉnh có mã mặt hàng bị trùng.', 1;

    IF @LoaiDieuChinh = 'TonDauKy' AND EXISTS (SELECT 1 FROM @ChiTiet WHERE SoLuongBienDong <= 0 OR ISNULL(DonGiaVon, 0) <= 0)
        THROW 50075, N'Tồn đầu kỳ bắt buộc có số lượng > 0 và đơn giá vốn > 0.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaChuSoHuu AND VaiTro = 'ChuSoHuu' AND TrangThai = 1)
            THROW 50076, N'Chỉ Chủ sở hữu mới có quyền điều chỉnh tồn kho.', 1;

        -- ĐÃ VÁ LỖI V2: Chặn nhập TonDauKy cho mặt hàng đã phát sinh giao dịch trong TheKho
        IF @LoaiDieuChinh = 'TonDauKy' AND EXISTS (
            SELECT 1 FROM @ChiTiet ct INNER JOIN dbo.TheKho tk ON ct.MaMH = tk.MaMH
        )
            THROW 50077, N'Không thể nhập Tồn đầu kỳ cho mặt hàng đã có lịch sử giao dịch trong Thẻ kho.', 1;

        -- ĐÃ VÁ LỖI V2: Chặn KiemKe tăng khi mặt hàng đang có GiaVonBinhQuan = 0 mà không khai báo DonGiaVon > 0
        IF @LoaiDieuChinh = 'KiemKe' AND EXISTS (
            SELECT 1 FROM @ChiTiet ct INNER JOIN dbo.MatHang mh ON ct.MaMH = mh.MaMH
            WHERE ct.SoLuongBienDong > 0 AND mh.GiaVonBinhQuan = 0 AND ISNULL(ct.DonGiaVon, 0) <= 0
        )
            THROW 50078, N'Mặt hàng kiểm kê tăng đang có giá vốn bằng 0. Vui lòng nhập đơn giá vốn ước tính (> 0).', 1;

        EXEC dbo.usp_Internal_SinhSoChungTu @LoaiChungTu = 'DCT', @SoChungTu = @SoPhieu_Out OUTPUT;

        DECLARE @LogKho TABLE (
            MaMH INT, TonTruoc DECIMAL(10,3), BienDong DECIMAL(10,3), TonSau DECIMAL(10,3),
            GV_Truoc DECIMAL(18,0), GV_Sau DECIMAL(18,0), GiaVonGhiNhan DECIMAL(18,0), ThietHai DECIMAL(18,0)
        );

        UPDATE mh
        SET
            GiaVonBinhQuan = CASE
                WHEN @LoaiDieuChinh = 'TonDauKy' THEN ct.DonGiaVon
                WHEN @LoaiDieuChinh = 'KiemKe' AND ct.SoLuongBienDong > 0 AND mh.GiaVonBinhQuan = 0 THEN ct.DonGiaVon
                ELSE mh.GiaVonBinhQuan
            END,
            SoLuongTon = mh.SoLuongTon + ct.SoLuongBienDong
        OUTPUT
            inserted.MaMH, deleted.SoLuongTon, ct.SoLuongBienDong, inserted.SoLuongTon,
            deleted.GiaVonBinhQuan, inserted.GiaVonBinhQuan,
            -- Lưu đúng đơn giá vốn gốc được áp dụng (không lấy nhầm GV_Sau)
            CASE
                WHEN @LoaiDieuChinh = 'TonDauKy' THEN ct.DonGiaVon
                WHEN @LoaiDieuChinh = 'KiemKe' AND ct.SoLuongBienDong > 0 AND deleted.GiaVonBinhQuan = 0 THEN ct.DonGiaVon
                ELSE deleted.GiaVonBinhQuan
            END,
            CASE
                WHEN @LoaiDieuChinh = 'KiemKe' AND ct.SoLuongBienDong < 0
                THEN CAST(ROUND(ABS(ct.SoLuongBienDong) * deleted.GiaVonBinhQuan, 0) AS DECIMAL(18,0))
                ELSE 0
            END
        INTO @LogKho
        FROM dbo.MatHang mh
        INNER JOIN @ChiTiet ct ON mh.MaMH = ct.MaMH
        WHERE (mh.SoLuongTon + ct.SoLuongBienDong) >= 0;

        DECLARE @rc INT = @@ROWCOUNT;
        IF @rc < (SELECT COUNT(*) FROM @ChiTiet)
            THROW 50079, N'Số lượng điều chỉnh giảm vượt quá tồn kho hiện tại hoặc mặt hàng không tồn tại.', 1;

        DECLARE @TongTH DECIMAL(18,0) = (SELECT SUM(ThietHai) FROM @LogKho);

        INSERT INTO dbo.PhieuDieuChinhTon (SoPhieu, LoaiDieuChinh, NguoiThucHien, LyDo, TongThietHai)
        VALUES (@SoPhieu_Out, @LoaiDieuChinh, @MaChuSoHuu, @LyDo, @TongTH);

        DECLARE @MaPDCT BIGINT = SCOPE_IDENTITY();

        INSERT INTO dbo.ChiTietDieuChinhTon (MaPDCT, MaMH, MaMHDich, SoLuongBienDong, DonGiaVon, GiaTriThietHai)
        SELECT @MaPDCT, MaMH, NULL, BienDong, GiaVonGhiNhan, ThietHai FROM @LogKho;

        INSERT INTO dbo.TheKho (MaMH, LoaiGiaoDich, SoChungTu, TonTruoc, SoLuongBienDong, TonSau, GiaVonTruoc, GiaVonSau, NguoiThucHien, GhiChu)
        SELECT MaMH, CASE WHEN @LoaiDieuChinh = 'TonDauKy' THEN 'TON_DAU_KY' ELSE 'KIEM_KE' END,
               @SoPhieu_Out, TonTruoc, BienDong, TonSau, GV_Truoc, GV_Sau, @MaChuSoHuu, @LyDo
        FROM @LogKho;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- SP 22: Chuyển mã hàng yếu/chết phát sinh tại bể sang mã Thanh lý (Khóa 2 SKU theo thứ tự MaMH tăng dần)
CREATE OR ALTER PROCEDURE dbo.usp_ChuyenMaThanhLy_ChuSoHuu
    @MaMHGoc     INT,
    @MaMHDich    INT,
    @SoLuong     DECIMAL(10,3),
    @MaChuSoHuu  INT,
    @LyDo        NVARCHAR(300),
    @SoPhieu_Out VARCHAR(30) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @SoLuong <= 0 OR @MaMHGoc = @MaMHDich OR NULLIF(LTRIM(RTRIM(@LyDo)), N'') IS NULL
        THROW 50080, N'Thông tin chuyển mã không hợp lệ (số lượng > 0, mã gốc khác mã đích, có lý do).', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaChuSoHuu AND VaiTro = 'ChuSoHuu' AND TrangThai = 1)
            THROW 50081, N'Chỉ Chủ sở hữu mới có quyền chuyển mã thanh lý.', 1;

        -- Khóa cố định 2 dòng MatHang theo thứ tự MaMH tăng dần để tránh AB-BA deadlock
        DECLARE @MinMH INT = CASE WHEN @MaMHGoc < @MaMHDich THEN @MaMHGoc ELSE @MaMHDich END;
        DECLARE @MaxMH INT = CASE WHEN @MaMHGoc > @MaMHDich THEN @MaMHGoc ELSE @MaMHDich END;
        DECLARE @LockDummy INT;
        SELECT @LockDummy = MaMH FROM dbo.MatHang WITH (UPDLOCK, ROWLOCK) WHERE MaMH = @MinMH;
        SELECT @LockDummy = MaMH FROM dbo.MatHang WITH (UPDLOCK, ROWLOCK) WHERE MaMH = @MaxMH;

        DECLARE @GiaThuMuaDich DECIMAL(18,0);
        SELECT @GiaThuMuaDich = GiaThuMua FROM dbo.MatHang WHERE MaMH = @MaMHDich AND TrangThai = 1;
        IF @GiaThuMuaDich IS NULL OR @GiaThuMuaDich <= 0
            THROW 50082, N'Mã thanh lý đích không tồn tại hoặc chưa thiết lập Giá thu mua (> 0).', 1;

        EXEC dbo.usp_Internal_SinhSoChungTu @LoaiChungTu = 'DCT', @SoChungTu = @SoPhieu_Out OUTPUT;

        -- 1. Xuất từ mã gốc
        DECLARE @LogXuat TABLE (TonTruoc DECIMAL(10,3), TonSau DECIMAL(10,3), GiaVonGoc DECIMAL(18,0));
        UPDATE dbo.MatHang
        SET SoLuongTon = SoLuongTon - @SoLuong
        OUTPUT deleted.SoLuongTon, inserted.SoLuongTon, deleted.GiaVonBinhQuan INTO @LogXuat
        WHERE MaMH = @MaMHGoc AND SoLuongTon >= @SoLuong;

        DECLARE @rcX INT = @@ROWCOUNT;
        IF @rcX = 0
            THROW 50083, N'Tồn kho mặt hàng gốc không đủ để chuyển mã thanh lý.', 1;

        DECLARE @GiaVonGoc   DECIMAL(18,0) = (SELECT TOP 1 GiaVonGoc FROM @LogXuat);
        DECLARE @GiaNhapDich DECIMAL(18,0) = CASE WHEN @GiaVonGoc < @GiaThuMuaDich THEN @GiaVonGoc ELSE @GiaThuMuaDich END;
        DECLARE @ThietHai    DECIMAL(18,0) = CAST(ROUND(@SoLuong * (@GiaVonGoc - @GiaNhapDich), 0) AS DECIMAL(18,0));

        INSERT INTO dbo.TheKho (MaMH, LoaiGiaoDich, SoChungTu, TonTruoc, SoLuongBienDong, TonSau, GiaVonTruoc, GiaVonSau, NguoiThucHien, GhiChu)
        SELECT @MaMHGoc, 'CHUYEN_MA_XUAT', @SoPhieu_Out, TonTruoc, -@SoLuong, TonSau, GiaVonGoc, GiaVonGoc, @MaChuSoHuu, @LyDo FROM @LogXuat;

        -- 2. Nhập vào mã đích qua SP nội bộ (tính lại giá vốn & ghi TheKho)
        DECLARE @DanhSachNhap dbo.UDT_Internal_NhapKho;
        INSERT INTO @DanhSachNhap (MaMH, SoLuong, DonGiaVon, LoaiGiaoDich)
        VALUES (@MaMHDich, @SoLuong, @GiaNhapDich, 'CHUYEN_MA_NHAP');

        EXEC dbo.usp_Internal_NhapKhoVaTheKho
            @SoChungTu = @SoPhieu_Out, @NguoiThucHien = @MaChuSoHuu,
            @GhiChu = @LyDo, @ChoPhepHangNgungBan = 0, @DanhSach = @DanhSachNhap;

        -- 3. Lưu phiếu điều chỉnh
        INSERT INTO dbo.PhieuDieuChinhTon (SoPhieu, LoaiDieuChinh, NguoiThucHien, LyDo, TongThietHai)
        VALUES (@SoPhieu_Out, 'ChuyenMaThanhLy', @MaChuSoHuu, @LyDo, @ThietHai);

        DECLARE @MaPDCT BIGINT = SCOPE_IDENTITY();
        INSERT INTO dbo.ChiTietDieuChinhTon (MaPDCT, MaMH, MaMHDich, SoLuongBienDong, DonGiaVon, GiaTriThietHai)
        VALUES (@MaPDCT, @MaMHGoc, @MaMHDich, @SoLuong, @GiaVonGoc, @ThietHai);

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- 7.6. Gạch nợ hai chiều, Hủy phiếu thu/chi & Xác nhận sao kê VietQR (SP 23 – SP 26)
-- SP 23: Lập phiếu thu gạch nợ nhiều đợt (Đại lý / Nhà hàng)
CREATE OR ALTER PROCEDURE dbo.usp_LapPhieuThuNo
    @MaKH           INT,
    @MaNV           INT,
    @SoTien         DECIMAL(18,0),
    @HinhThucTT     VARCHAR(20),
    @GhiChu         NVARCHAR(300) = NULL,
    @MaPT_Out       BIGINT      OUTPUT,
    @SoPhieuThu_Out VARCHAR(30) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @SoTien <= 0
        THROW 50090, N'Số tiền thu nợ phải lớn hơn 0.', 1;

    IF ISNULL(@HinhThucTT, '') NOT IN ('TienMat', 'VietQR')
        THROW 50091, N'Hình thức thu nợ phải là Tiền mặt hoặc VietQR.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaNV AND TrangThai = 1)
            THROW 50118, N'Tài khoản người lập phiếu thu nợ không hợp lệ hoặc đã bị khóa.', 1;

        DECLARE @LogNo TABLE (DuNoTruoc DECIMAL(18,0), DuNoSau DECIMAL(18,0));
        UPDATE dbo.KhachHang
        SET DuNoPhaiThu = DuNoPhaiThu - @SoTien
        OUTPUT deleted.DuNoPhaiThu, inserted.DuNoPhaiThu INTO @LogNo
        WHERE MaKH = @MaKH AND LoaiKhachHang IN ('DaiLy', 'NhaHang') AND DuNoPhaiThu >= @SoTien;

        DECLARE @rc INT = @@ROWCOUNT;
        IF @rc = 0
            THROW 50092, N'Khách hàng không hợp lệ hoặc số tiền thu vượt quá dư nợ hiện tại.', 1;

        EXEC dbo.usp_Internal_SinhSoChungTu @LoaiChungTu = 'PT', @SoChungTu = @SoPhieuThu_Out OUTPUT;

        INSERT INTO dbo.PhieuThu (SoPhieuThu, MaKH, MaHD, MaNV, SoTien, HinhThucTT, GhiChu, TrangThai)
        VALUES (@SoPhieuThu_Out, @MaKH, NULL, @MaNV, @SoTien, @HinhThucTT, @GhiChu, 1);

        SET @MaPT_Out = SCOPE_IDENTITY();

        INSERT INTO dbo.SoCongNo (MaKH, MaNCC, LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu)
        SELECT @MaKH, NULL, 'PHIEU_THU', @SoPhieuThu_Out, DuNoTruoc, 0, @SoTien, DuNoSau, @MaNV, @GhiChu FROM @LogNo;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- SP 24: Lập phiếu chi trả nợ nhiều đợt (Thương lái / Hộ nuôi)
CREATE OR ALTER PROCEDURE dbo.usp_LapPhieuChiTraNo
    @MaNCC          INT,
    @MaNV           INT,
    @SoTien         DECIMAL(18,0),
    @HinhThucTT     VARCHAR(20),
    @GhiChu         NVARCHAR(300) = NULL,
    @MaPC_Out       BIGINT      OUTPUT,
    @SoPhieuChi_Out VARCHAR(30) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @SoTien <= 0
        THROW 50093, N'Số tiền chi trả nợ phải lớn hơn 0.', 1;

    IF ISNULL(@HinhThucTT, '') NOT IN ('TienMat', 'ChuyenKhoan')
        THROW 50094, N'Hình thức chi trả nợ phải là Tiền mặt hoặc Chuyển khoản.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaNV AND TrangThai = 1)
            THROW 50119, N'Tài khoản người lập phiếu chi trả nợ không hợp lệ hoặc đã bị khóa.', 1;

        DECLARE @LogNo TABLE (DuNoTruoc DECIMAL(18,0), DuNoSau DECIMAL(18,0));
        UPDATE dbo.NhaCungCap
        SET DuNoPhaiTra = DuNoPhaiTra - @SoTien
        OUTPUT deleted.DuNoPhaiTra, inserted.DuNoPhaiTra INTO @LogNo
        WHERE MaNCC = @MaNCC AND DuNoPhaiTra >= @SoTien;

        DECLARE @rc INT = @@ROWCOUNT;
        IF @rc = 0
            THROW 50095, N'Nhà cung cấp không tồn tại hoặc số tiền chi vượt quá dư nợ phải trả.', 1;

        EXEC dbo.usp_Internal_SinhSoChungTu @LoaiChungTu = 'PC', @SoChungTu = @SoPhieuChi_Out OUTPUT;

        INSERT INTO dbo.PhieuChi (SoPhieuChi, MaNCC, MaPTM, MaNV, SoTien, HinhThucTT, GhiChu, TrangThai)
        VALUES (@SoPhieuChi_Out, @MaNCC, NULL, @MaNV, @SoTien, @HinhThucTT, @GhiChu, 1);

        SET @MaPC_Out = SCOPE_IDENTITY();

        INSERT INTO dbo.SoCongNo (MaKH, MaNCC, LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu)
        SELECT NULL, @MaNCC, 'PHIEU_CHI', @SoPhieuChi_Out, DuNoTruoc, 0, @SoTien, DuNoSau, @MaNV, @GhiChu FROM @LogNo;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- SP 25: Hủy phiếu thu / chi gạch nợ độc lập (Chỉ Chủ sở hữu – Mã lỗi không trùng Trigger)
CREATE OR ALTER PROCEDURE dbo.usp_HuyPhieuThuChi_ChuSoHuu
    @LoaiPhieu  VARCHAR(10), -- 'PhieuThu' hoặc 'PhieuChi'
    @MaPhieu    BIGINT,
    @MaChuSoHuu INT,
    @LyDoHuy    NVARCHAR(300)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF NULLIF(LTRIM(RTRIM(@LyDoHuy)), N'') IS NULL
        THROW 50096, N'Vui lòng nhập lý do hủy phiếu.', 1;

    BEGIN TRY
        BEGIN TRANSACTION;

        IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaChuSoHuu AND VaiTro = 'ChuSoHuu' AND TrangThai = 1)
            THROW 50097, N'Chỉ Chủ sở hữu mới có quyền hủy phiếu thu/chi.', 1;

        IF @LoaiPhieu = 'PhieuThu'
        BEGIN
            DECLARE @TT1 TINYINT, @MaKH INT, @MaHD BIGINT, @SoTien1 DECIMAL(18,0), @SoPT VARCHAR(30);
            SELECT @TT1 = TrangThai, @MaKH = MaKH, @MaHD = MaHD, @SoTien1 = SoTien, @SoPT = SoPhieuThu
            FROM dbo.PhieuThu WITH (UPDLOCK, ROWLOCK) WHERE MaPT = @MaPhieu;

            IF @TT1 IS NULL OR @TT1 = 2 THROW 50098, N'Phiếu thu không tồn tại hoặc đã hủy.', 1;
            IF @MaHD IS NOT NULL THROW 50100, N'Phiếu thu này gắn với Hóa đơn. Vui lòng hủy Hóa đơn gốc.', 1;

            DECLARE @LogNo1 TABLE (DuNoTruoc DECIMAL(18,0), DuNoSau DECIMAL(18,0));
            UPDATE dbo.KhachHang SET DuNoPhaiThu = DuNoPhaiThu + @SoTien1
            OUTPUT deleted.DuNoPhaiThu, inserted.DuNoPhaiThu INTO @LogNo1 WHERE MaKH = @MaKH;

            UPDATE dbo.PhieuThu SET TrangThai = 2, NguoiHuy = @MaChuSoHuu, NgayHuy = SYSDATETIME(), LyDoHuy = @LyDoHuy
            WHERE MaPT = @MaPhieu;

            INSERT INTO dbo.SoCongNo (MaKH, MaNCC, LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu)
            SELECT @MaKH, NULL, 'HUY_PHIEU_THU', @SoPT, DuNoTruoc, @SoTien1, 0, DuNoSau, @MaChuSoHuu, @LyDoHuy FROM @LogNo1;
        END
        ELSE IF @LoaiPhieu = 'PhieuChi'
        BEGIN
            DECLARE @TT2 TINYINT, @MaNCC INT, @MaPTM BIGINT, @SoTien2 DECIMAL(18,0), @SoPC VARCHAR(30);
            SELECT @TT2 = TrangThai, @MaNCC = MaNCC, @MaPTM = MaPTM, @SoTien2 = SoTien, @SoPC = SoPhieuChi
            FROM dbo.PhieuChi WITH (UPDLOCK, ROWLOCK) WHERE MaPC = @MaPhieu;

            IF @TT2 IS NULL OR @TT2 = 2 THROW 50101, N'Phiếu chi không tồn tại hoặc đã hủy.', 1;
            IF @MaPTM IS NOT NULL THROW 50102, N'Phiếu chi này gắn với Phiếu thu mua. Vui lòng hủy Phiếu thu mua gốc.', 1;

            DECLARE @LogNo2 TABLE (DuNoTruoc DECIMAL(18,0), DuNoSau DECIMAL(18,0));
            UPDATE dbo.NhaCungCap SET DuNoPhaiTra = DuNoPhaiTra + @SoTien2
            OUTPUT deleted.DuNoPhaiTra, inserted.DuNoPhaiTra INTO @LogNo2 WHERE MaNCC = @MaNCC;

            UPDATE dbo.PhieuChi SET TrangThai = 2, NguoiHuy = @MaChuSoHuu, NgayHuy = SYSDATETIME(), LyDoHuy = @LyDoHuy
            WHERE MaPC = @MaPhieu;

            INSERT INTO dbo.SoCongNo (MaKH, MaNCC, LoaiGiaoDich, SoChungTu, DuNoTruoc, PhatSinhTang, PhatSinhGiam, DuNoSau, NguoiThucHien, GhiChu)
            SELECT NULL, @MaNCC, 'HUY_PHIEU_CHI', @SoPC, DuNoTruoc, @SoTien2, 0, DuNoSau, @MaChuSoHuu, @LyDoHuy FROM @LogNo2;
        END
        ELSE
            THROW 50103, N'Loại phiếu không hợp lệ (chỉ nhận PhieuThu hoặc PhieuChi).', 1;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO

-- SP 26: Chủ sở hữu đối chiếu & xác nhận sao kê VietQR
CREATE OR ALTER PROCEDURE dbo.usp_XacNhanSaoKeVietQR_ChuSoHuu
    @MaPT       BIGINT,
    @MaChuSoHuu INT
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS (SELECT 1 FROM dbo.NguoiDung WHERE MaND = @MaChuSoHuu AND VaiTro = 'ChuSoHuu' AND TrangThai = 1)
        THROW 50104, N'Chỉ Chủ sở hữu mới có quyền xác nhận sao kê ngân hàng.', 1;

    UPDATE dbo.PhieuThu
    SET DaXacNhanSaoKe = 1, NguoiXacNhanSaoKe = @MaChuSoHuu, NgayXacNhanSaoKe = SYSDATETIME()
    WHERE MaPT = @MaPT AND HinhThucTT = 'VietQR' AND TrangThai = 1 AND DaXacNhanSaoKe = 0;

    DECLARE @rc INT = @@ROWCOUNT;
    IF @rc = 0
        THROW 50105, N'Phiếu thu VietQR không tồn tại, đã hủy hoặc đã được xác nhận sao kê trước đó.', 1;
END;
GO

