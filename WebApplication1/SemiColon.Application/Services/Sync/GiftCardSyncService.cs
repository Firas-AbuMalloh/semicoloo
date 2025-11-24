using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SemiColon.Application.Services.Reloadly;

namespace SemiColon.Application.Services.Sync
{
    public class GiftCardSyncService : BackgroundService
    {
        private readonly ILogger<GiftCardSyncService> _logger;
        private readonly IServiceProvider _serviceProvider;
        private readonly TimeSpan _interval = TimeSpan.FromMinutes(30); // ⌛ كل 30 دقيقة

        public GiftCardSyncService(ILogger<GiftCardSyncService> logger, IServiceProvider serviceProvider)
        {
            _logger = logger;
            _serviceProvider = serviceProvider;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("GiftCardSyncService started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    // ✅ تحديث قاعدة البيانات والكاش API تنفيذ
                    using (var scope = _serviceProvider.CreateScope())
                    {
                        var syncService = scope.ServiceProvider.GetRequiredService<ReloadlySyncService>();
                        await syncService.SyncGiftCardsFromApiAsync();
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error while syncing gift cards");
                }

                await Task.Delay(_interval, stoppingToken); // ينتظر ثم يعيد التنفيذ
            }
        }
    }
}

