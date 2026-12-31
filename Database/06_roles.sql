/* TODO - Vấn đề 4 (Để test phá lỗi ở Lab 05 rồi mới vá):
   1. Test usp_NghiemThuDonSi:
      - Truyền trùng 2 dòng cùng MaCTHD -> xem SQL tự chọn cập nhật số nào.
      - Hóa đơn có 2 món nhưng chỉ truyền 1 món -> xem món bị thiếu có tự hiểu là giao đủ không.
      - Truyền SoLuongThucNhan âm hoặc lớn hơn số xuất -> xem lỗi SQL báo ra có khó hiểu không.
   2. Test usp_DuyetHoanHangDonSi_ChuSoHuu:
      - Chọn HuongXuLy = 2 nhưng MaMHDich = đúng MaMH gốc -> xem tồn kho và thiệt hại có bị vô lý không.
      - Truyền SoLuong <= 0 hoặc HuongXuLy = 9 -> xem hệ thống chặn ở đâu.
*/

USE QuanLyThuyHaiSan;
GO

IF DATABASE_PRINCIPAL_ID('role_Staff') IS NULL CREATE ROLE role_Staff;
IF DATABASE_PRINCIPAL_ID('role_Owner') IS NULL CREATE ROLE role_Owner;
GO

/* ============================================================================
   1. QUYỀN CỦA NHÂN VIÊN (role_Staff)
   - Chỉ đọc View an toàn (ẩn giá vốn/giá nhập) và bảng nghiệp vụ bán/mua
   - Chỉ EXECUTE đúng 10 SP vận hành (KHÔNG có quyền gọi các SP *_ChuSoHuu & *_Internal_*)
============================================================================ */
GRANT SELECT ON dbo.vw_MatHang_BanHang   TO role_Staff;
GRANT SELECT ON dbo.vw_CanhBaoTonKho     TO role_Staff;
GRANT SELECT ON dbo.vw_HoaDon_ChoXuLy    TO role_Staff;
GRANT SELECT ON dbo.vw_SoQuyTienMat_Ngay TO role_Staff;

GRANT SELECT ON dbo.NguoiDung (MaND, HoTen, VaiTro, TrangThai) TO role_Staff;
GRANT SELECT ON dbo.KhoBe                TO role_Staff;
GRANT SELECT ON dbo.NhomHang             TO role_Staff;
GRANT SELECT ON dbo.KhachHang            TO role_Staff;
GRANT SELECT ON dbo.NhaCungCap           TO role_Staff;
GRANT SELECT ON dbo.HoaDon               TO role_Staff;
REVOKE SELECT ON dbo.ChiTietHoaDon       FROM role_Staff;
GRANT SELECT ON dbo.ChiTietHoaDon (MaCTHD, MaHD, MaMH, SoLuongXuat, SoLuongThucNhan, SoLuongHoan, DonGiaBan, LoaiGiaApDung, PhanTramGiamGia, ThanhTienThucTe) TO role_Staff;
GRANT SELECT ON dbo.LichSuNghiemThu      TO role_Staff;
GRANT SELECT ON dbo.PhieuThuMua          TO role_Staff;
GRANT SELECT ON dbo.ChiTietThuMua        TO role_Staff;
GRANT SELECT ON dbo.PhieuThu             TO role_Staff;
GRANT SELECT ON dbo.PhieuChi             TO role_Staff;

-- Cấp quyền EXECUTE tường minh cho các SP của Nhân viên + Xác thực + TVP cần dùng
GRANT EXECUTE ON TYPE::dbo.UDT_ChiTietThuMua    TO role_Staff;
GRANT EXECUTE ON TYPE::dbo.UDT_ChiTietBanHang   TO role_Staff;
GRANT EXECUTE ON TYPE::dbo.UDT_NghiemThuChiTiet TO role_Staff;

GRANT EXECUTE ON dbo.usp_DangNhap_LayThongTin   TO role_Staff;
GRANT EXECUTE ON dbo.usp_DangNhap_GhiNhanKetQua TO role_Staff;
GRANT EXECUTE ON dbo.usp_DoiMatKhau             TO role_Staff;
GRANT EXECUTE ON dbo.usp_LuuKhachHang           TO role_Staff;
GRANT EXECUTE ON dbo.usp_LuuNhaCungCap          TO role_Staff;
GRANT EXECUTE ON dbo.usp_LapPhieuThuMua         TO role_Staff;
GRANT EXECUTE ON dbo.usp_LapHoaDonBanHang       TO role_Staff;
GRANT EXECUTE ON dbo.usp_NghiemThuDonSi         TO role_Staff;
GRANT EXECUTE ON dbo.usp_LapPhieuThuNo          TO role_Staff;
GRANT EXECUTE ON dbo.usp_LapPhieuChiTraNo       TO role_Staff;
GO

/* ============================================================================
   2. QUYỀN CỦA CHỦ SỞ HỮU / ADMIN (role_Owner)
   - Đọc toàn bộ 08 View báo cáo/kiểm toán & toàn bộ bảng (ẩn cột MatKhauHash trên NguoiDung)
   - EXECUTE toàn bộ 25 SP nghiệp vụ (không mở 03 SP nội bộ usp_Internal_*)
   - Vẫn KHÔNG có quyền INSERT/UPDATE/DELETE trực tiếp lên bảng
============================================================================ */
GRANT SELECT ON dbo.vw_MatHang_BanHang     TO role_Owner;
GRANT SELECT ON dbo.vw_CanhBaoTonKho       TO role_Owner;
GRANT SELECT ON dbo.vw_HoaDon_ChoXuLy      TO role_Owner;
GRANT SELECT ON dbo.vw_SoQuyTienMat_Ngay   TO role_Owner;
GRANT SELECT ON dbo.vw_VietQR_ChuaDoiSoat  TO role_Owner;
GRANT SELECT ON dbo.vw_LoiNhuanGop_HoaDon  TO role_Owner;
GRANT SELECT ON dbo.vw_BaoCao_PnL_TheoNgay TO role_Owner;
GRANT SELECT ON dbo.vw_KiemToan_SoDu       TO role_Owner;

