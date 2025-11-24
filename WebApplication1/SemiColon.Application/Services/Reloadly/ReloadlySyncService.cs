using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SemiColon.Application.Services.Caching;
using SemiColon.Models;


namespace SemiColon.Application.Services.Reloadly
{
    public class ReloadlySyncService
    {
        private readonly MyDbContext _context;
        private readonly ReloadlyAuthService _reloadly;
        private readonly ILogger<ReloadlySyncService> _logger;
        private readonly GiftCardCacheService _giftCardCache;
        // أضف خدمات الكاش الأخرى إذا كنت تحتاج لمسحها
        private readonly CategoryCacheService _categoryCache;
        private readonly TotalCountCacheService _countCache;
        private readonly BrandAndCountryCacheService _brandAndCountryCache;


        public ReloadlySyncService(
            MyDbContext context,
            ReloadlyAuthService reloadly,
            ILogger<ReloadlySyncService> logger,
            GiftCardCacheService giftCardCache,
            CategoryCacheService categoryCache,
            TotalCountCacheService countCache,
            BrandAndCountryCacheService brandAndCountryCache)
        {
            _context = context;
            _reloadly = reloadly;
            _logger = logger;
            _giftCardCache = giftCardCache;
            _categoryCache = categoryCache;
            _countCache = countCache;
            _brandAndCountryCache = brandAndCountryCache;
        }

        public async Task SyncGiftCardsFromApiAsync()
        {
            _logger.LogInformation("--- Starting Background Sync Cycle ---");

            // --- [PHASE 1]: Sync ALL Product and Pricing Data from Reloadly API ---
            try
            {
                _logger.LogInformation("ℹ️ [Phase 1/2] Starting product data sync from Reloadly API...");
                var apiCards = await _reloadly.GetGiftCardList();

                foreach (var card in apiCards)
                {
                    var exists = await _context.GiftCardsReloadlyApis.FindAsync(card.ProductId);
                    if (exists == null)
                    {
                        var newCard = new GiftCardsReloadlyApi
                        {
                            Id = card.ProductId,
                            ProductName = card.ProductName,
                            Brand = card.Brand,
                            CountryCode = card.CountryCode,
                            CountryName = card.CountryName,
                            LogoUrl = card.LogoUrl,
                            Category = card.Category,
                            RedeemInstruction = card.RedeemInstruction,
                            DenominationType = card.DenominationType,
                            MinSenderDenomination = card.MinSenderDenomination,
                            MaxSenderDenomination = card.MaxSenderDenomination,
                            MinRecipientDenomination = card.MinRecipientDenomination,
                            MaxRecipientDenomination = card.MaxRecipientDenomination,
                            LastUpdated = DateTime.UtcNow,
                            MarkupType = "Percentage",
                            MarkupValue = 7.0m,
                            // حفظ بيانات التسعير الجديدة
                            RecipientCurrencyCode = card.RecipientCurrencyCode,
                            DiscountPercentage = card.DiscountPercentage,
                            SenderFee = card.SenderFee,
                            SenderFeePercentage = card.SenderFeePercentage
                        };
                        _context.GiftCardsReloadlyApis.Add(newCard);

                        if (card.DenominationType == "FIXED")
                        {
                            foreach (var pair in card.FixedSenderDenominations.Zip(card.FixedRecipientDenominations, (s, r) => new { s, r }))
                            {
                                _context.GiftCardPricesReloadlyApis.Add(new GiftCardPricesReloadlyApi
                                {
                                    GiftCard = newCard,
                                    SenderAmount = pair.s,
                                    RecipientAmount = pair.r
                                });
                            }
                        }
                    }
                    else // تحديث البطاقة الموجودة
                    {
                        exists.LastUpdated = DateTime.UtcNow;
                        exists.DiscountPercentage = card.DiscountPercentage;
                        exists.SenderFee = card.SenderFee;
                        exists.SenderFeePercentage = card.SenderFeePercentage;
                        exists.RecipientCurrencyCode = card.RecipientCurrencyCode;
                    }
                }
                await _context.SaveChangesAsync();
                _logger.LogInformation("✅ [Phase 1/2] Product data sync completed successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error during Phase 1: Product data sync.");
            }

            // --- [PHASE 2]: Clear ALL caches to reflect new data ---
            try
            {
                _logger.LogInformation("ℹ️ [Phase 2/2] Clearing all caches...");
                await _categoryCache.ForceUpdateCategoriesAsync();
                await _countCache.ForceUpdateCountAsync();
                await _giftCardCache.ClearCacheAsync();
                await _brandAndCountryCache.ClearAllAsync();
                _logger.LogInformation("✅ [Phase 2/2] All caches cleared successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "❌ Error during Phase 2: Cache clearing.");
            }

            _logger.LogInformation("--- Background Sync Cycle Finished ---");
        }
    }
}