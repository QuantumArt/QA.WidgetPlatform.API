using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace QA.WidgetPlatform.Api.Infrastructure
{
    public class QpDbHealthCheck : IHealthCheck
    {
        private const int TimeoutSeconds = 3;
        private readonly string _connectionString;
        private readonly bool _latch;
        private int _ready;

        // latch=true: 503 до первого успешного коннекта к БД, затем всегда Healthy (стартовый гейт).
        // latch=false: постоянная проверка БД (диагностика).
        public QpDbHealthCheck(string connectionString, bool latch = false)
        {
            _connectionString = connectionString;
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

                if (_latch)
                    Interlocked.Exchange(ref _ready, 1);
                return HealthCheckResult.Healthy();
            }
            catch (Exception exception)
            {
                return HealthCheckResult.Unhealthy("QP database is unavailable", exception);
            }
        }
    }
}