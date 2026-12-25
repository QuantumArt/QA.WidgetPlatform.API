using System.Data.SqlClient;
using System.Diagnostics;
using Npgsql;

namespace QA.WidgetPlatform.Api.Infrastructure
{
    /// <summary>
    /// Ограниченный ретрай идемпотентных чтений при transient-ошибках соединения с QP-БД.
    /// Записи не ретраятся. Выключено по умолчанию (<see cref="DatabaseResilienceOptions.Enabled"/>).
    /// </summary>
    public static class DbReadRetry
    {
        public static T ExecuteRead<T>(Func<T> action, DatabaseResilienceOptions options, ILogger logger)
        {
            if (!options.Enabled)
                return action();

            var stopwatch = Stopwatch.StartNew();
            var delay = options.DelayMilliseconds;
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    return action();
                }
                catch (Exception exception) when (IsTransient(exception))
                {
                    if (attempt >= options.MaxAttempts || stopwatch.ElapsedMilliseconds >= options.BudgetMilliseconds)
                    {
                        logger.LogWarning(exception, "QP database read failed after {Attempt} attempt(s)", attempt);
                        throw;
                    }

                    logger.LogWarning(exception, "Transient QP database error, retrying read {Attempt}/{MaxAttempts}", attempt, options.MaxAttempts);
                    Thread.Sleep(delay);
                    delay = Math.Min(delay * 2, options.MaxDelayMilliseconds);
                }
            }
        }

        public static bool IsTransient(Exception? exception)
        {
            for (var e = exception; e != null; e = e.InnerException)
            {
                if (e is TimeoutException)
                    return true;
                if (e is NpgsqlException npgsql && npgsql.IsTransient)
                    return true;
                if (e is PostgresException postgres && IsTransientSqlState(postgres.SqlState))
                    return true;
                if (e is SqlException sql && IsTransientSqlNumber(sql.Number))
                    return true;
            }

            return false;
        }

        private static bool IsTransientSqlNumber(int number) => number switch
        {
            -2 or 121 or 1205 => true, // timeout / semaphore timeout / deadlock
            20 or 64 or 233 or 10053 or 10054 or 10060 => true, // connection drop / transport
            40197 or 40501 or 40613 or 10928 or 10929 => true, // service busy / failover / resource limit
            _ => false
        };

        private static bool IsTransientSqlState(string sqlState) => sqlState switch
        {
            // connection_exception / connection_does_not_exist / connection_failure / sqlclient_unable_to_establish_sqlconnection / sqlserver_rejected_establishment_of_sqlconnection / transaction_resolution_unknown / protocol_violation
            "08000" or "08003" or "08006" or "08001" or "08004" or "08007" or "08P01" => true,
            // admin_shutdown / crash_shutdown / cannot_connect_now
            "57P01" or "57P02" or "57P03" => true,
            // too_many_connections / configuration_limit_exceeded
            "53300" or "53400" => true,
            // lock_not_available / object_in_use / object_not_in_prerequisite_state
            "55P03" or "55006" or "55000" => true,
            _ => false
        };
    }
}