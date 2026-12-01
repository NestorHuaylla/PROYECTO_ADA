using Microsoft.Data.SqlClient;

namespace SupermercadoSCM.Infrastructure.Persistence;

public interface ISqlConnectionFactory
{
    SqlConnection CreateConnection();
}

public sealed class SqlConnectionFactory : ISqlConnectionFactory
{
    private readonly string _connectionString;

    public SqlConnectionFactory(string connectionString)
    {
        _connectionString = connectionString;
    }

    public SqlConnection CreateConnection()
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
        {
            throw new InvalidOperationException("Falta configurar ConnectionStrings:SqlServer.");
        }

        return new SqlConnection(_connectionString);
    }
}