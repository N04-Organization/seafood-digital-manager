namespace Seafood.Shared.Contracts;

public sealed record LoginRequest(
    string TenDangNhap,
    string MatKhau
);

public sealed record LoginResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    CurrentUserDto User,
    bool BatBuocDoiMatKhau
);

public sealed record CurrentUserDto(
    int MaND,
    string TenDangNhap,
    string HoTen,
    string VaiTro
);

public sealed record ChangePasswordRequest(
    string? MatKhauHienTai,
    string MatKhauMoi
);
