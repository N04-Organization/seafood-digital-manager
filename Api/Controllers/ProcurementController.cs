using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seafood.Api.Common;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/procurement")]
public sealed class ProcurementController : ControllerBase
{
    private readonly IProcurementService _procurement;

    public ProcurementController(IProcurementService procurement) => _procurement = procurement;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PhieuThuMuaSummaryDto>>> GetList(
        [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, [FromQuery] int? maNCC, CancellationToken ct)
        => Ok(await _procurement.GetListAsync(fromDate, toDate, maNCC, ct));

    [HttpGet("{maPTM:long}")]
    public async Task<ActionResult<PhieuThuMuaDetailDto>> GetDetail(long maPTM, CancellationToken ct)
    {
        var detail = await _procurement.GetDetailAsync(maPTM, ct);
        return detail is null ? NotFound() : Ok(detail);
    }

    [HttpPost]
    public async Task<ActionResult<CreatedVoucherResponse>> Create([FromBody] CreatePhieuThuMuaRequest request, CancellationToken ct)
    {
        // Bảo mật 2 lớp: Chỉ Chủ sở hữu mới được nhập bù phiếu theo ngày cũ (tối đa 7 ngày); Nhân viên luôn dùng giờ máy chủ
        if (!User.IsOwner() && request.NgayNhap.HasValue)
        {
            request = request with { NgayNhap = null };
        }
        else if (request.NgayNhap.HasValue)
        {
            DateTime ngay = request.NgayNhap.Value.Date;
            if (ngay > DateTime.Today || ngay < DateTime.Today.AddDays(-7))
                throw new BusinessException("BUSINESS_RULE_50025",
                    "Chỉ được nhập bù phiếu thu mua trong vòng 7 ngày gần nhất và không được chọn ngày tương lai.", 400);
        }

        return Ok(await _procurement.CreateAsync(User.GetUserId(), request, ct));
    }

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpPost("{maPTM:long}/cancel")]
    public async Task<IActionResult> Cancel(long maPTM, [FromBody] CancelVoucherRequest request, CancellationToken ct)
    {
        await _procurement.CancelAsync(User.GetUserId(), maPTM, request, ct);
        return NoContent();
    }
}
