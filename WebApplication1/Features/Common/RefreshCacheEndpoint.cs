using Microsoft.Extensions.Caching.Distributed;
using Wolverine.Http;

namespace WolverineSqliteApp.Features.Common
{
    public class RefreshCacheEndpoint
    {
        [Tags("Cache")]
        [WolverinePost("/cache/refresh")]
        public static async Task<IResult> Handle(IDistributedCache cache, ILogger logger)
        {
            await cache.RemoveAsync(CacheKeys.AllSearchRequests);
            logger.LogInformation("Cache invalidated for search requests.");

            return Results.NoContent();
        }
    }
}
