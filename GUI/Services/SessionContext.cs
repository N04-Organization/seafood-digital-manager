using Seafood.Shared.Contracts;

namespace GUI.Services;

public static class SessionContext
{
    public static string? AccessToken { get; private set; }
    public static DateTime ExpiresAtUtc { get; private set; }
    public static CurrentUserDto? CurrentUser { get; private set; }
    public static bool BatBuocDoiMatKhau { get; set; }

    public static bool IsAuthenticated =>
        !string.IsNullOrWhiteSpace(AccessToken)
        && CurrentUser is not null
        && DateTime.UtcNow < ExpiresAtUtc;

    public static bool IsOwner =>
        string.Equals(CurrentUser?.VaiTro, UserRoles.ChuSoHuu, StringComparison.Ordinal);

    public static string VaiTro => CurrentUser?.VaiTro ?? UserRoles.NhanVien;
    public static string HoTen => CurrentUser?.HoTen ?? "Người dùng";

    public static void SetSession(LoginResponse response)
    {
        AccessToken = response.AccessToken;
        ExpiresAtUtc = response.ExpiresAtUtc;
        CurrentUser = response.User;
        BatBuocDoiMatKhau = response.BatBuocDoiMatKhau;
    }

    public static void Clear()
    {
        AccessToken = null;
        ExpiresAtUtc = DateTime.MinValue;
        CurrentUser = null;
        BatBuocDoiMatKhau = false;
    }
}
