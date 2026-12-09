using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seafood.Api.Common;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/partners")]
public sealed class PartnersController : ControllerBase
{
    private readonly IPartnerService _partners;

    public PartnersController(IPartnerService partners) => _partners = partners;

    /// <summary>
    /// Lọc danh sách khách hàng. Truyền loai=BanSi để sổ Đại lý & Nhà hàng khi bật chế độ Bán sỉ trên POS.
    /// </summary>
    [HttpGet("customers")]
    public async Task<ActionResult<IReadOnlyList<KhachHangDto>>> GetCustomers(
        [FromQuery] string? loai, [FromQuery] string? keyword, [FromQuery] bool onlyActive = true, CancellationToken ct = default)
        => Ok(await _partners.GetKhachHangAsync(loai, keyword, onlyActive, ct));

    /// <summary>Nhân viên chỉ được thêm/sửa Khách lẻ; Chủ sở hữu tự động đi qua SP quản lý cả Đại lý / Nhà hàng.</summary>
    [HttpPost("customers")]
    public async Task<ActionResult<CreatedIdResponse>> SaveCustomer([FromBody] SaveKhachHangRequest request, CancellationToken ct)
    {
        var id = User.IsOwner()
            ? await _partners.SaveKhachHangOwnerAsync(User.GetUserId(), request, ct)
            : await _partners.SaveKhachHangStaffAsync(request, ct);
        return Ok(new CreatedIdResponse(id));
    }

    [HttpGet("suppliers")]
    public async Task<ActionResult<IReadOnlyList<NhaCungCapDto>>> GetSuppliers(
        [FromQuery] string? keyword, [FromQuery] bool onlyActive = true, CancellationToken ct = default)
        => Ok(await _partners.GetNhaCungCapAsync(keyword, onlyActive, ct));

    [HttpPost("suppliers")]
    public async Task<ActionResult<CreatedIdResponse>> SaveSupplier([FromBody] SaveNhaCungCapRequest request, CancellationToken ct)
        => Ok(new CreatedIdResponse(await _partners.SaveNhaCungCapAsync(request, ct)));
}
