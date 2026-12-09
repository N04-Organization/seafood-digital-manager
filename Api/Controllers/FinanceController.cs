using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seafood.Api.Common;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/finance")]
public sealed class FinanceController : ControllerBase
{
    private readonly IFinanceService _finance;

    public FinanceController(IFinanceService finance) => _finance = finance;

    [HttpPost("receipts")]
    public async Task<ActionResult<CreatedVoucherResponse>> CollectDebt([FromBody] LapPhieuThuNoRequest request, CancellationToken ct)
        => Ok(await _finance.CollectCustomerDebtAsync(User.GetUserId(), request, ct));

    [HttpPost("payments")]
    public async Task<ActionResult<CreatedVoucherResponse>> PayDebt([FromBody] LapPhieuChiTraNoRequest request, CancellationToken ct)
        => Ok(await _finance.PaySupplierDebtAsync(User.GetUserId(), request, ct));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpPost("vouchers/cancel")]
    public async Task<IActionResult> CancelVoucher([FromBody] HuyPhieuThuChiRequest request, CancellationToken ct)
    {
        await _finance.CancelCashVoucherAsync(User.GetUserId(), request, ct);
        return NoContent();
    }

    [HttpGet("cashbook")]
    public async Task<ActionResult<IReadOnlyList<SoQuyNgayDto>>> GetCashbook(
        [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, CancellationToken ct)
        => Ok(await _finance.GetDailyCashbookAsync(fromDate, toDate, ct));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpGet("vietqr/unreconciled")]
    public async Task<ActionResult<IReadOnlyList<VietQRChuaDoiSoatDto>>> GetUnreconciledVietQr(CancellationToken ct)
        => Ok(await _finance.GetUnreconciledVietQrAsync(ct));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpPost("vietqr/{maPT:long}/confirm")]
    public async Task<IActionResult> ConfirmVietQr(long maPT, CancellationToken ct)
    {
        await _finance.ConfirmVietQrStatementAsync(User.GetUserId(), maPT, ct);
        return NoContent();
    }

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpGet("debt-ledger")]
    public async Task<ActionResult<IReadOnlyList<SoCongNoDto>>> GetDebtLedger(
        [FromQuery] int? maKH, [FromQuery] int? maNCC, [FromQuery] int top = 100, CancellationToken ct = default)
        => Ok(await _finance.GetDebtLedgerAsync(maKH, maNCC, top, ct));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpGet("reports/gross-profit")]
    public async Task<ActionResult<IReadOnlyList<LoiNhuanGopHoaDonDto>>> GetGrossProfit(
        [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, CancellationToken ct)
        => Ok(await _finance.GetGrossProfitByOrderAsync(fromDate, toDate, ct));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpGet("reports/pnl")]
    public async Task<ActionResult<IReadOnlyList<BaoCaoPnLNgayDto>>> GetDailyPnL(
        [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, CancellationToken ct)
        => Ok(await _finance.GetDailyPnLAsync(fromDate, toDate, ct));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpGet("audit")]
    public async Task<ActionResult<IReadOnlyList<KiemToanSoDuDto>>> GetAudit(CancellationToken ct)
        => Ok(await _finance.GetBalanceAuditAsync(ct));
}
