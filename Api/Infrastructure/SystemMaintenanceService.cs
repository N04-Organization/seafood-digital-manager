using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Data.SqlClient;
using Seafood.Api.Common;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public sealed partial class SystemMaintenanceService : ISystemMaintenanceService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly string _connectionString;

    public SystemMaintenanceService(IDbConnectionFactory dbFactory, IConfiguration configuration)
    {
        _dbFactory = dbFactory;
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Thiếu cấu hình ConnectionStrings:DefaultConnection.");
    }

    public async Task<SystemInfoDto> GetSystemInfoAsync(CancellationToken ct = default)
    {
        await using var conn = _dbFactory.CreateConnection();
        const string sql = """
            SELECT
                @@SERVERNAME AS ServerName,
                DB_NAME() AS DatabaseName,
                CAST(@@VERSION AS NVARCHAR(400)) AS SqlVersion,
                CAST(SUM(CAST(size AS BIGINT) * 8.0 / 1024.0) AS DECIMAL(18,2)) AS DatabaseSizeMb,
                CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS NVARCHAR(400)) AS BackupDirectory
            FROM sys.database_files;
            """;

        var row = await conn.QuerySingleAsync<SystemInfoRaw>(new CommandDefinition(sql, cancellationToken: ct));

        string backupDir = ResolveBackupDirectory(row.BackupDirectory);
        List<BackupFileDto> files = ListBackupFiles(backupDir);

        return new SystemInfoDto
        {
            ServerName = row.ServerName ?? string.Empty,
            DatabaseName = row.DatabaseName ?? "QuanLyThuyHaiSan",
            SqlVersion = (row.SqlVersion ?? string.Empty).Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? string.Empty,
            DatabaseSizeMb = row.DatabaseSizeMb,
            BackupDirectory = backupDir,
            BackupFiles = files
        };
    }

    public async Task<BackupDatabaseResponse> BackupDatabaseAsync(BackupDatabaseRequest request, CancellationToken ct = default)
    {
        SystemInfoDto info = await GetSystemInfoAsync(ct);
        string dbName = string.IsNullOrWhiteSpace(info.DatabaseName) ? "QuanLyThuyHaiSan" : info.DatabaseName;
        string backupDir = info.BackupDirectory;

        string rawName = string.IsNullOrWhiteSpace(request.FileName)
            ? $"{dbName}_{DateTime.Now:yyyyMMdd_HHmmss}.bak"
            : Path.GetFileName(request.FileName.Trim());

        if (!rawName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
        {
            rawName += ".bak";
        }

        if (!SafeFileNameRegex().IsMatch(rawName))
        {
            throw new BusinessException("INVALID_BACKUP_NAME", "Tên tệp sao lưu chỉ được chứa chữ cái, chữ số, dấu gạch dưới (_), gạch ngang (-) và dấu chấm (.).");
        }

        string fullPath = Path.Combine(backupDir, rawName);

        await using var conn = _dbFactory.CreateConnection();
        string quotedDb = $"[{dbName.Replace("]", "]]")}]";
        string sql = $"BACKUP DATABASE {quotedDb} TO DISK = @FilePath WITH FORMAT, INIT, NAME = @BackupName;";

        await conn.ExecuteAsync(new CommandDefinition(
            sql,
            new { FilePath = fullPath, BackupName = $"{dbName} Full Backup {DateTime.Now:dd/MM/yyyy HH:mm:ss}" },
            commandTimeout: 120,
            cancellationToken: ct));

        FileInfo fi = new(fullPath);
        long sizeBytes = fi.Exists ? fi.Length : 0L;
        DateTime created = fi.Exists ? fi.LastWriteTime : DateTime.Now;

        return new BackupDatabaseResponse(rawName, fullPath, sizeBytes, created);
    }

    public async Task RestoreDatabaseAsync(RestoreDatabaseRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.FilePath))
        {
            throw new BusinessException("INVALID_RESTORE_PATH", "Vui lòng chọn hoặc nhập đường dẫn tệp sao lưu (.bak).");
        }

        string fullPath = request.FilePath.Trim();
        if (!fullPath.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
        {
            throw new BusinessException("INVALID_RESTORE_EXT", "Tệp phục hồi phải có phần mở rộng .bak.");
        }

        if (!File.Exists(fullPath))
        {
            throw new BusinessException("BACKUP_NOT_FOUND", $"Không tìm thấy tệp sao lưu tại: {fullPath}", 404);
        }

        SqlConnectionStringBuilder csb = new(_connectionString);
        string dbName = string.IsNullOrWhiteSpace(csb.InitialCatalog) ? "QuanLyThuyHaiSan" : csb.InitialCatalog;
        string quotedDb = $"[{dbName.Replace("]", "]]")}]";

        csb.InitialCatalog = "master";
        csb.Pooling = false;

        SqlConnection.ClearAllPools();

        await using SqlConnection masterConn = new(csb.ConnectionString);
        await masterConn.OpenAsync(ct);

        try
        {
            await masterConn.ExecuteAsync(new CommandDefinition(
                $"ALTER DATABASE {quotedDb} SET SINGLE_USER WITH ROLLBACK IMMEDIATE;",
                commandTimeout: 60,
                cancellationToken: ct));

            await masterConn.ExecuteAsync(new CommandDefinition(
                $"RESTORE DATABASE {quotedDb} FROM DISK = @FilePath WITH REPLACE;",
                new { FilePath = fullPath },
                commandTimeout: 180,
                cancellationToken: ct));
        }
        finally
        {
            try
            {
                await masterConn.ExecuteAsync(new CommandDefinition(
                    $"ALTER DATABASE {quotedDb} SET MULTI_USER;",
                    commandTimeout: 60));
            }
            catch
            {
                // Bỏ qua nếu DB chưa kịp mở lại; ngoại lệ chính sẽ được giữ nguyên
            }

            SqlConnection.ClearAllPools();
        }
    }

    private static string ResolveBackupDirectory(string? sqlDefaultDir)
    {
        if (!string.IsNullOrWhiteSpace(sqlDefaultDir) && Directory.Exists(sqlDefaultDir))
        {
            return sqlDefaultDir.TrimEnd('\\');
        }

        string fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SeafoodDigitalManager", "Backups");
        Directory.CreateDirectory(fallback);
        return fallback;
    }

    private static List<BackupFileDto> ListBackupFiles(string backupDir)
    {
        try
        {
            if (!Directory.Exists(backupDir))
            {
                return new();
            }

            return new DirectoryInfo(backupDir)
                .GetFiles("*.bak")
                .OrderByDescending(f => f.LastWriteTime)
                .Take(30)
                .Select(f => new BackupFileDto
                {
                    FileName = f.Name,
                    FullPath = f.FullName,
                    SizeBytes = f.Length,
                    CreatedAt = f.LastWriteTime
                })
                .ToList();
        }
        catch
        {
            return new();
        }
    }

    [GeneratedRegex("^[a-zA-Z0-9._-]+$")]
    private static partial Regex SafeFileNameRegex();

    private sealed class SystemInfoRaw
    {
        public string? ServerName { get; set; }
        public string? DatabaseName { get; set; }
        public string? SqlVersion { get; set; }
        public decimal DatabaseSizeMb { get; set; }
        public string? BackupDirectory { get; set; }
    }
}
