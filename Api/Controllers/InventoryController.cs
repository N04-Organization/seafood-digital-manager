using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seafood.Api.Common;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/inventory")]
public sealed class InventoryController : ControllerBase
{
    private readonly IInventoryService _inventory;

    public InventoryController(IInventoryService inventory) => _inventory = inventory;

    [HttpGet("low-stock")]
    public async Task<ActionResult<IReadOnlyList<CanhBaoTonKhoDto>>> GetLowStockAlerts(CancellationToken ct)
        => Ok(await _inventory.GetLowStockAlertsAsync(ct));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpGet("ledger")]
    public async Task<ActionResult<IReadOnlyList<TheKhoDto>>> GetStockLedger(
        [FromQuery] int? maMH, [FromQuery] int top = 100, CancellationToken ct = default)
        => Ok(await _inventory.GetStockLedgerAsync(maMH, top, ct));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpPost("adjust")]
    public async Task<ActionResult<VoucherNumberResponse>> AdjustStock([FromBody] DieuChinhTonRequest request, CancellationToken ct)
        => Ok(new VoucherNumberResponse(await _inventory.AdjustStockAsync(User.GetUserId(), request, ct)));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpPost("transfer-liquidation")]
    public async Task<ActionResult<VoucherNumberResponse>> TransferLiquidation([FromBody] ChuyenMaThanhLyRequest request, CancellationToken ct)
        => Ok(new VoucherNumberResponse(await _inventory.TransferToLiquidationAsync(User.GetUserId(), request, ct)));
}
