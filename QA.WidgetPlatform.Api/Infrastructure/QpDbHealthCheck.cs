using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace QA.WidgetPlatform.Api.Infrastructure
{
    public class QpDbHealthCheck : IHealthCheck
    {
        private const int TimeoutSeconds = 3;
        private readonly string _connectionString;

        public QpDbHealthCheck(string connectionString)
        {
            _connectionString = connectionString;
        }

        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var builder = new NpgsqlConnectionStringBuilder(_connectionString)
                {
                    MaxPoolSize = 1,
                    MinPoolSize = 0,
                    Timeout = TimeoutSeconds,
                    ApplicationName = "health"
                };

                await using var connection = new NpgsqlConnection(builder.ConnectionString);
                await connection.OpenAsync(cancellationToken);
                await using var command = new NpgsqlCommand("SELECT 1", connection)
                {
                    CommandTimeout = TimeoutSeconds
                };
                await command.ExecuteScalarAsync(cancellationToken);

                return HealthCheckResult.Healthy();
            }
            catch (Exception exception)
            {
                return HealthCheckResult.Unhealthy("QP database is unavailable", exception);
            }
        }
    }
}