GRANT SELECT ON dbo.NguoiDung (MaND, TenDangNhap, HoTen, SoDienThoai, VaiTro, SoLanDangNhapSai, KhoaDenLuc, BatBuocDoiMatKhau, TrangThai, NgayTao) TO role_Owner;
GRANT SELECT ON dbo.KhoBe               TO role_Owner;
GRANT SELECT ON dbo.NhomHang            TO role_Owner;
GRANT SELECT ON dbo.MatHang             TO role_Owner;
GRANT SELECT ON dbo.LichSuBangGia       TO role_Owner;
GRANT SELECT ON dbo.NhaCungCap          TO role_Owner;
GRANT SELECT ON dbo.KhachHang           TO role_Owner;
GRANT SELECT ON dbo.PhieuThuMua         TO role_Owner;
GRANT SELECT ON dbo.ChiTietThuMua       TO role_Owner;
GRANT SELECT ON dbo.HoaDon              TO role_Owner;
GRANT SELECT ON dbo.ChiTietHoaDon       TO role_Owner;
GRANT SELECT ON dbo.XuLyHangHoan        TO role_Owner;
GRANT SELECT ON dbo.LichSuNghiemThu     TO role_Owner;
GRANT SELECT ON dbo.PhieuDieuChinhTon   TO role_Owner;
GRANT SELECT ON dbo.ChiTietDieuChinhTon TO role_Owner;
GRANT SELECT ON dbo.PhieuThu            TO role_Owner;
GRANT SELECT ON dbo.PhieuChi            TO role_Owner;
GRANT SELECT ON dbo.TheKho              TO role_Owner;
GRANT SELECT ON dbo.SoCongNo            TO role_Owner;

GRANT EXECUTE ON TYPE::dbo.UDT_ChiTietThuMua    TO role_Owner;
GRANT EXECUTE ON TYPE::dbo.UDT_ChiTietBanHang   TO role_Owner;
GRANT EXECUTE ON TYPE::dbo.UDT_NghiemThuChiTiet TO role_Owner;
GRANT EXECUTE ON TYPE::dbo.UDT_XuLyHangHoan     TO role_Owner;
GRANT EXECUTE ON TYPE::dbo.UDT_DieuChinhTon     TO role_Owner;

-- 10 SP dùng chung với Staff
GRANT EXECUTE ON dbo.usp_DangNhap_LayThongTin   TO role_Owner;
GRANT EXECUTE ON dbo.usp_DangNhap_GhiNhanKetQua TO role_Owner;
GRANT EXECUTE ON dbo.usp_DoiMatKhau             TO role_Owner;
GRANT EXECUTE ON dbo.usp_LuuKhachHang           TO role_Owner;
GRANT EXECUTE ON dbo.usp_LuuNhaCungCap          TO role_Owner;
GRANT EXECUTE ON dbo.usp_LapPhieuThuMua         TO role_Owner;
GRANT EXECUTE ON dbo.usp_LapHoaDonBanHang       TO role_Owner;
GRANT EXECUTE ON dbo.usp_NghiemThuDonSi         TO role_Owner;
GRANT EXECUTE ON dbo.usp_LapPhieuThuNo          TO role_Owner;
GRANT EXECUTE ON dbo.usp_LapPhieuChiTraNo       TO role_Owner;

-- 15 SP đặc quyền chỉ dành cho Chủ sở hữu
GRANT EXECUTE ON dbo.usp_LuuNhomHang_ChuSoHuu          TO role_Owner;
GRANT EXECUTE ON dbo.usp_LuuKhoBe_ChuSoHuu             TO role_Owner;
GRANT EXECUTE ON dbo.usp_LuuNguoiDung_ChuSoHuu         TO role_Owner;
GRANT EXECUTE ON dbo.usp_LuuKhachHang_ChuSoHuu         TO role_Owner;
GRANT EXECUTE ON dbo.usp_TaoMatHangMoi_ChuSoHuu        TO role_Owner;
GRANT EXECUTE ON dbo.usp_CapNhatMatHang_ChuSoHuu       TO role_Owner;
GRANT EXECUTE ON dbo.usp_CapNhatBangGia_ChuSoHuu       TO role_Owner;
GRANT EXECUTE ON dbo.usp_HuyPhieuThuMua_ChuSoHuu       TO role_Owner;
GRANT EXECUTE ON dbo.usp_DuyetHoanHangDonSi_ChuSoHuu   TO role_Owner;
GRANT EXECUTE ON dbo.usp_TuChoiNghiemThuDonSi_ChuSoHuu TO role_Owner;
GRANT EXECUTE ON dbo.usp_HuyHoaDon_ChuSoHuu            TO role_Owner;
GRANT EXECUTE ON dbo.usp_DieuChinhTonKho_ChuSoHuu      TO role_Owner;
GRANT EXECUTE ON dbo.usp_ChuyenMaThanhLy_ChuSoHuu      TO role_Owner;
GRANT EXECUTE ON dbo.usp_HuyPhieuThuChi_ChuSoHuu       TO role_Owner;
GRANT EXECUTE ON dbo.usp_XacNhanSaoKeVietQR_ChuSoHuu   TO role_Owner;
GO