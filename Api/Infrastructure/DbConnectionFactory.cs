using Microsoft.Data.SqlClient;

namespace Seafood.Api.Infrastructure;

public interface IDbConnectionFactory
{
    SqlConnection CreateConnection();
}

public sealed class SqlConnectionFactory : IDbConnectionFactory
{
    private readonly string _connectionString;

    public SqlConnectionFactory(IConfiguration configuration)
    {
        var connStr = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connStr))
            throw new InvalidOperationException("Thiếu cấu hình ConnectionStrings:DefaultConnection.");
        _connectionString = connStr;
    }

    public SqlConnection CreateConnection() => new(_connectionString);
}
