using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using NLog;
using NLog.Web;
using QA.DotNetCore.Engine.CacheTags.Configuration;
using QA.DotNetCore.Engine.Targeting.Configuration;
using QA.WidgetPlatform.Api.Application.Middleware;
using QA.WidgetPlatform.Api.Infrastructure;
using QA.WidgetPlatform.Api.Models;

var logger = LogManager.Setup().LoadConfigurationFromAppSettings().GetCurrentClassLogger();
logger.Debug("Init WP.API service");
try
{
    AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
    AppContext.SetSwitch("Npgsql.EnableStoredProcedureCompatMode", true);

    var builder = WebApplication.CreateBuilder(args);
    builder.Logging.ClearProviders();
    builder.Host.UseNLog();
    builder.WebHost.SuppressStatusMessages(true);

    builder.Services.AddCors(options =>
    {
        options.AddDefaultPolicy(policyBuilder =>
        {
            policyBuilder.WithOrigins(
                builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ??
                Array.Empty<string>());
        });
    });

    builder.Services.Configure<FieldsSettings>(builder.Configuration.GetSection("FieldsSettings"));
    builder.Services.ConfigureBaseServices(builder.Configuration);

    builder.Services.AddTargeting();
    builder.Services.AddExternalTargeting(builder.Configuration);

    var app = builder.Build();

    app.UseExternalTargeting();
    app.UseMiddleware<StatusCodeExceptionHandlerMiddleware>();
    app.UseCacheTagsInvalidation();
    app.UseRouting();
    app.UseCors();
    app.UseAuthorization();

    if (builder.Configuration.GetSection("UseSwagger").Get<bool>())
    {
        app.UseSwaggerUI();
        app.MapSwagger();
    }

    app.MapControllers();
    app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
    app.MapHealthChecks("/health/ready", new HealthCheckOptions
    {
        Predicate = registration => registration.Tags.Contains("ready")
    });
    app.MapHealthChecks("/health/db", new HealthCheckOptions
    {
        Predicate = registration => registration.Tags.Contains("db")
    });
    // /health сохранён статическим (всегда 200) ради обратной совместимости с probes других потребителей.
    app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });

    app.Run();
}
catch (Exception exception)
{
    // NLog: catch setup errors
    logger.Error(exception, "Stopped program because of exception");
    throw;
}
finally
{
    // Ensure to flush and stop internal timers/threads before application-exit (Avoid segmentation fault on Linux)
    LogManager.Shutdown();
}

