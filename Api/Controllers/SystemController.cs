using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Seafood.Api.Common;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Controllers;

[ApiController]
[Authorize(Roles = UserRoles.ChuSoHuu)]
[Route("api/system")]
public sealed class SystemController : ControllerBase
{
    private readonly ISystemMaintenanceService _system;
    private readonly IAuditLogService _audit;

    public SystemController(ISystemMaintenanceService system, IAuditLogService audit)
    {
        _system = system;
        _audit = audit;
    }

    [HttpGet("info")]
    public async Task<ActionResult<SystemInfoDto>> GetInfo(CancellationToken ct)
        => Ok(await _system.GetSystemInfoAsync(ct));

    [HttpPost("backup")]
    public async Task<ActionResult<BackupDatabaseResponse>> Backup([FromBody] BackupDatabaseRequest request, CancellationToken ct)
        => Ok(await _system.BackupDatabaseAsync(User.GetUserId(), User.GetUsername(), request, ct));

    [HttpPost("restore")]
    public async Task<IActionResult> Restore([FromBody] RestoreDatabaseRequest request, CancellationToken ct)
    {
        await _system.RestoreDatabaseAsync(User.GetUserId(), User.GetUsername(), request, ct);
        return NoContent();
    }

    [HttpGet("backups/download")]
    public async Task<IActionResult> DownloadBackup([FromQuery] string fileName, CancellationToken ct)
    {
        var (stream, safeName) = await _system.OpenBackupForDownloadAsync(fileName, ct);
        return File(stream, "application/octet-stream", safeName);
    }

    [HttpPost("backups/upload")]
    [RequestSizeLimit(536_870_912)]
    public async Task<ActionResult<BackupFileDto>> UploadBackup(IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            throw new BusinessException("EMPTY_BACKUP_FILE", "Vui lòng chọn tệp sao lưu (.bak) hợp lệ để tải lên.", 400);
        }

        await using Stream stream = file.OpenReadStream();
        BackupFileDto uploaded = await _system.UploadBackupAsync(User.GetUserId(), User.GetUsername(), file.FileName, stream, ct);
        return Ok(uploaded);
    }

    [HttpDelete("backups/{fileName}")]
    public async Task<IActionResult> DeleteBackup(string fileName, CancellationToken ct)
    {
        await _system.DeleteBackupAsync(User.GetUserId(), User.GetUsername(), fileName, ct);
        return NoContent();
    }

    [HttpGet("audit-logs")]
    public async Task<ActionResult<IReadOnlyList<AuditLogDto>>> GetAuditLogs(
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string? phanHe,
        [FromQuery] string? mucDo,
        [FromQuery] string? keyword,
        [FromQuery] int top = 200,
        CancellationToken ct = default)
        => Ok(await _audit.QueryAsync(fromDate, toDate, phanHe, mucDo, keyword, top, ct));
}
