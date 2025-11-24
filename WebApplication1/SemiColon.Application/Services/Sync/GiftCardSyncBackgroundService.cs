using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SemiColon.Application.Services.Reloadly;

namespace SemiColon.Application.Services.Sync
{
    public class GiftCardSyncBackgroundService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<GiftCardSyncBackgroundService> _logger;
        private readonly TimeSpan _interval = TimeSpan.FromMinutes(30);

        public GiftCardSyncBackgroundService(IServiceProvider serviceProvider, ILogger<GiftCardSyncBackgroundService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("🔁 GiftCard Sync Background Service started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _serviceProvider.CreateScope();
                    var syncService = scope.ServiceProvider.GetRequiredService<ReloadlySyncService>();

                    await syncService.SyncGiftCardsFromApiAsync();
                    _logger.LogInformation("✅ GiftCards synced successfully at: {time}", DateTime.Now);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "🚨 Error syncing GiftCards from API.");
                }

                await Task.Delay(_interval, stoppingToken); // ⏱ كل 30 دقيقة
            }
        }
    }
}
