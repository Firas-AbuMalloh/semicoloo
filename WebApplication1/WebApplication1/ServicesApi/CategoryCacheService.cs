using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using SemiColon.Models;
using SemiColon.Models.ViewModel;

namespace SemiColon.ServicesApi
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

        public async Task<List<CategoryCountViewModel>> GetOrUpdateCategoriesAsync()
        {
            if (_cache.TryGetValue(_cacheKey, out List<CategoryCountViewModel> cachedCategories))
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

        private async Task<List<CategoryCountViewModel>> FetchCategoriesFromDbAsync()
        {
            return await _db.GiftCardsReloadlyApis
                .AsNoTracking()
                .Where(c => !string.IsNullOrEmpty(c.Category))
                .GroupBy(c => c.Category)
                .Select(g => new CategoryCountViewModel
                {
                    Name = g.Key,
                    Count = g.Count()
                })
                .OrderBy(c => c.Name)
                .ToListAsync();
        }
    }
}
