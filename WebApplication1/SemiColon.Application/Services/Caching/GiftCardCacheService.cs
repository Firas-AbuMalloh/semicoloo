using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SemiColon.Application.Dtos;
using SemiColon.Application.Services.Pricing;
using SemiColon.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace SemiColon.Application.Services.Caching
{
    public class GiftCardCacheService
    {
        private readonly IMemoryCache _cache;
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<GiftCardCacheService> _logger;
        private readonly TimeSpan _expiration = TimeSpan.FromMinutes(30);
        private static readonly Dictionary<string, Task<List<GiftCardDtos>>> _loadingTasks = new();

        public GiftCardCacheService(IMemoryCache cache, ILogger<GiftCardCacheService> logger, IServiceProvider serviceProvider)
        {
            _cache = cache;
            _logger = logger;
            _serviceProvider = serviceProvider;
        }

        public Task<List<GiftCardDtos>> GetOrSetAsync(string category, string country, string brand)
        {
            // ✅ إنشاء مفتاح كاش ديناميكي بناءً على كل الفلاتر
            category = string.IsNullOrEmpty(category) ? "all" : category.Trim().ToLower();
            country = string.IsNullOrEmpty(country) ? "all" : country.Trim().ToLower();
            brand = string.IsNullOrEmpty(brand) ? "all" : brand.Trim().ToLower();

            var cacheKey = $"cards_cache_cat_{category}_country_{country}_brand_{brand}";

            if (_cache.TryGetValue(cacheKey, out List<GiftCardDtos> cachedCards))
            {
                return Task.FromResult(cachedCards);
            }

            lock (_loadingTasks)
            {
                if (_loadingTasks.TryGetValue(cacheKey, out var loadingTask))
                {
                    return loadingTask;
                }
                // تمرير كل الفلاتر إلى دالة البناء
                loadingTask = BuildCacheAndMapAsync(category, country, brand, cacheKey);
                _loadingTasks[cacheKey] = loadingTask;
                return loadingTask;
            }
        }

        private async Task<List<GiftCardDtos>> BuildCacheAndMapAsync(string category, string country, string brand, string cacheKey)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<MyDbContext>();
                var pricingService = scope.ServiceProvider.GetRequiredService<IPricingService>();

                // ✅ تم نقل تعريف القاموس إلى هنا ليكون متاحًا لكل أجزاء الدالة
                var exchangeRates = new Dictionary<string, decimal>
        {
            { "EUR", 1.08m }, { "GBP", 1.25m }
        };

                var query = db.GiftCardsReloadlyApis.AsNoTracking();

                if (category != "all")
                    query = query.Where(c => c.Category.ToLower() == category);
                if (country != "all")
                    query = query.Where(c => c.CountryCode.ToLower() == country);
                if (brand != "all")
                    query = query.Where(c => c.Brand.ToLower() == brand);

                var rawCards = await query.Include(c => c.GiftCardPricesReloadlyApis)
                                        .OrderBy(c => c.ProductName)
                                        .ToListAsync();

                var cards = rawCards.SelectMany(card =>
                {
                    if (card.DenominationType == "FIXED" && card.GiftCardPricesReloadlyApis.Any())
                    {
                        return card.GiftCardPricesReloadlyApis.Select(price =>
                        {
                            string originalCurrencyCode = card.RecipientCurrencyCode ?? "USD";
                            decimal finalPriceOriginalCurrency = pricingService.CalculateFinalPrice(card, price.RecipientAmount ?? 0, price.SenderAmount ?? 0);
                            decimal finalPriceInUSD = finalPriceOriginalCurrency;

                            string symbol;

                            // الآن هذا الكود يمكنه الوصول إلى القاموس
                            if (originalCurrencyCode != "USD" && exchangeRates.ContainsKey(originalCurrencyCode))
                            {
                                finalPriceInUSD = finalPriceOriginalCurrency * exchangeRates[originalCurrencyCode];
                            }
                            switch (originalCurrencyCode.ToUpper())
                            {
                                case "EUR": symbol = "€"; break;
                                case "GBP": symbol = "£"; break;
                                default: symbol = "$"; break;
                            }
                            // النسخة الكاملة مع كل الحقول
                            return new GiftCardDtos
                            {
                                ProductId = card.Id,
                                ProductName = $"{card.ProductName} {price.RecipientAmount?.ToString("F2")} {symbol}",
                                Brand = card.Brand,
                                LogoUrl = card.LogoUrl,
                                Category = card.Category,
                                CountryCode = card.CountryCode,
                                CountryName = card.CountryName,
                                RedeemInstruction = card.RedeemInstruction,
                                Source = "Reloadly",
                                DenominationType = "FIXED",
                                MinRecipientDenomination = price.RecipientAmount,
                                CurrencyCode = originalCurrencyCode,
                                DisplayPrice = Math.Round(finalPriceInUSD, 2)
                            };
                        });
                    }
                    else if (card.DenominationType == "RANGE")
                    {
                        string originalCurrencyCode = card.RecipientCurrencyCode ?? "USD";
                        decimal finalPriceOriginalCurrency = pricingService.CalculateFinalPrice(card, card.MinRecipientDenomination ?? 0, card.MinSenderDenomination ?? 0);
                        decimal finalPriceInUSD = finalPriceOriginalCurrency;

                        // وهذا الكود أيضًا يمكنه الوصول إلى القاموس
                        if (originalCurrencyCode != "USD" && exchangeRates.ContainsKey(originalCurrencyCode))
                        {
                            finalPriceInUSD = finalPriceOriginalCurrency * exchangeRates[originalCurrencyCode];
                        }


                        // --- الكود الجديد لتحديد رمز العملة ---
                        string symbol;
                        

                        // ✅ النسخة الكاملة والصحيحة التي أشرت إليها
                        return new List<GiftCardDtos> {
                            new GiftCardDtos {
                                ProductId = card.Id,
                                ProductName = card.ProductName,
                                Brand = card.Brand,
                                LogoUrl = card.LogoUrl,
                                Category = card.Category,
                                CountryCode = card.CountryCode,
                                CountryName = card.CountryName,
                                RedeemInstruction = card.RedeemInstruction,
                                Source = "Reloadly",
                                DenominationType = "RANGE",
                                MinSenderDenomination = card.MinSenderDenomination,
                                MaxSenderDenomination = card.MaxSenderDenomination,
                                MinRecipientDenomination = card.MinRecipientDenomination,
                                MaxRecipientDenomination = card.MaxRecipientDenomination,
                                CurrencyCode = originalCurrencyCode,
                                DisplayPrice = Math.Round(finalPriceInUSD, 2)
                            }
                        };
                    }
                    return Enumerable.Empty<GiftCardDtos>();
                }).ToList();

                _cache.Set(cacheKey, cards, _expiration);
                return cards;
            }
            finally
            {
                lock (_loadingTasks)
                {
                    _loadingTasks.Remove(cacheKey);
                }
            }
        }

        public Task ClearCacheAsync()
        {
            // اقرأ قائمة المفاتيح المخزنة في الكاش
            if (_cache.TryGetValue("ListOfAllCardCacheKeys", out List<string> cacheKeys))
            {
                foreach (var key in cacheKeys)
                {
                    // احذف كل كاش على حدة
                    _cache.Remove(key);
                }
                // احذف قائمة المفاتيح نفسها
                _cache.Remove("ListOfAllCardCacheKeys");
            }
            _logger.LogInformation("All gift card caches have been cleared.");
            return Task.CompletedTask;
        }
        public async Task<int> GetTotalCountAsync(string category, string country)
        {
            using var scope = _serviceProvider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<MyDbContext>();

            var query = db.GiftCardsReloadlyApis.AsQueryable();

            if (!string.IsNullOrEmpty(category))
                query = query.Where(c => c.Category == category);

            if (!string.IsNullOrEmpty(country))
                query = query.Where(c => c.CountryCode == country);

            return await query.CountAsync();
        }
    }
}