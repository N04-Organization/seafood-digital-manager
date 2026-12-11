namespace Seafood.Shared.Contracts;

public static class UserRoles
{
    public const string ChuSoHuu = "ChuSoHuu";
    public const string NhanVien = "NhanVien";
}

public static class CustomerTypes
{
    public const string DaiLy = "DaiLy";
    public const string NhaHang = "NhaHang";
    public const string KhachLe = "KhachLe";
}

public static class PaymentMethods
{
    public const string TienMat = "TienMat";
    public const string VietQR = "VietQR";
    public const string ChuyenKhoan = "ChuyenKhoan";
    public const string GhiNo = "GhiNo";
}

public sealed record ApiErrorResponse(
    string Code,
    string Message,
    int? SqlErrorNumber = null
);

public sealed record CreatedIdResponse(int Id);

public sealed record CreatedVoucherResponse(long Id, string SoChungTu);

public sealed record VoucherNumberResponse(string SoPhieu);
