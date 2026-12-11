using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.ChuSoHuu)]
[Route("api/system")]
public sealed class SystemController : ControllerBase
{
    private readonly ISystemMaintenanceService _system;

    public SystemController(ISystemMaintenanceService system) => _system = system;

    [HttpGet("info")]
    public async Task<ActionResult<SystemInfoDto>> GetInfo(CancellationToken ct)
        => Ok(await _system.GetSystemInfoAsync(ct));

    [HttpPost("backup")]
    public async Task<ActionResult<BackupDatabaseResponse>> Backup([FromBody] BackupDatabaseRequest request, CancellationToken ct)
        => Ok(await _system.BackupDatabaseAsync(request, ct));

    [HttpPost("restore")]
    public async Task<IActionResult> Restore([FromBody] RestoreDatabaseRequest request, CancellationToken ct)
    {
        await _system.RestoreDatabaseAsync(request, ct);
        return NoContent();
    }
}
