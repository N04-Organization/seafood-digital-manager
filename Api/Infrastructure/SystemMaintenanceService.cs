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
        string dbName = row.DatabaseName ?? "QuanLyThuyHaiSan";
        List<BackupFileDto> files = await ListBackupFilesAsync(conn, dbName, backupDir, ct);

        return new SystemInfoDto
        {
            ServerName = row.ServerName ?? string.Empty,
            DatabaseName = dbName,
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

        string fullPath = CombineSqlServerPath(backupDir, rawName);

        await using var conn = _dbFactory.CreateConnection();
        string quotedDb = $"[{dbName.Replace("]", "]]")}]";
        string sql = $"BACKUP DATABASE {quotedDb} TO DISK = @FilePath WITH FORMAT, INIT, NAME = @BackupName;";

        await conn.ExecuteAsync(new CommandDefinition(
            sql,
            new { FilePath = fullPath, BackupName = $"{dbName} Full Backup {DateTime.Now:dd/MM/yyyy HH:mm:ss}" },
            commandTimeout: 120,
            cancellationToken: ct));

        long sizeBytes = 0L;
        DateTime created = DateTime.Now;
        try
        {
            var latest = await conn.QueryFirstOrDefaultAsync<BackupSizeRaw>(new CommandDefinition(
                """
                SELECT TOP (1)
                       CAST(ISNULL(bs.compressed_backup_size, bs.backup_size) AS BIGINT) AS SizeBytes,
                       bs.backup_finish_date AS CreatedAt
                FROM msdb.dbo.backupset bs
                INNER JOIN msdb.dbo.backupmediafamily bmf ON bs.media_set_id = bmf.media_set_id
                WHERE bs.database_name = @DbName AND bmf.physical_device_name = @FilePath
                ORDER BY bs.backup_finish_date DESC;
                """,
                new { DbName = dbName, FilePath = fullPath },
                cancellationToken: ct));

            if (latest is not null)
            {
                sizeBytes = latest.SizeBytes;
                created = latest.CreatedAt;
            }
        }
        catch
        {
            if (File.Exists(fullPath))
            {
                FileInfo fi = new(fullPath);
                sizeBytes = fi.Length;
                created = fi.LastWriteTime;
            }
        }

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

        if (fullPath.StartsWith("\\\\", StringComparison.Ordinal)
            || fullPath.StartsWith("//", StringComparison.Ordinal)
            || fullPath.Contains("..", StringComparison.Ordinal))
        {
            throw new BusinessException("INVALID_RESTORE_PATH", "Đường dẫn tệp phục hồi không hợp lệ (không chấp nhận đường dẫn mạng UNC hoặc ký tự '..').", 400);
        }

        SqlConnectionStringBuilder csb = new(_connectionString);
        string dbName = string.IsNullOrWhiteSpace(csb.InitialCatalog) ? "QuanLyThuyHaiSan" : csb.InitialCatalog;
        string quotedDb = $"[{dbName.Replace("]", "]]")}]";

        csb.InitialCatalog = "master";
        csb.Pooling = false;

        SqlConnection.ClearAllPools();

        await using SqlConnection masterConn = new(csb.ConnectionString);
        await masterConn.OpenAsync(ct);

        string? sqlDefaultDir = await masterConn.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS NVARCHAR(400));",
            cancellationToken: ct));
        string allowedBackupDir = ResolveBackupDirectory(sqlDefaultDir);

        bool pathAllowed = await IsAuthorizedRestorePathAsync(masterConn, dbName, allowedBackupDir, fullPath, ct);
        if (!pathAllowed)
        {
            throw new BusinessException(
                "RESTORE_PATH_NOT_ALLOWED",
                "Chỉ được phục hồi tệp sao lưu (.bak) nằm trong thư mục sao lưu hợp lệ hoặc lịch sử sao lưu của CSDL này.",
                403);
        }

        bool existsOnSql = await CheckFileExistsOnSqlServerAsync(masterConn, fullPath, ct);
        if (!existsOnSql && !File.Exists(fullPath))
        {
            throw new BusinessException("BACKUP_NOT_FOUND", $"SQL Server không tìm thấy tệp sao lưu tại: {fullPath}", 404);
        }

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
        if (!string.IsNullOrWhiteSpace(sqlDefaultDir))
        {
            return sqlDefaultDir.Trim().TrimEnd('\\', '/');
        }

        string fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SeafoodDigitalManager", "Backups");
        Directory.CreateDirectory(fallback);
        return fallback;
    }

    private static string CombineSqlServerPath(string backupDir, string fileName)
    {
        return backupDir.StartsWith('/')
            ? $"{backupDir.TrimEnd('/')}/{fileName}"
            : Path.Combine(backupDir, fileName);
    }

    private static async Task<bool> IsAuthorizedRestorePathAsync(
        SqlConnection masterConn,
        string dbName,
        string allowedBackupDir,
        string fullPath,
        CancellationToken ct)
    {
        string fileName = Path.GetFileName(fullPath.Replace('\\', '/'));
        if (SafeFileNameRegex().IsMatch(fileName))
        {
            string expectedPath = CombineSqlServerPath(allowedBackupDir, fileName);
            if (string.Equals(fullPath.Replace('\\', '/'), expectedPath.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        try
        {
            const string msdbSql = """
                SELECT COUNT(1)
                FROM msdb.dbo.backupset bs
                INNER JOIN msdb.dbo.backupmediafamily bmf ON bs.media_set_id = bmf.media_set_id
                WHERE bs.database_name = @DbName
                  AND bs.type = 'D'
                  AND bmf.physical_device_name = @FilePath;
                """;

            int matched = await masterConn.ExecuteScalarAsync<int>(new CommandDefinition(
                msdbSql, new { DbName = dbName, FilePath = fullPath }, cancellationToken: ct));
            return matched > 0;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<bool> CheckFileExistsOnSqlServerAsync(SqlConnection conn, string fullPath, CancellationToken ct)
    {
        try
        {
            const string sql = """
                DECLARE @t TABLE (FileExists INT, IsDir INT, ParentExists INT);
                INSERT INTO @t EXEC master.dbo.xp_fileexist @FilePath;
                SELECT TOP (1) FileExists FROM @t;
                """;
            int exists = await conn.ExecuteScalarAsync<int>(new CommandDefinition(sql, new { FilePath = fullPath }, cancellationToken: ct));
            return exists == 1;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<List<BackupFileDto>> ListBackupFilesAsync(SqlConnection conn, string dbName, string backupDir, CancellationToken ct)
    {
        Dictionary<string, BackupFileDto> map = new(StringComparer.OrdinalIgnoreCase);

        try
        {
            const string sql = """
                SELECT TOP (30)
                       bmf.physical_device_name AS FullPath,
                       CAST(ISNULL(bs.compressed_backup_size, bs.backup_size) AS BIGINT) AS SizeBytes,
                       bs.backup_finish_date AS CreatedAt
                FROM msdb.dbo.backupset bs
                INNER JOIN msdb.dbo.backupmediafamily bmf ON bs.media_set_id = bmf.media_set_id
                WHERE bs.database_name = @DbName
                  AND bs.type = 'D'
                  AND bmf.physical_device_name LIKE '%.bak'
                ORDER BY bs.backup_finish_date DESC;
                """;
            var rows = await conn.QueryAsync<BackupHistoryRaw>(new CommandDefinition(sql, new { DbName = dbName }, cancellationToken: ct));
            foreach (BackupHistoryRaw r in rows)
            {
                if (string.IsNullOrWhiteSpace(r.FullPath) || map.ContainsKey(r.FullPath)) continue;
                if (await CheckFileExistsOnSqlServerAsync(conn, r.FullPath, ct))
                {
                    map[r.FullPath] = new BackupFileDto
                    {
                        FileName = Path.GetFileName(r.FullPath),
                        FullPath = r.FullPath,
                        SizeBytes = r.SizeBytes,
                        CreatedAt = r.CreatedAt
                    };
                }
            }
        }
        catch
        {
            // Bỏ qua nếu không có quyền đọc msdb
        }

        try
        {
            if (Directory.Exists(backupDir))
            {
                foreach (FileInfo f in new DirectoryInfo(backupDir).GetFiles("*.bak").OrderByDescending(x => x.LastWriteTime).Take(30))
                {
                    if (!map.ContainsKey(f.FullName))
                    {
                        map[f.FullName] = new BackupFileDto
                        {
                            FileName = f.Name,
                            FullPath = f.FullName,
                            SizeBytes = f.Length,
                            CreatedAt = f.LastWriteTime
                        };
                    }
                }
            }
        }
        catch
        {
            // Thư mục mặc định của SQL Server có thể bị Windows chặn quyền đọc với user thường; đã lấy từ msdb
        }

        return map.Values.OrderByDescending(x => x.CreatedAt).Take(30).ToList();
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

    private sealed class BackupSizeRaw
    {
        public long SizeBytes { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    private sealed class BackupHistoryRaw
    {
        public string FullPath { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
