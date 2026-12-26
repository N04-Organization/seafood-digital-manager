using System.Globalization;
using System.Text;
using QRCoder;

namespace GUI.BLL;

public static class VietQRBLL
{
    // Thông tin tài khoản đọc động từ Cấu hình Hệ thống (mặc định TPBANK nếu chưa cấu hình).
    public static string MaNganHangMacDinh => CauHinhHeThongBLL.HienTai.MaBinNganHang;
    public static string TenNganHangMacDinh => CauHinhHeThongBLL.HienTai.TenNganHang;
    public static string SoTaiKhoanMacDinh => CauHinhHeThongBLL.HienTai.SoTaiKhoan;
    public static string ChuTaiKhoanMacDinh => CauHinhHeThongBLL.HienTai.ChuTaiKhoan;
    public static string MaSoThueMacDinh => CauHinhHeThongBLL.HienTai.MaSoThue;

    /// <summary>
    /// Tạo chuỗi VietQR chuẩn EMVCo / NAPAS 247 (QR động kèm số tiền và nội dung chuyển khoản).
    /// </summary>
    public static string TaoChuoiVietQR(
        string maBinNganHang,
        string soTaiKhoan,
        decimal soTien,
        string noiDungChuyenKhoan)
    {
        string dinhDanhNganHang = TaoTLV("00", maBinNganHang.Trim()) + TaoTLV("01", soTaiKhoan.Trim());
        string thongTinThuHuong =
            TaoTLV("00", "A000000727") +
            TaoTLV("01", dinhDanhNganHang) +
            TaoTLV("02", "QRIBFTTA");

        StringBuilder sb = new();
        sb.Append(TaoTLV("00", "01"));
        sb.Append(TaoTLV("01", "12"));
        sb.Append(TaoTLV("38", thongTinThuHuong));
        sb.Append(TaoTLV("53", "704"));

        long soTienNguyen = (long)Math.Round(soTien, 0, MidpointRounding.AwayFromZero);
        if (soTienNguyen > 0)
        {
            sb.Append(TaoTLV("54", soTienNguyen.ToString(CultureInfo.InvariantCulture)));
        }

        sb.Append(TaoTLV("58", "VN"));

        string noiDungSach = ChuanHoaNoiDungChuyenKhoan(noiDungChuyenKhoan, 50);
        if (!string.IsNullOrEmpty(noiDungSach))
        {
            sb.Append(TaoTLV("62", TaoTLV("08", noiDungSach)));
        }

        sb.Append("6304");
        ushort crc = TinhCrc16CcittFalse(sb.ToString());
        sb.Append(crc.ToString("X4", CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    /// <summary>
    /// Tính mã kiểm tra CRC-16/CCITT-FALSE (poly 0x1021, init 0xFFFF, xorOut 0x0000).
    /// </summary>
    public static ushort TinhCrc16CcittFalse(string input)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(input);
        ushort crc = 0xFFFF;

        foreach (byte b in bytes)
        {
            crc ^= (ushort)(b << 8);
            for (int bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x8000) != 0
                    ? (ushort)((crc << 1) ^ 0x1021)
                    : (ushort)(crc << 1);
            }
        }

        return crc;
    }

    public static string TaoNoiDungChuyenKhoan(string maChungTu, string? tenKhachHang = null)
    {
        return TaoNoiDungChuyenKhoanTheoMau(
            CauHinhHeThongBLL.HienTai.MauNoiDungChuyenKhoan,
            maChungTu,
            tenKhachHang);
    }

    public static string TaoNoiDungChuyenKhoanTheoMau(string? mau, string maChungTu, string? tenKhachHang = null)
    {
        string template = string.IsNullOrWhiteSpace(mau) ? "TT {MaDon}" : mau.Trim();
        string raw = template
            .Replace("{MaDon}", maChungTu.Trim(), StringComparison.OrdinalIgnoreCase)
            .Replace("{TenKH}", (tenKhachHang ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);

        string sach = ChuanHoaNoiDungChuyenKhoan(raw, 50);
        return string.IsNullOrWhiteSpace(sach) ? $"TT {maChungTu.Trim()}" : sach.ToUpperInvariant();
    }

    public static byte[] TaoAnhQRPngBytes(string payload, int pixelsPerModule = 10)
    {
        using QRCodeGenerator generator = new();
        using QRCodeData qrData = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        using PngByteQRCode qrCode = new(qrData);
        return qrCode.GetGraphic(pixelsPerModule, drawQuietZones: true);
    }

    private static string TaoTLV(string tag, string value)
    {
        string length = value.Length.ToString("D2", CultureInfo.InvariantCulture);
        return $"{tag}{length}{value}";
    }

    private static string ChuanHoaNoiDungChuyenKhoan(string? input, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        string khongDau = BoDauTiengViet(input);
        StringBuilder sb = new(khongDau.Length);
        foreach (char c in khongDau)
        {
            if (char.IsAsciiLetterOrDigit(c) || c == ' ' || c == '-')
            {
                sb.Append(c);
            }
        }

        string ketQua = sb.ToString().Trim();
        return ketQua.Length > maxLength ? ketQua[..maxLength] : ketQua;
    }

    private static string BoDauTiengViet(string text)
    {
        string normalized = text.Normalize(NormalizationForm.FormD);
        StringBuilder sb = new(normalized.Length);

        foreach (char c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            sb.Append(c switch
            {
                'đ' => 'd',
                'Đ' => 'D',
                _ => c
            });
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
