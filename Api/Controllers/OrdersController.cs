using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seafood.Api.Common;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/orders")]
public sealed class OrdersController : ControllerBase
{
    private readonly IOrderService _orders;

    public OrdersController(IOrderService orders) => _orders = orders;

    [HttpGet("pending")]
    public async Task<ActionResult<IReadOnlyList<HoaDonChoXuLyDto>>> GetPendingQueue(CancellationToken ct)
        => Ok(await _orders.GetPendingQueueAsync(ct));

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<HoaDonSummaryDto>>> GetList(
        [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate,
        [FromQuery] int? maKH, [FromQuery] byte? trangThai, CancellationToken ct)
        => Ok(await _orders.GetListAsync(fromDate, toDate, maKH, trangThai, ct));

    [HttpGet("{maHD:long}")]
    public async Task<ActionResult<HoaDonDetailDto>> GetDetail(long maHD, CancellationToken ct)
    {
        var detail = await _orders.GetDetailAsync(maHD, includeCostPrice: User.IsOwner(), ct);
        return detail is null ? NotFound() : Ok(detail);
    }

    [HttpPost]
    public async Task<ActionResult<CreatedVoucherResponse>> Create([FromBody] CreateHoaDonRequest request, CancellationToken ct)
        => Ok(await _orders.CreateAsync(User.GetUserId(), request, ct));

    [HttpPost("{maHD:long}/inspect")]
    public async Task<IActionResult> Inspect(long maHD, [FromBody] NghiemThuRequest request, CancellationToken ct)
    {
        await _orders.InspectWholesaleAsync(User.GetUserId(), maHD, request, ct);
        return NoContent();
    }

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpPost("{maHD:long}/approve-return")]
    public async Task<IActionResult> ApproveReturn(long maHD, [FromBody] DuyetHoanHangRequest request, CancellationToken ct)
    {
        await _orders.ApproveReturnAsync(User.GetUserId(), maHD, request, ct);
        return NoContent();
    }

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpPost("{maHD:long}/reject-inspection")]
    public async Task<IActionResult> RejectInspection(long maHD, [FromBody] TuChoiNghiemThuRequest request, CancellationToken ct)
    {
        await _orders.RejectInspectionAsync(User.GetUserId(), maHD, request, ct);
        return NoContent();
    }

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpPost("{maHD:long}/cancel")]
    public async Task<IActionResult> Cancel(long maHD, [FromBody] CancelVoucherRequest request, CancellationToken ct)
    {
        await _orders.CancelAsync(User.GetUserId(), maHD, request, ct);
        return NoContent();
    }
}
