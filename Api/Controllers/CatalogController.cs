using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seafood.Api.Common;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/catalog")]
public sealed class CatalogController : ControllerBase
{
    private readonly ICatalogService _catalog;

    public CatalogController(ICatalogService catalog) => _catalog = catalog;

    // --- Kho bể ---
    [HttpGet("tanks")]
    public async Task<ActionResult<IReadOnlyList<KhoBeDto>>> GetTanks(CancellationToken ct)
        => Ok(await _catalog.GetKhoBeAsync(ct));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpPost("tanks")]
    public async Task<ActionResult<CreatedIdResponse>> SaveTank([FromBody] SaveKhoBeRequest request, CancellationToken ct)
        => Ok(new CreatedIdResponse(await _catalog.SaveKhoBeAsync(User.GetUserId(), request, ct)));

    // --- Nhóm hàng ---
    [HttpGet("categories")]
    public async Task<ActionResult<IReadOnlyList<NhomHangDto>>> GetCategories(CancellationToken ct)
        => Ok(await _catalog.GetNhomHangAsync(ct));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpPost("categories")]
    public async Task<ActionResult<CreatedIdResponse>> SaveCategory([FromBody] SaveNhomHangRequest request, CancellationToken ct)
        => Ok(new CreatedIdResponse(await _catalog.SaveNhomHangAsync(User.GetUserId(), request, ct)));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpDelete("categories/{maNhom:int}")]
    public async Task<IActionResult> DeleteCategory(int maNhom, CancellationToken ct)
    {
        await _catalog.DeleteNhomHangAsync(User.GetUserId(), maNhom, ct);
        return NoContent();
    }

    // --- Mặt hàng (POS an toàn vs Admin đầy đủ) ---
    [HttpGet("products/pos")]
    public async Task<ActionResult<IReadOnlyList<MatHangPosDto>>> GetPosProducts(
        [FromQuery] string? keyword, [FromQuery] int? maNhom, CancellationToken ct)
        => Ok(await _catalog.GetMatHangPosAsync(keyword, maNhom, ct));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpGet("products")]
    public async Task<ActionResult<IReadOnlyList<MatHangAdminDto>>> GetAdminProducts(
        [FromQuery] string? keyword, [FromQuery] int? maNhom, [FromQuery] bool? trangThai, CancellationToken ct)
        => Ok(await _catalog.GetMatHangAdminAsync(keyword, maNhom, trangThai, ct));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpPost("products")]
    public async Task<ActionResult<CreatedIdResponse>> CreateProduct([FromBody] CreateMatHangRequest request, CancellationToken ct)
        => Ok(new CreatedIdResponse(await _catalog.CreateMatHangAsync(User.GetUserId(), request, ct)));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpPut("products/{maMH:int}")]
    public async Task<IActionResult> UpdateProduct(int maMH, [FromBody] UpdateMatHangRequest request, CancellationToken ct)
    {
        await _catalog.UpdateMatHangAsync(User.GetUserId(), maMH, request, ct);
        return NoContent();
    }

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpDelete("products/{maMH:int}")]
    public async Task<ActionResult<DeleteMatHangResponse>> DeleteProduct(int maMH, CancellationToken ct)
        => Ok(await _catalog.DeleteMatHangAsync(User.GetUserId(), maMH, ct));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpPut("products/{maMH:int}/price")]
    public async Task<IActionResult> UpdatePrice(int maMH, [FromBody] UpdatePriceRequest request, CancellationToken ct)
    {
        await _catalog.UpdatePriceAsync(User.GetUserId(), maMH, request, ct);
        return NoContent();
    }

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpGet("products/{maMH:int}/price-history")]
    public async Task<ActionResult<IReadOnlyList<LichSuBangGiaDto>>> GetPriceHistory(int maMH, CancellationToken ct)
        => Ok(await _catalog.GetLichSuBangGiaAsync(maMH, ct));

    // --- Quản lý người dùng (Chủ sở hữu) ---
    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpGet("users")]
    public async Task<ActionResult<IReadOnlyList<NguoiDungDto>>> GetUsers(CancellationToken ct)
        => Ok(await _catalog.GetNguoiDungAsync(ct));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpPost("users")]
    public async Task<ActionResult<CreatedIdResponse>> SaveUser([FromBody] SaveNguoiDungRequest request, CancellationToken ct)
        => Ok(new CreatedIdResponse(await _catalog.SaveNguoiDungAsync(User.GetUserId(), request, ct)));
}
