using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using SemiColon.Application.Dtos;
using SemiColon.Models;


namespace SemiColon.Application.Services.Caching
{
    public class CategoryCacheService
    {
        private readonly IMemoryCache _cache;
        private readonly MyDbContext _db;
        private readonly ILogger<CategoryCacheService> _logger;
        private readonly string _cacheKey = "categories_cache";
        private readonly TimeSpan _expiration = TimeSpan.FromMinutes(30);

        public CategoryCacheService(IMemoryCache cache, MyDbContext db, ILogger<CategoryCacheService> logger)
        {
            _cache = cache;
            _db = db;
            _logger = logger;
        }

        public async Task<List<CategoryCountDtos>> GetOrUpdateCategoriesAsync()
        {
            if (_cache.TryGetValue(_cacheKey, out List<CategoryCountDtos> cachedCategories))
            {
                return cachedCategories;
            }

            var categories = await FetchCategoriesFromDbAsync();
            _cache.Set(_cacheKey, categories, _expiration);
            return categories;
        }

        public async Task ForceUpdateCategoriesAsync()
        {
            var categories = await FetchCategoriesFromDbAsync();
            _cache.Set(_cacheKey, categories, _expiration);
            _logger.LogInformation("✅ Categories cache has been refreshed.");
        }

        private async Task<List<CategoryCountDtos>> FetchCategoriesFromDbAsync()
        {
            return await _db.GiftCardsReloadlyApis
                .AsNoTracking()
                .Where(c => !string.IsNullOrEmpty(c.Category))
                .GroupBy(c => c.Category)
                .Select(g => new CategoryCountDtos
                {
                    Name = g.Key,
                    Count = g.Count()
                })
                .OrderBy(c => c.Name)
                .ToListAsync();
        }
    }
}
