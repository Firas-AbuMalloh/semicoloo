using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SemiColon.Application.Services.Caching
{
    public class CacheWarmerService : IHostedService
    {
        private readonly ILogger<CacheWarmerService> _logger;
        private readonly GiftCardCacheService _giftCardCache;

        public CacheWarmerService(ILogger<CacheWarmerService> logger, GiftCardCacheService giftCardCache)
        {
            _logger = logger;
            _giftCardCache = giftCardCache;
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Cache Warmer Service is starting.");

            try
            {
                // استدعاء بناء الكاش لكل الفئات الرئيسية أو للكاش الشامل
                // هنا نقوم ببناء الكاش الشامل الذي يحتوي على كل البطاقات
                await _giftCardCache.GetOrSetAsync("", "", "");
                _logger.LogInformation("Cache has been pre-warmed successfully.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while warming up the cache.");
            }
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Cache Warmer Service is stopping.");
            return Task.CompletedTask;
        }
    }
}