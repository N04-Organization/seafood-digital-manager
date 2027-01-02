using Dapper;
using Microsoft.Data.SqlClient;
using Seafood.Api.Services;
using Seafood.Shared.Contracts;

namespace Seafood.Api.Infrastructure;

public sealed class SqlAuditLogService : IAuditLogService
{
    private readonly IDbConnectionFactory _dbFactory;
    private static volatile bool _schemaEnsured;

    public SqlAuditLogService(IDbConnectionFactory dbFactory) => _dbFactory = dbFactory;

    public async Task WriteAsync(
        int? maND,
        string? tenDangNhap,
        string? hoTen,
        string phanHe,
        string hanhDong,
        string? doiTuong,
        string moTa,
        string mucDo = AuditLevels.Info,
        CancellationToken ct = default)
    {
        try
        {
            await using var conn = _dbFactory.CreateConnection();
            await EnsureSchemaAsync(conn, ct);

            string? resolvedUsername = tenDangNhap;
            string? resolvedFullName = hoTen;

            if (maND.HasValue && (string.IsNullOrWhiteSpace(resolvedUsername) || string.IsNullOrWhiteSpace(resolvedFullName)))
            {
                var actor = await conn.QuerySingleOrDefaultAsync<(string TenDangNhap, string HoTen)?>(new CommandDefinition(
                    "SELECT TenDangNhap, HoTen FROM dbo.NguoiDung WHERE MaND = @MaND;",
                    new { MaND = maND.Value },
                    cancellationToken: ct));

                if (actor.HasValue)
                {
                    resolvedUsername ??= actor.Value.TenDangNhap;
                    resolvedFullName ??= actor.Value.HoTen;
                }
            }

            string normalizedLevel = mucDo is AuditLevels.Info or AuditLevels.Warn or AuditLevels.Critical
                ? mucDo
                : AuditLevels.Info;

            const string insertSql = """
                INSERT INTO dbo.NhatKyHeThong
                    (MaND, TenDangNhap, HoTenNguoiThucHien, PhanHe, HanhDong, DoiTuong, MoTa, MucDo)
                VALUES
                    (@MaND, @TenDangNhap, @HoTen, @PhanHe, @HanhDong, @DoiTuong, @MoTa, @MucDo);
                """;

            await conn.ExecuteAsync(new CommandDefinition(
                insertSql,
                new
                {
                    MaND = maND,
                    TenDangNhap = TrimTo(resolvedUsername, 50),
                    HoTen = TrimTo(resolvedFullName, 100),
                    PhanHe = TrimTo(phanHe, 30) ?? AuditModules.HeThong,
                    HanhDong = TrimTo(hanhDong, 60) ?? "ACTION",
                    DoiTuong = TrimTo(doiTuong, 120),
                    MoTa = TrimTo(moTa, 500) ?? string.Empty,
                    MucDo = normalizedLevel
                },
                cancellationToken: ct));
        }
        catch
        {
            // Nhật ký hoạt động theo nguyên tắc fail-soft: không làm gián đoạn giao dịch nghiệp vụ chính
        }
    }

    public async Task<IReadOnlyList<AuditLogDto>> QueryAsync(
        DateTime? fromDate,
        DateTime? toDate,
        string? phanHe,
        string? mucDo,
        string? keyword,
        int top = 200,
        CancellationToken ct = default)
    {
        int limit = Math.Clamp(top, 1, 500);
        await using var conn = _dbFactory.CreateConnection();
        await EnsureSchemaAsync(conn, ct);

        const string sql = """
            SELECT TOP (@Top)
                   MaNK, ThoiGian, MaND, TenDangNhap, HoTenNguoiThucHien,
                   PhanHe, HanhDong, DoiTuong, MoTa, MucDo
            FROM dbo.NhatKyHeThong
            WHERE (@FromDate IS NULL OR CAST(ThoiGian AS DATE) >= CAST(@FromDate AS DATE))
              AND (@ToDate   IS NULL OR CAST(ThoiGian AS DATE) <= CAST(@ToDate   AS DATE))
              AND (@PhanHe   IS NULL OR PhanHe = @PhanHe)
              AND (@MucDo    IS NULL OR MucDo  = @MucDo)
              AND (
                  @Kw IS NULL
                  OR TenDangNhap LIKE '%' + @Kw + '%'
                  OR HoTenNguoiThucHien LIKE N'%' + @Kw + N'%'
                  OR HanhDong LIKE '%' + @Kw + '%'
                  OR DoiTuong LIKE N'%' + @Kw + N'%'
                  OR MoTa LIKE N'%' + @Kw + N'%'
              )
            ORDER BY ThoiGian DESC, MaNK DESC;
            """;

        var rows = await conn.QueryAsync<AuditLogDto>(new CommandDefinition(
            sql,
            new
            {
                Top = limit,
                FromDate = fromDate,
                ToDate = toDate,
                PhanHe = string.IsNullOrWhiteSpace(phanHe) ? null : phanHe.Trim(),
                MucDo = string.IsNullOrWhiteSpace(mucDo) ? null : mucDo.Trim(),
                Kw = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim()
            },
            cancellationToken: ct));

        return rows.AsList();
    }

    private static async Task EnsureSchemaAsync(SqlConnection conn, CancellationToken ct)
    {
        if (_schemaEnsured) return;

        const string ddl = """
            IF OBJECT_ID(N'dbo.NhatKyHeThong', N'U') IS NULL
            BEGIN
                CREATE TABLE dbo.NhatKyHeThong (
                    MaNK               BIGINT IDENTITY(1,1) CONSTRAINT PK_NhatKyHeThong PRIMARY KEY,
                    ThoiGian           DATETIME2(0)  NOT NULL CONSTRAINT DF_NKHT_ThoiGian DEFAULT SYSDATETIME(),
                    MaND               INT           NULL     CONSTRAINT FK_NKHT_ND       REFERENCES dbo.NguoiDung(MaND),
                    TenDangNhap        VARCHAR(25)   NULL,
                    HoTenNguoiThucHien NVARCHAR(40)  NULL,
                    PhanHe             VARCHAR(12)   NOT NULL,
                    HanhDong           VARCHAR(30)   NOT NULL,
                    DoiTuong           NVARCHAR(50)  NULL,
                    MoTa               NVARCHAR(200) NOT NULL,
                    MucDo              VARCHAR(10)   NOT NULL CONSTRAINT DF_NKHT_MucDo    DEFAULT 'INFO'
                                                              CONSTRAINT CK_NKHT_MucDo    CHECK (MucDo IN ('INFO', 'WARN', 'CRITICAL'))
                );
            END;
            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_NhatKyHeThong_ThoiGian_PhanHe' AND object_id = OBJECT_ID(N'dbo.NhatKyHeThong'))
            BEGIN
                CREATE NONCLUSTERED INDEX IX_NhatKyHeThong_ThoiGian_PhanHe
                    ON dbo.NhatKyHeThong(ThoiGian DESC, PhanHe, MucDo)
                    INCLUDE (MaND, TenDangNhap, HoTenNguoiThucHien, HanhDong, DoiTuong);
            END;
            """;

        await conn.ExecuteAsync(new CommandDefinition(ddl, cancellationToken: ct));
        _schemaEnsured = true;
    }

    private static string? TrimTo(string? value, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        string s = value.Trim();
        return s.Length <= maxLen ? s : s[..maxLen];
    }
}
