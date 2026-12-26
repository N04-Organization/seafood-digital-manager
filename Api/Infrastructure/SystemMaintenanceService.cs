using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Data.SqlClient;
using Seafood.Api.Common;
using Seafood.Api.Domain;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public sealed partial class SystemMaintenanceService : ISystemMaintenanceService
{
    private const long MaxUploadSizeBytes = 512L * 1024 * 1024;
    private readonly IDbConnectionFactory _dbFactory;
    private readonly IAuditLogService _audit;
    private readonly string _connectionString;

    public SystemMaintenanceService(
        IDbConnectionFactory dbFactory,
        IAuditLogService audit,
        IConfiguration configuration)
    {
        _dbFactory = dbFactory;
        _audit = audit;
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

    public async Task<BackupDatabaseResponse> BackupDatabaseAsync(
        int maChuSoHuu,
        string username,
        BackupDatabaseRequest request,
        CancellationToken ct = default)
    {
        BackupDatabaseResponse result = await ExecuteBackupInternalAsync(request.FileName, ct);

        await _audit.WriteAsync(
            maChuSoHuu,
            username,
            null,
            AuditModules.HeThong,
            "SAO_LUU_CSDL",
            result.FileName,
            $"Sao lưu cơ sở dữ liệu thành công ({(result.SizeBytes / 1024.0):N1} KB).",
            AuditLevels.Info,
            ct);

        return result;
    }

    public async Task RestoreDatabaseAsync(
        int maChuSoHuu,
        string username,
        RestoreDatabaseRequest request,
        CancellationToken ct = default)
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

        // Bước 1: Xác thực mật khẩu Chủ sở hữu trước mọi thao tác phục hồi
        await using (var authConn = _dbFactory.CreateConnection())
        {
            await AuthSystemReportHandler.VerifyOwnerPasswordAsync(authConn, maChuSoHuu, request.MatKhauXacNhan, ct);
        }

        // Bước 2: Tự động tạo bản sao lưu an toàn trước khi ghi đè (nếu bật)
        string? preRestoreFile = null;
        if (request.SaoLuuTruocKhiPhucHoi)
        {
            BackupDatabaseResponse preBackup = await ExecuteBackupInternalAsync($"PreRestore_{DateTime.Now:yyyyMMdd_HHmmss}.bak", ct);
            preRestoreFile = preBackup.FileName;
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
                "Chỉ được phục hồi tệp sao lưu (.bak) nằm trong thư mục sao lưu hợp lệ hoặc lịch sử sao lưu của cơ sở dữ liệu này.",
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

        string safeTarget = Path.GetFileName(fullPath.Replace('\\', '/'));
        string preNote = preRestoreFile is null ? string.Empty : $" (đã sao lưu an toàn trước: {preRestoreFile})";
        await _audit.WriteAsync(
            maChuSoHuu,
            username,
            null,
            AuditModules.HeThong,
            "PHUC_HOI_CSDL",
            safeTarget,
            $"Phục hồi cơ sở dữ liệu từ bản sao lưu {safeTarget}{preNote}.",
            AuditLevels.Critical,
            ct);
    }

    public async Task<(Stream FileStream, string FileName)> OpenBackupForDownloadAsync(string fileName, CancellationToken ct = default)
    {
        string safeName = ValidateSafeBackupFileName(fileName);
        SystemInfoDto info = await GetSystemInfoAsync(ct);

        BackupFileDto? matched = info.BackupFiles.FirstOrDefault(f =>
            string.Equals(f.FileName, safeName, StringComparison.OrdinalIgnoreCase));

        string candidatePath = matched?.FullPath ?? CombineSqlServerPath(info.BackupDirectory, safeName);
        if (!File.Exists(candidatePath))
        {
            throw new BusinessException(
                "BACKUP_DOWNLOAD_UNAVAILABLE",
                "Không thể đọc trực tiếp tệp sao lưu trên máy chủ API (tệp không tồn tại hoặc dịch vụ API không có quyền đọc thư mục SQL Server).",
                404);
        }

        try
        {
            FileStream stream = new(candidatePath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: true);
            return (stream, safeName);
        }
        catch (UnauthorizedAccessException)
        {
            throw new BusinessException(
                "BACKUP_ACCESS_DENIED",
                "Dịch vụ API không có quyền đọc trực tiếp thư mục Backup của SQL Server. Hãy cấp quyền Read hoặc mở trực tiếp trên máy chủ.",
                403);
        }
    }

    public async Task<BackupFileDto> UploadBackupAsync(
        int maChuSoHuu,
        string username,
        string fileName,
        Stream content,
        CancellationToken ct = default)
    {
        string safeName = ValidateSafeBackupFileName(fileName);
        SystemInfoDto info = await GetSystemInfoAsync(ct);
        string destPath = CombineSqlServerPath(info.BackupDirectory, safeName);
        string tempPath = destPath + $".uploading_{Guid.NewGuid():N}";

        try
        {
            long totalRead = 0;
            byte[] buffer = new byte[81920];
            await using (FileStream fs = new(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                int bytesRead;
                while ((bytesRead = await content.ReadAsync(buffer, ct)) > 0)
                {
                    totalRead += bytesRead;
                    if (totalRead > MaxUploadSizeBytes)
                    {
                        throw new BusinessException("BACKUP_TOO_LARGE", "Tệp sao lưu tải lên vượt quá giới hạn 512 MB.", 413);
                    }
                    await fs.WriteAsync(buffer.AsMemory(0, bytesRead), ct);
                }
            }

            if (totalRead == 0)
            {
                throw new BusinessException("EMPTY_BACKUP_FILE", "Tệp sao lưu rỗng, không thể tải lên.", 400);
            }

            File.Move(tempPath, destPath, overwrite: true);
            FileInfo fi = new(destPath);

            await _audit.WriteAsync(
                maChuSoHuu,
                username,
                null,
                AuditModules.HeThong,
                "TAI_LEN_SAO_LUU",
                safeName,
                $"Tải lên tệp sao lưu từ bên ngoài ({(fi.Length / 1024.0):N1} KB) vào thư mục SQL Server.",
                AuditLevels.Info,
                ct);

            return new BackupFileDto
            {
                FileName = safeName,
                FullPath = destPath,
                SizeBytes = fi.Length,
                CreatedAt = fi.LastWriteTime
            };
        }
        catch (UnauthorizedAccessException)
        {
            TryDeleteSilently(tempPath);
            throw new BusinessException(
                "BACKUP_WRITE_DENIED",
                "Dịch vụ API không có quyền ghi vào thư mục sao lưu của SQL Server. Hãy kiểm tra quyền ghi thư mục Backup.",
                403);
        }
        catch
        {
            TryDeleteSilently(tempPath);
            throw;
        }
    }

    public async Task DeleteBackupAsync(
        int maChuSoHuu,
        string username,
        string fileName,
        CancellationToken ct = default)
    {
        string safeName = ValidateSafeBackupFileName(fileName);
        SystemInfoDto info = await GetSystemInfoAsync(ct);
        string targetPath = CombineSqlServerPath(info.BackupDirectory, safeName);

        if (!File.Exists(targetPath))
        {
            throw new BusinessException("BACKUP_NOT_FOUND", $"Không tìm thấy tệp sao lưu '{safeName}' trong thư mục sao lưu mặc định.", 404);
        }

        try
        {
            File.Delete(targetPath);
        }
        catch (UnauthorizedAccessException)
        {
            throw new BusinessException("BACKUP_DELETE_DENIED", "Dịch vụ API không có quyền xóa tệp trong thư mục sao lưu của SQL Server.", 403);
        }

        await _audit.WriteAsync(
            maChuSoHuu,
            username,
            null,
            AuditModules.HeThong,
            "XOA_SAO_LUU",
            safeName,
            $"Đã xóa bản sao lưu {safeName} khỏi thư mục lưu trữ.",
            AuditLevels.Warn,
            ct);
    }

    private async Task<BackupDatabaseResponse> ExecuteBackupInternalAsync(string? requestedFileName, CancellationToken ct)
    {
        SystemInfoDto info = await GetSystemInfoAsync(ct);
        string dbName = string.IsNullOrWhiteSpace(info.DatabaseName) ? "QuanLyThuyHaiSan" : info.DatabaseName;
        string backupDir = info.BackupDirectory;

        string rawName = string.IsNullOrWhiteSpace(requestedFileName)
            ? $"{dbName}_{DateTime.Now:yyyyMMdd_HHmmss}.bak"
            : ValidateSafeBackupFileName(requestedFileName);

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

    private static string ValidateSafeBackupFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new BusinessException("INVALID_BACKUP_NAME", "Tên tệp sao lưu không được để trống.");
        }

        string rawName = Path.GetFileName(fileName.Trim());
        if (!rawName.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
        {
            rawName += ".bak";
        }

        if (!SafeFileNameRegex().IsMatch(rawName) || rawName.Contains("..", StringComparison.Ordinal))
        {
            throw new BusinessException("INVALID_BACKUP_NAME", "Tên tệp sao lưu chỉ được chứa chữ cái, chữ số, dấu gạch dưới (_), gạch ngang (-) và dấu chấm (.).");
        }

        return rawName;
    }

    private static void TryDeleteSilently(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // Bỏ qua lỗi dọn tệp tạm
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
