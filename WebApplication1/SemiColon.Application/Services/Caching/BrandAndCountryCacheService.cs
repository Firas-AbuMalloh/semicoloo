using Microsoft.Extensions.Caching.Memory;
using SemiColon.Application.Dtos;
using SemiColon.Models.Models;
using System.Collections;

namespace SemiColon.Application.Services.Caching
{
    public class BrandAndCountryCacheService
    {
        private readonly IMemoryCache _cache;
        private readonly GiftCardCacheService _giftCardCache;
        private readonly TimeSpan _expiration = TimeSpan.FromHours(2);

        public BrandAndCountryCacheService(IMemoryCache cache, GiftCardCacheService giftCardCache)
        {
            _cache = cache;
            _giftCardCache = giftCardCache;
        }

        // ✅ إرجاع الدول والبراندات حسب الفئة، مع التخزين في الكاش
        public async Task<(List<CountryDtos>, List<string>)> GetOrUpdateAsync(string category)
        {
            category = category?.Trim().ToLower() ?? "";
            var cacheKey = $"brand_country_cache_{(string.IsNullOrEmpty(category) ? "all" : category)}";

            if (_cache.TryGetValue(cacheKey, out (List<CountryDtos>, List<string>) cachedData))
                return cachedData;

            var cards = await _giftCardCache.GetOrSetAsync(category, "", "");
            var availableCountries = cards
                .Where(c => !string.IsNullOrEmpty(c.CountryCode) && !string.IsNullOrEmpty(c.CountryName))
                .GroupBy(c => new { c.CountryCode, c.CountryName })
                .Select(g => new CountryDtos { Code = g.Key.CountryCode, Name = g.Key.CountryName })
                .OrderBy(c => c.Name)
                .ToList();

            var availableBrands = cards
                .Where(c => !string.IsNullOrEmpty(c.Brand))
                .Select(c => c.Brand)
                .Distinct()
                .OrderBy(b => b)
                .ToList();

            var result = (availableCountries, availableBrands);
            _cache.Set(cacheKey, result, _expiration);

            return result;
        }

        // ✅ مسح كل الكاشات المحفوظة للدول والبراندات
        public Task ClearAllAsync()
        {
            var keys = new List<string>();
            foreach (var entry in typeof(BrandAndCountryCacheService).GetFields(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
            {
                if (entry.Name == "_cache")
                {
                    // Skip
                }
            }

            // نحذف فقط الكاشات التي تبدأ بـ brand_country_cache_
            if (_cache is MemoryCache memCache)
            {
                var field = typeof(MemoryCache).GetField("_entries", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (field != null)
                {
                    var entries = field.GetValue(memCache) as IDictionary;
                    if (entries != null)
                    {
                        var keysToRemove = entries.Keys.Cast<object>()
                            .Select(k => k.ToString())
                            .Where(k => k.StartsWith("brand_country_cache_"))
                            .ToList();

                        foreach (var key in keysToRemove)
                            _cache.Remove(key);
                    }
                }
            }

            return Task.CompletedTask;
        }
    }
}
