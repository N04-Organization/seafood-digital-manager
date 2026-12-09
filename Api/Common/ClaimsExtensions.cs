using System.Security.Claims;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Common;

public static class ClaimsExtensions
{
    public static int GetUserId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? user.FindFirstValue("sub");
        if (!int.TryParse(raw, out var maND))
            throw new BusinessException("UNAUTHORIZED", "Token không hợp lệ hoặc thiếu định danh người dùng.", 401);
        return maND;
    }

    public static string GetUserRole(this ClaimsPrincipal user)
        => user.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

    public static bool IsOwner(this ClaimsPrincipal user)
        => string.Equals(user.GetUserRole(), UserRoles.ChuSoHuu, StringComparison.Ordinal);

    public static string GetUsername(this ClaimsPrincipal user)
        => user.FindFirstValue(ClaimTypes.Name) ?? string.Empty;

    public static string GetFullName(this ClaimsPrincipal user)
        => user.FindFirstValue("full_name") ?? string.Empty;
}
