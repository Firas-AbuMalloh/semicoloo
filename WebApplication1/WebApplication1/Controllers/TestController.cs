using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SemiColon.Application.Dtos;
using SemiColon.Application.Services.Reloadly;
using SemiColon.Models;
using SemiColon.Models.ViewModel;
using SemiColon.ServicesApi;

public class TestController : Controller
{
    private readonly ReloadlyAuthService _reloadly;
    private readonly MyDbContext _db;
    private readonly IMemoryCache _cache;


    public TestController(ReloadlyAuthService reloadly, MyDbContext db, IMemoryCache cache)
    {
        _reloadly = reloadly;
        _db = db;
        _cache = cache;
    }

    public async Task<IActionResult> Index(string category, int page = 1)
    {
        var pageSize = 20;

        // ✅ Stopwatch اختياري لقياس السرعة
        var sw = System.Diagnostics.Stopwatch.StartNew();

        // ✅ تجهيز الاستعلام مع NoTracking
        var query = _db.GiftCardsReloadlyApis
            .AsNoTracking()
            .Where(c => string.IsNullOrEmpty(category) || c.Category == category);

        // ✅ إجمالي عدد النتائج
            var totalCount = await query.CountAsync();

            // ✅ جلب النتائج المطلوبة فقط
            var cards = await query
                .OrderBy(c => c.ProductName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(card => new GiftCardDtos
                {
                    ProductId = card.Id,
                    ProductName = card.ProductName,
                    Brand = card.Brand,
                    LogoUrl = card.LogoUrl,
                    Category = card.Category,
                    CountryCode = card.CountryCode,
                    RedeemInstruction = card.RedeemInstruction
                })
                .ToListAsync();

            // ✅ التجميع النهائي
            var model = new PagedGiftCardsViewModel
            {
                Cards = cards,
                CurrentPage = page,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize)
            };

        // ✅ الفئات
        if (!_cache.TryGetValue("categories_cache", out List<string> categories))
        {
            categories = await _db.GiftCardsReloadlyApis
                .AsNoTracking()
                .Where(c => !string.IsNullOrEmpty(c.Category))
                .Select(c => c.Category)
                .Distinct()
                .OrderBy(c => c)
                .ToListAsync();

            var options = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(30));

            _cache.Set("categories_cache", categories, options);
        }

        ViewBag.Categories = categories;


        // ✅ طباعة الزمن
        sw.Stop();
            Console.WriteLine($"⏱ زمن التحميل: {sw.ElapsedMilliseconds} ms");

            return View(model);
        }






    public async Task<IActionResult> Details(int id)
    {
        var cards = await _reloadly.GetGiftCardList();
        var card = cards.FirstOrDefault(c => c.ProductId == id);
        if (card == null) return NotFound();

        return View(card); // يعرض تفاصيل بطاقة واحدة
    }


    public async Task<IActionResult> LoadMore(string category, int page = 1)
    {
        int pageSize = 20;

        string cacheKey = $"cards_page_{page}_cat_{category}";

        if (!_cache.TryGetValue(cacheKey, out List<GiftCardDtos> cards))
        {
            cards = await _db.GiftCardsReloadlyApis
                .AsNoTracking()
                .Where(c => string.IsNullOrEmpty(category) || c.Category == category)
                .OrderBy(c => c.ProductName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(card => new GiftCardDtos
                {
                    ProductId = card.Id,
                    ProductName = card.ProductName,
                    Brand = card.Brand,
                    LogoUrl = card.LogoUrl,
                    Category = card.Category,
                    CountryCode = card.CountryCode,
                    RedeemInstruction = card.RedeemInstruction
                })
                .ToListAsync();

            var options = new MemoryCacheEntryOptions()
                .SetAbsoluteExpiration(TimeSpan.FromMinutes(10));

            _cache.Set(cacheKey, cards, options);
        }


        return PartialView("_GiftCardListPartial", cards);
    }

}
