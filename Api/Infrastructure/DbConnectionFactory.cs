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
        _connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Thiếu cấu hình ConnectionStrings:DefaultConnection.");
    }

    public SqlConnection CreateConnection() => new(_connectionString);
}
