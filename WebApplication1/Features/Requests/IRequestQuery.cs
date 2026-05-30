using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.OpenApi;
using System.Text.Json;
using WolverineSqliteApp.Core.Database;

namespace WolverineSqliteApp.Features.Requests
{
    public interface IRequestQuery
    {
        Task<List<SearchRequest>> GetAllAsync();
    }

    public class RequestQuery: IRequestQuery
    {
        private readonly AppDbContext _db;

        public RequestQuery(AppDbContext db)
        {
            _db = db;
        }

        public async Task<List<SearchRequest>> GetAllAsync()
        {
            return await _db.SearchRequests.ToListAsync();
        }
    }

    public class CachedRequestQuery: IRequestQuery
    {
        private readonly IRequestQuery _inner;
        private readonly IDistributedCache _cache;
        private const string CacheKey = CacheKeys.AllSearchRequests;

        public CachedRequestQuery(IRequestQuery inner, IDistributedCache cache)
        {
            _inner = inner;
            _cache = cache;
        }

        public async Task<List<SearchRequest>> GetAllAsync()
        {
            var cachedData = await _cache.GetStringAsync(CacheKey);
            if (!string.IsNullOrEmpty(cachedData))
            {
                return JsonSerializer.Deserialize<List<SearchRequest>>(cachedData)!;
            }

            // Cache Miss: Go to DB
            var data = await _inner.GetAllAsync();

            // Store in Redis
            await _cache.SetStringAsync(CacheKey, JsonSerializer.Serialize(data), new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10)
            });

            return data;
        }
    }
}
