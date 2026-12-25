using System.Data.Common;
using System.Data.SqlClient;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace QA.WidgetPlatform.Api.Infrastructure
{
    public class QpDbHealthCheck : IHealthCheck
    {
        private readonly string _connectionString;
        private readonly bool _sqlServer;
        private readonly DbHealthCheckOptions _options;
        private readonly bool _latch;
        private int _ready;

        // latch=true: 503 до первого успешного коннекта к БД, затем всегда Healthy (стартовый гейт).
        // latch=false: постоянная проверка БД (диагностика).
        public QpDbHealthCheck(string connectionString, string databaseType, DbHealthCheckOptions options, bool latch = false)
        {
            _connectionString = connectionString;
            _sqlServer = IsSqlServer(databaseType);
            _options = options;
            _latch = latch;
        }

        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            if (_latch && Volatile.Read(ref _ready) == 1)
                return HealthCheckResult.Healthy();

            try
            {
                await using var connection = CreateConnection();
                await connection.OpenAsync(cancellationToken);
                using var command = connection.CreateCommand();
                command.CommandText = "SELECT 1";
                command.CommandTimeout = _options.TimeoutSeconds;
                await command.ExecuteScalarAsync(cancellationToken);

                if (_latch)
                    Interlocked.Exchange(ref _ready, 1);
                return HealthCheckResult.Healthy();
            }
            catch (Exception exception)
            {
                return HealthCheckResult.Unhealthy("QP database is unavailable", exception);
            }
        }

        private DbConnection CreateConnection()
        {
            if (_sqlServer)
            {
                var builder = new SqlConnectionStringBuilder(_connectionString)
                {
                    MaxPoolSize = _options.MaxPoolSize,
                    MinPoolSize = _options.MinPoolSize,
                    ConnectTimeout = _options.TimeoutSeconds,
                    ApplicationName = "health"
                };
                return new SqlConnection(builder.ConnectionString);
            }

            var npgsqlBuilder = new NpgsqlConnectionStringBuilder(_connectionString)
            {
                MaxPoolSize = _options.MaxPoolSize,
                MinPoolSize = _options.MinPoolSize,
                Timeout = _options.TimeoutSeconds,
                ApplicationName = "health"
            };
            return new NpgsqlConnection(npgsqlBuilder.ConnectionString);
        }

        private static bool IsSqlServer(string databaseType)
            => string.Equals(databaseType, "SqlServer", StringComparison.OrdinalIgnoreCase)
               || string.Equals(databaseType, "MSSQL", StringComparison.OrdinalIgnoreCase);
    }
}