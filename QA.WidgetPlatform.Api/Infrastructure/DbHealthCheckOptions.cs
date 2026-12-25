namespace QA.WidgetPlatform.Api.Infrastructure
{
    /// <summary>
    /// Параметры проверки БД для health-эндпоинтов. Дефолты сохраняют прежнее поведение.
    /// </summary>
    public class DbHealthCheckOptions
    {
        public int TimeoutSeconds { get; set; } = 3;

        public int MaxPoolSize { get; set; } = 1;

        public int MinPoolSize { get; set; } = 0;
    }
}