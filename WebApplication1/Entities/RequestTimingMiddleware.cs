using System.Diagnostics;

namespace WolverineSqliteApp.Entities
{
    public class RequestTimingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<RequestTimingMiddleware> _logger;

        public RequestTimingMiddleware(RequestDelegate next, ILogger<RequestTimingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var stopwatch = Stopwatch.StartNew();

            try
            {
                // Hand off to the next component
                await _next(context);
            }
            finally
            {
                stopwatch.Stop();
                decimal elapsedMs = (decimal)stopwatch.ElapsedTicks / Stopwatch.Frequency * 1000;

                // Log the performance data
                _logger.LogInformation(
                    "Finished handling request. Path: {Path}, Method: {Method}, Time: {Elapsed}ms",
                    context.Request.Path,
                    context.Request.Method,
                    elapsedMs);
            }
        }
    }
    public static class RequestTimingMiddlewareExtensions
    {
        public static IApplicationBuilder UseRequestTiming(this IApplicationBuilder builder)
        {
            return builder.UseMiddleware<RequestTimingMiddleware>();
        }
    }
}
