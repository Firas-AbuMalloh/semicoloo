using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using SemiColon.Models;
using System;
using System.Threading.Tasks;

namespace SemiColon.Application.Services.Caching
{
    public class TotalCountCacheService
    {
        private readonly IMemoryCache _cache;
        private readonly MyDbContext _db;
        private readonly ILogger<TotalCountCacheService> _logger;
        private readonly string _cacheKey = "giftcard_total_count";
        private readonly TimeSpan _expiration = TimeSpan.FromMinutes(30);

        public TotalCountCacheService(IMemoryCache cache, MyDbContext db, ILogger<TotalCountCacheService> logger)
        {
            _cache = cache;
            _db = db;
            _logger = logger;
        }

        public async Task<int> GetOrUpdateCountAsync()
        {
            if (_cache.TryGetValue(_cacheKey, out int count))
                return count;

            count = await FetchCountFromDbAsync();
            _cache.Set(_cacheKey, count, _expiration);
            return count;
        }

        public async Task ForceUpdateCountAsync()
        {
            var count = await FetchCountFromDbAsync();
            _cache.Set(_cacheKey, count, _expiration);
            _logger.LogInformation("✅ Total gift card count has been refreshed.");
        }

        private async Task<int> FetchCountFromDbAsync()
        {
            return await _db.GiftCardsReloadlyApis
                .AsNoTracking()
                .CountAsync();
        }
    }
}
