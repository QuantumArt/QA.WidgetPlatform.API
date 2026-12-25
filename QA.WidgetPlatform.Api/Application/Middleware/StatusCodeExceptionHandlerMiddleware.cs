using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using QA.WidgetPlatform.Api.Application.Exceptions;
using QA.WidgetPlatform.Api.Infrastructure;

namespace QA.WidgetPlatform.Api.Application.Middleware
{
    public class StatusCodeExceptionHandlerMiddleware
    {
        private readonly RequestDelegate request;
        private readonly DatabaseResilienceOptions resilience;

        public StatusCodeExceptionHandlerMiddleware(RequestDelegate pipeline, IOptions<DatabaseResilienceOptions> resilience)
        {
            this.request = pipeline;
            this.resilience = resilience.Value;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await this.request(context);
            }
            catch (StatusCodeException exception)
            {
                context.Response.StatusCode = (int)exception.StatusCode;
                context.Response.Headers.Clear();
            }
            catch (Exception exception) when (this.resilience.Enabled && DbReadRetry.IsTransient(exception))
            {
                context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                context.Response.Headers.Clear();
                context.Response.Headers.RetryAfter = "1";
            }
        }
    }
}
