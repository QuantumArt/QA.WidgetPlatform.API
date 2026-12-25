namespace QA.WidgetPlatform.Api.Infrastructure
{
    /// <summary>
    /// Opt-in устойчивость к кратковременной недоступности QP-БД.
    /// По умолчанию выключено — поведение сервиса не меняется.
    /// Ретрай применяется только к идемпотентным чтениям.
    /// </summary>
    public class DatabaseResilienceOptions
    {
        public bool Enabled { get; set; }

        public int MaxAttempts { get; set; } = 3;

        public int DelayMilliseconds { get; set; } = 200;

        public int MaxDelayMilliseconds { get; set; } = 2000;

        public int BudgetMilliseconds { get; set; } = 8000;
    }
}