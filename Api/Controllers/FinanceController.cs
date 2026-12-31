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

    [HttpGet("receipts")]
    public async Task<ActionResult<IReadOnlyList<PhieuThuDto>>> GetReceipts(
        [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, [FromQuery] int? maKH, [FromQuery] byte? trangThai, CancellationToken ct)
        => Ok(await _finance.GetReceiptsAsync(fromDate, toDate, maKH, trangThai, ct));

    [HttpPost("receipts")]
    public async Task<ActionResult<CreatedVoucherResponse>> CollectDebt([FromBody] LapPhieuThuNoRequest request, CancellationToken ct)
        => Ok(await _finance.CollectCustomerDebtAsync(User.GetUserId(), request, ct));

    [HttpGet("payments")]
    public async Task<ActionResult<IReadOnlyList<PhieuChiDto>>> GetPayments(
        [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, [FromQuery] int? maNCC, [FromQuery] byte? trangThai, CancellationToken ct)
        => Ok(await _finance.GetPaymentsAsync(fromDate, toDate, maNCC, trangThai, ct));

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
        [FromQuery] int? maKH, [FromQuery] int? maNCC, [FromQuery] int top = 100,
        [FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null, CancellationToken ct = default)
        => Ok(await _finance.GetDebtLedgerAsync(maKH, maNCC, top, fromDate, toDate, ct));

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
    [HttpGet("reports/top-products")]
    public async Task<ActionResult<IReadOnlyList<TopMatHangBanChayDto>>> GetTopProducts(
        [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, [FromQuery] int top = 20, CancellationToken ct = default)
        => Ok(await _finance.GetTopProductsReportAsync(fromDate, toDate, top, ct));

    [Authorize(Roles = UserRoles.ChuSoHuu)]
    [HttpGet("audit")]
    public async Task<ActionResult<IReadOnlyList<KiemToanSoDuDto>>> GetAudit(CancellationToken ct)
        => Ok(await _finance.GetBalanceAuditAsync(ct));
}
