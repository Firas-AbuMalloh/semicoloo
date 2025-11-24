using System.Text.Json;
using System.Threading.Tasks;
using Azure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Internal;
using SemiColon.Models;
using SemiColon.Models.ViewModel;
using System.Text.Json; // تأكد من وجود هذا السطر في الأعلى

using JsonSerializer = System.Text.Json.JsonSerializer;
using System.Collections.Generic;
using Microsoft.Extensions.Caching.Memory;
using SemiColon.ServicesApi;
using System.Diagnostics;
using static Microsoft.EntityFrameworkCore.DbLoggerCategory;
using Reloadly.Airtime.Dto.Response;
using SemiColon.Application.Services.Reloadly;
using SemiColon.Application.Services.Caching;
using SemiColon.Application.Services.Pricing;

namespace SemiColon.Controllers
{
    public class ProductsController : Controller
    {
        private readonly MyDbContext _Db;
        private readonly ReloadlyAuthService _reloadly;
        private readonly IMemoryCache _cache;
        private readonly CategoryCacheService _categoryCache;
        private readonly TotalCountCacheService _countCache;
        private readonly GiftCardCacheService _giftCardCache;
        private readonly BrandAndCountryCacheService _brandAndCountryCache; // ✅ جديد
        private readonly IPricingService _pricingService;






        // مجموعة لتخزين الطلبات النشطة وتجنب التكرار
        private static readonly Dictionary<string, DateTime> _activeRequests = new Dictionary<string, DateTime>();
        private static readonly Dictionary<string, DateTime> _activeFavRequests = new Dictionary<string, DateTime>();
        private static readonly object _lockObj = new object();
        private static readonly object _favLockObj = new object();

        public ProductsController(MyDbContext Db,
            IMemoryCache cache,
            ReloadlyAuthService reloadly,
            CategoryCacheService categoryCache,
            TotalCountCacheService countCache,
            GiftCardCacheService giftCardCache,
            BrandAndCountryCacheService brandAndCountryCache,
            IPricingService pricingService)
        {
            _Db = Db;

            _reloadly = reloadly;
            _cache = cache;
            _categoryCache = categoryCache;
            _countCache = countCache;
            _giftCardCache = giftCardCache;
            _brandAndCountryCache = brandAndCountryCache;
            _pricingService = pricingService;
        }
        public async Task<IActionResult> cart()
        {
            var viewModel = new cartViewModel();
            string userIdString = HttpContext.Session.GetString("UserId");

            if (!string.IsNullOrEmpty(userIdString) && int.TryParse(userIdString, out int userId))
            {
                // 1. جلب كل عناصر السلة الخاصة بالمستخدم
                var cartItemsFromDb = await _Db.CartItems
                                                .Where(x => x.UserId == userId)
                                                .AsNoTracking()
                                                .ToListAsync();

                // 2. جلب كل تفاصيل المنتجات (Reloadly و Internal) بطلبات قليلة لتحسين الأداء
                var internalIds = cartItemsFromDb.Where(i => i.CardSource == "Internal").Select(i => i.CardId).ToList();
                var reloadlyIds = cartItemsFromDb.Where(i => i.CardSource == "Reloadly").Select(i => i.CardId).ToList();

                // استخدام Dictionary لسهولة البحث
                var internalProducts = await _Db.Cards.Where(c => internalIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id);
                var reloadlyProducts = await _Db.GiftCardsReloadlyApis.Where(p => reloadlyIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id);

                // 3. إضافة تفاصيل المنتجات إلى كائنات CartItem مباشرة (باستخدام [NotMapped])
                foreach (var item in cartItemsFromDb)
                {
                    if (item.CardSource == "Reloadly" && reloadlyProducts.ContainsKey(item.CardId))
                    {
                        var product = reloadlyProducts[item.CardId];
                        item.CardName = product.ProductName;
                        item.ImageUrl = product.LogoUrl;
                    }
                    else if (item.CardSource == "Internal" && internalProducts.ContainsKey(item.CardId))
                    {
                        var product = internalProducts[item.CardId];
                        item.CardName = product.CardName;
                        item.ImageUrl = $"/assets/images/product/{product.ImageUrl}"; // بناء المسار الكامل
                    }
                }

                viewModel._cartItem = cartItemsFromDb;
            }
            else
            {
                // منطق الزائر يبقى كما هو
                string cartCookieValue = Request.Cookies["temporaryCart"];
                if (!string.IsNullOrEmpty(cartCookieValue))
                {
                    try
                    {
                        viewModel._tempCart = JsonSerializer.Deserialize<List<temporaryCart>>(cartCookieValue);
                    }
                    catch
                    {
                        viewModel._tempCart = new List<temporaryCart>();
                    }
                }
            }

            return View(viewModel);
        }
        // يجب تغيير نوع الدالة لتكون غير متزامنة async
        public async Task<IActionResult> checkout()
        {
            string userIdString = HttpContext.Session.GetString("UserId");

            if (int.TryParse(userIdString, out int userId))
            {
                // الخطوة 1: اجلب كل منتجات السلة للمستخدم بدون أي ربط (join)
                var cartItemsFromDb = await _Db.CartItems
                                             .Where(ci => ci.UserId == userId)
                                             .ToListAsync();

                // الخطوة 2: تحقق من وجود منتجات في السلة
                if (cartItemsFromDb.Any())
                {
                    var viewModel = new List<temporaryCart>();
                    decimal subtotal = 0;

                    // الخطوة 3: قم بالمرور على كل منتج وتحديد مصدره
                    foreach (var item in cartItemsFromDb)
                    {
                        var tempItem = new temporaryCart
                        {
                            Id = item.Id,
                            CardID = item.CardId,
                            CardSource = item.CardSource,
                            Quantity = item.Quantity,
                            Price = item.Price,
                            RecipientAmount = item.RecipientAmount
                            // سيتم جلب الاسم والصورة من المصدر الصحيح أدناه
                        };

                        // جلب بيانات المنتج بناءً على مصدره
                        if (item.CardSource != null && item.CardSource.Equals("Reloadly", StringComparison.OrdinalIgnoreCase))
                        {
                            var cardInfo = await _Db.GiftCardsReloadlyApis.AsNoTracking()
                                                      .FirstOrDefaultAsync(c => c.Id == item.CardId);
                            if (cardInfo != null)
                            {
                                tempItem.CardName = cardInfo.ProductName;
                                tempItem.ImageUrl = cardInfo.LogoUrl;
                            }
                        }
                        else // يفترض أنه "Internal"
                        {
                            var cardInfo = await _Db.Cards.AsNoTracking()
                                                      .FirstOrDefaultAsync(c => c.Id == item.CardId);
                            if (cardInfo != null)
                            {
                                tempItem.CardName = cardInfo.CardName;
                                tempItem.ImageUrl = $"/assets/images/product/{cardInfo.ImageUrl}"; // افترضت مسار الصور هنا
                            }
                        }

                        viewModel.Add(tempItem);
                        subtotal += item.Quantity * item.Price;
                    }

                    // الخطوة 4: إرسال الإجمالي إلى الـ View لاستخدامه
                    ViewBag.Subtotal = subtotal;
                    ViewBag.Total = subtotal; // يمكنك تعديلها لاحقًا لإضافة الضرائب أو الشحن

                    // الخطوة 5: أرسل النموذج المكتمل إلى صفحة الدفع
                    return View(viewModel);
                }

                // إذا كانت السلة فارغة، اذهب لصفحة التسوق
                return RedirectToAction("Shopp", "Products"); // تم تصحيح اسم الدالة من Shopp
            }
            else
            {
                // إذا لم يكن المستخدم مسجلاً، اذهب لصفحة تسجيل الدخول
                return RedirectToAction("signIn", "User");
            }
        }


        public async Task<IActionResult> categoryShop(int? id)
        {

            if (id != null)
            {
                var products = await _Db.Categories.Where(p => p.MainCategoryId == id).ToListAsync();
                return View(products);
            }
            else
            {
                var products = await _Db.Categories.ToListAsync();
                return View(products);
            }

        }

        public IActionResult productDetails(int id, decimal? selectedPrice)
        {
            var product = _Db.GiftCardsReloadlyApis
                .Include(c => c.GiftCardPricesReloadlyApis)
                .FirstOrDefault(c => c.Id == id);

            if (product == null)
                return NotFound();

            var productsInSameCategory = _Db.GiftCardsReloadlyApis
                .Where(c => c.Category == product.Category && c.Id != product.Id)
                .ToList();

            // ✅ تقريب السعر لتفادي مشاكل الكسور
            if (selectedPrice.HasValue)
                selectedPrice = Math.Round(selectedPrice.Value, 2);

            var viewModel = new SingleDetailsViewModel
            {
                singleCard = product,
                cards = productsInSameCategory,
                SelectedPrice = selectedPrice
            };

            return View(viewModel);
        }

        [HttpGet]
        public async Task<IActionResult> GetCartCount()
        {
            int totalCount = 0;
            var userIdStr = HttpContext.Session.GetString("UserId");
            if (int.TryParse(userIdStr, out int userId))
            {
                var cart = await _Db.Carts.FirstOrDefaultAsync(c => c.UserId == userId);
                if (cart != null)
                {
                    totalCount = await _Db.CartItems
                        .Where(c => c.CartId == cart.Id)
                        .SumAsync(item => item.Quantity);
                }
            }
            else
            {
                var cookie = HttpContext.Request.Cookies["temporaryCart"];
                if (!string.IsNullOrEmpty(cookie))
                {
                    try
                    {
                        var items = JsonSerializer.Deserialize<List<temporaryCart>>(cookie);
                        totalCount = items?.Sum(i => i.Quantity) ?? 0;
                    }
                    catch
                    {
                        totalCount = 0;
                    }
                }
            }

            return Json(new { cartCount = totalCount });
        }


        [HttpPost]
        public async Task<IActionResult> addToCart(int id, int quantity = 1, decimal? selectedPrice = null, string cardSource = "Internal")
        {
            // تنظيف وتطبيع cardSource
            if (string.IsNullOrWhiteSpace(cardSource) || cardSource.ToLower() == "db")
                cardSource = "Internal";

            // منع التكرار السريع للطلبات
            string requestKey = $"cart_{id}_{cardSource}";
            lock (_lockObj)
            {
                var now = DateTime.Now;
                var keysToRemove = _activeRequests.Where(kvp => (now - kvp.Value).TotalSeconds > 2)
                    .Select(kvp => kvp.Key).ToList();
                foreach (var key in keysToRemove)
                    _activeRequests.Remove(key);
                if (_activeRequests.ContainsKey(requestKey))
                {
                    return Json(new { success = false, message = "Request is being processed, please wait..." });
                }
                _activeRequests[requestKey] = now;
            }

            try
            {
                string name = "", image = "";
                decimal priceToPay = 0;      //  السعر الذي سيدفعه العميل
                decimal recipientValue = 0;  //  القيمة التي سيحصل عليها العميل

                if (cardSource.Equals("Reloadly", StringComparison.OrdinalIgnoreCase))
                {
                    var card = await _Db.GiftCardsReloadlyApis
                        .AsNoTracking()
                        .Include(c => c.GiftCardPricesReloadlyApis)
                        .FirstOrDefaultAsync(c => c.Id == id);

                    if (card == null)
                    {
                        return Json(new { success = false, message = "Product not found." });
                    }

                    name = card.ProductName;
                    image = card.LogoUrl;

                    // --- المنطق الجديد والمحوري لحل المشكلة ---
                    if (!selectedPrice.HasValue || selectedPrice == 0) // الحالة: الإضافة من صفحة المتجر
                    {
                        if (card.DenominationType == "FIXED")
                        {
                            var lowestPriceOption = card.GiftCardPricesReloadlyApis
                                                        .OrderBy(p => p.SenderAmount)
                                                        .FirstOrDefault();
                            if (lowestPriceOption != null)
                            {
                                recipientValue = lowestPriceOption.RecipientAmount ?? 0;
                                // ✅ استدعاء الدالة الجديدة الصحيحة
                                priceToPay = _pricingService.CalculateFinalPrice(card, recipientValue, lowestPriceOption.SenderAmount ?? 0);
                            }
                        }
                        else if (card.DenominationType == "RANGE")
                        {
                            return Json(new { success = false, message = "Please select a price from the product page.", redirectToDetails = true, productId = id });
                        }
                    }
                    else // الحالة: الإضافة من صفحة التفاصيل (مع سعر محدد)
                    {
                        
                        // ✅ الكود الصحيح
                        var priceOption = card.GiftCardPricesReloadlyApis
                                              .FirstOrDefault(p => Math.Abs((p.RecipientAmount ?? 0) - selectedPrice.Value) < 0.001m);
                        if (priceOption == null)
                        {
                            return Json(new { success = false, message = "Invalid price selected." });
                        }

                        recipientValue = priceOption.RecipientAmount ?? 0;
                        // ✅ استدعاء الدالة الجديدة الصحيحة
                        priceToPay = _pricingService.CalculateFinalPrice(card, recipientValue, priceOption.SenderAmount ?? 0);
                    }
                }
                else // البطاقات الداخلية
                {
                    var card = await _Db.Cards.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
                    if (card == null) return Json(new { success = false, message = "Internal product not found." });

                    name = card.CardName;
                    image = $"/assets/images/product/{card.ImageUrl}";
                    priceToPay = card.Price;
                    recipientValue = card.Price;
                }

                if (priceToPay <= 0)
                {
                    return Json(new { success = false, message = "Invalid price detected." });
                }

                // --- منطق الحفظ في السلة (للمستخدم والزائر) ---
                if (int.TryParse(HttpContext.Session.GetString("UserId"), out int userId))
                {
                    // مستخدم مسجل
                    using var transaction = await _Db.Database.BeginTransactionAsync();
                    try
                    {
                        var cart = await _Db.Carts.FirstOrDefaultAsync(c => c.UserId == userId);
                        if (cart == null)
                        {
                            cart = new Cart { UserId = userId, CreatedAt = DateTime.Now };
                            _Db.Carts.Add(cart);
                            await _Db.SaveChangesAsync();
                        }

                        var existingItem = await _Db.CartItems.FirstOrDefaultAsync(c =>
                            c.CartId == cart.Id && c.CardId == id && c.CardSource == cardSource && c.RecipientAmount == recipientValue);

                        if (existingItem != null)
                        {
                            existingItem.Quantity += quantity;
                            existingItem.UpdatedAt = DateTime.Now;
                        }
                        else
                        {
                            var newItem = new CartItem
                            {
                                CartId = cart.Id,
                                CardId = id,
                                Quantity = quantity,
                                Price = priceToPay,
                                RecipientAmount = recipientValue, // حفظ القيمة الجديدة
                                CardSource = cardSource,
                                CreatedAt = DateTime.Now,
                                UpdatedAt = DateTime.Now,
                                UserId = userId
                            };
                            _Db.CartItems.Add(newItem);
                        }

                        await _Db.SaveChangesAsync();
                        await transaction.CommitAsync();

                        var totalCount = await _Db.CartItems.Where(c => c.UserId == userId).SumAsync(c => c.Quantity);
                        return Json(new { success = true, message = "Product added to cart!", cartCount = totalCount });
                    }
                    catch (Exception)
                    {
                        await transaction.RollbackAsync();
                        return Json(new { success = false, message = "Failed to add product to cart." });
                    }
                }
                else
                {
                    // زائر
                    const string cartCookie = "temporaryCart";
                    var cartList = new List<temporaryCart>();
                    if (Request.Cookies.TryGetValue(cartCookie, out string cookieValue))
                    {
                        try { cartList = JsonSerializer.Deserialize<List<temporaryCart>>(cookieValue) ?? new List<temporaryCart>(); }
                        catch { cartList = new List<temporaryCart>(); }
                    }

                    var existing = cartList.FirstOrDefault(c => c.CardID == id && c.CardSource == cardSource && c.RecipientAmount == recipientValue);

                    if (existing != null)
                    {
                        existing.Quantity += quantity;
                    }
                    else
                    {
                        var temp = new temporaryCart
                        {
                            Id = new Random().Next(1, int.MaxValue),
                            CardID = id,
                            Quantity = quantity,
                            Price = priceToPay,
                            RecipientAmount = recipientValue, // حفظ القيمة الجديدة
                            CardName = name,
                            ImageUrl = image,
                            CardSource = cardSource,
                            CreatedAt = DateTime.Now
                        };
                        cartList.Add(temp);
                    }

                    var options = new CookieOptions { Expires = DateTime.Now.AddDays(30), HttpOnly = true, Secure = true };
                    Response.Cookies.Append(cartCookie, JsonSerializer.Serialize(cartList), options);

                    return Json(new { success = true, message = "Product added to cart (guest mode)!", cartCount = cartList.Sum(c => c.Quantity) });
                }
            }
            catch (Exception)
            {
                // Log the error
                return Json(new { success = false, message = "An unexpected error occurred." });
            }
            finally
            {
                lock (_lockObj)
                {
                    _activeRequests.Remove(requestKey);
                }
            }
        }
       
        [HttpPost]
        public async Task<IActionResult> addToFavorites(int id, string cardSource = "Internal", decimal? selectedPrice = null)
        {
            // ✅ تطبيع مصدر البطاقة
            if (string.IsNullOrWhiteSpace(cardSource) || cardSource.ToLower() == "db")
                cardSource = "Internal";

            Console.WriteLine($"🔍 addToFavorites called - ID: {id}, CardSource: {cardSource}");

            string userIdStr = HttpContext.Session.GetString("UserId");

            // ✅ المستخدم غير مسجل دخول → إرجاع بيانات للـ localStorage
            if (string.IsNullOrEmpty(userIdStr))
            {
                Console.WriteLine("👤 User not logged in, returning data for localStorage");

                string name = "", image = "";

                try
                {
                    if (cardSource.Equals("Reloadly", StringComparison.OrdinalIgnoreCase))
                    {
                        var card = await _Db.GiftCardsReloadlyApis.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
                        if (card != null)
                        {
                            name = card.ProductName;
                            image = card.LogoUrl;
                        }
                    }
                    else
                    {
                        var card = await _Db.Cards.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
                        if (card != null)
                        {
                            name = card.CardName;
                            image = card.ImageUrl;
                        }
                    }

                    return Json(new
                    {
                        requiresLogin = true,
                        favoriteData = new
                        {
                            productId = id,
                            cardSource = cardSource,
                            selectedPrice = selectedPrice,
                            name = name,
                            image = image
                        }
                    });
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Error getting card data for guest: {ex.Message}");
                    return Json(new { success = false, message = "Error retrieving product information." });
                }
            }

            if (!int.TryParse(userIdStr, out int userId))
            {
                Console.WriteLine("❌ Invalid user session");
                return Json(new { success = false, message = "Invalid user session." });
            }

            try
            {
                // ✅ البحث عن المفضلة الموجودة بناءً على UserId + CardId + CardSource
                var existing = await _Db.Favorites.FirstOrDefaultAsync(f =>
                    f.UserId == userId &&
                    f.CardId == id &&
                    f.CardSource == cardSource);

                bool isAdded;
                string message;

                if (existing != null)
                {
                    // ✅ إزالة من المفضلة
                    _Db.Favorites.Remove(existing);
                    await _Db.SaveChangesAsync();
                    isAdded = false;
                    message = "Removed from favorites successfully!";
                    Console.WriteLine($"❌ Removed from favorites - ID: {id}, CardSource: {cardSource}");
                }
                else
                {
                    // ✅ إضافة إلى المفضلة
                    var newFavorite = new Favorite
                    {
                        UserId = userId,
                        CardId = id,
                        CardSource = cardSource,
                        CreatedAt = DateTime.Now
                    };

                    _Db.Favorites.Add(newFavorite);
                    await _Db.SaveChangesAsync();
                    isAdded = true;
                    message = "Added to favorites successfully!";
                    Console.WriteLine($"✅ Added to favorites - ID: {id}, CardSource: {cardSource}");
                }

                // ✅ إرجاع النتيجة الصحيحة
                return Json(new
                {
                    success = true,
                    added = isAdded,
                    message = message
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error in addToFavorites: {ex.Message}");
                return Json(new { success = false, message = "An error occurred while updating your favorites." });
            }
        }



        public async Task<IActionResult> removeFromCart(int? id, bool isAjax = false)
        {
            int totalCount = 0;
            int userId;

            // إذا كان المستخدم مسجل دخول
            if (int.TryParse(HttpContext.Session.GetString("UserId"), out userId))
            {
                if (id.HasValue && id != 0)
                {
                    var cartItem = _Db.CartItems.FirstOrDefault(item => item.UserId == userId && item.Id == id);
                    if (cartItem != null)
                    {
                        _Db.CartItems.Remove(cartItem);
                        await _Db.SaveChangesAsync();
                    }
                }
                else
                {
                    var cartItems = _Db.CartItems.Where(item => item.UserId == userId).ToList();
                    if (cartItems.Any())
                    {
                        _Db.CartItems.RemoveRange(cartItems);
                        await _Db.SaveChangesAsync();
                    }
                }

                // Get updated cart count
                var cart = await _Db.Carts.FirstOrDefaultAsync(c => c.UserId == userId);
                if (cart != null)
                {
                    totalCount = await _Db.CartItems
                        .Where(c => c.CartId == cart.Id)
                        .SumAsync(item => item.Quantity);
                }
            }
            else // المستخدم غير مسجل دخول (زائر)
            {
                // استرجاع الكوكي
                const string cartCookie = "temporaryCart";
                string cartCookieValue = Request.Cookies[cartCookie];

                if (!string.IsNullOrEmpty(cartCookieValue))
                {
                    // فك الكوكيز إلى ليست
                    var tempCartList = JsonSerializer.Deserialize<List<temporaryCart>>(cartCookieValue);

                    if (tempCartList != null)
                    {
                        if (id.HasValue && id != 0)
                        {
                            var itemToRemove = tempCartList.FirstOrDefault(x => x.Id == id.Value);
                            if (itemToRemove != null)
                            {
                                tempCartList.Remove(itemToRemove);
                            }
                        }
                        else
                        {
                            // حذف جميع العناصر
                            tempCartList.Clear();
                        }

                        // إعادة كتابة الكوكيز بعد التعديل أو الحذف
                        CookieOptions options = new CookieOptions
                        {
                            Expires = DateTime.Now.AddDays(1)
                        };

                        if (tempCartList.Any())
                        {
                            Response.Cookies.Append(cartCookie, JsonSerializer.Serialize(tempCartList), options);
                            totalCount = tempCartList.Sum(i => i.Quantity);
                        }
                        else
                        {
                            Response.Cookies.Delete(cartCookie);
                            totalCount = 0;
                        }
                    }
                }
                else
                {
                    // لا يوجد أي بيانات بالكوكيز - حذف نهائي احتياطي
                    Response.Cookies.Delete("Cart");
                    totalCount = 0;
                }
            }

            if (isAjax)
            {
                return Json(new { success = true, message = "Item removed from cart", cartCount = totalCount });
            }
            else
            {
                return RedirectToAction("cart");
            }
        }

        [HttpGet]
        public async Task<IActionResult> GetUserFavorites()
        {
            try
            {
                string userIdStr = HttpContext.Session.GetString("UserId");

                // ✅ الزائر لا يمتلك مفضلة على الخادم
                if (string.IsNullOrEmpty(userIdStr))
                {
                    return Json(new { success = true, favorites = new List<int>() });
                }

                if (!int.TryParse(userIdStr, out int userId))
                {
                    return Json(new { success = false, message = "Invalid user session." });
                }

                // ✅ المستخدم المسجل - استرجاع المفضلة من قاعدة البيانات
                var favorites = await _Db.Favorites
                    .Where(f => f.UserId == userId)
                    .Select(f => f.CardId)
                    .ToListAsync();

                return Json(new { success = true, favorites });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = $"Error: {ex.Message}" });
            }
        }


        // ✅ GetFavoritesCount أكشن معدل بشكل آمن ودقيق للمستخدم المسجل فقط
        [HttpGet]
        public async Task<IActionResult> GetFavoritesCount()
        {
            try
            {
                // ✅ تحقق من جلسة المستخدم المسجل
                string userIdStr = HttpContext.Session.GetString("UserId");
                if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out int userId))
                {
                    return Json(new { success = false, message = "User not logged in.", favoritesCount = 0 });
                }

                // ✅ عدّ المفضلات الخاصة بالمستخدم من قاعدة البيانات
                int favoritesCount = await _Db.Favorites
                    .Where(f => f.UserId == userId)
                    .CountAsync();

                return Json(new { success = true, favoritesCount });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error in GetFavoritesCount: {ex.Message}");
                return Json(new { success = false, message = "Error retrieving favorites count.", favoritesCount = 0 });
            }
        }


        [HttpPost]
        // ✅ 1. قمنا بتغيير نوع المدخل ليكون أكثر دقة
        
        public async Task<IActionResult> GetCardsByIds([FromBody] List<FavoriteIdInput> favoriteInputs)
        {
            if (favoriteInputs == null || !favoriteInputs.Any())
            {
                return Json(new { success = false, message = "No items specified." });
            }

            var reloadlyIds = favoriteInputs
                .Where(f => f.CardSource == "Reloadly")
                .Select(f => f.CardID)
                .ToList();

            var internalIds = favoriteInputs
                .Where(f => f.CardSource != "Reloadly")
                .Select(f => f.CardID)
                .ToList();

            // ✅ 1. قمنا بإضافة .Include لجلب بيانات الأسعار من الجدول المرتبط
            var reloadlyCards = await _Db.GiftCardsReloadlyApis
                .Include(card => card.GiftCardPricesReloadlyApis)
                .Where(c => reloadlyIds.Contains(c.Id))
                .Select(card => new SemiColon.Models.ViewModel.temporaryFavorite
                {
                    CardID = card.Id,
                    CardName = card.ProductName,
                    ImageUrl = card.LogoUrl,
                    CardSource = "Reloadly",
                    DenominationType = card.DenominationType,
                    MinPrice = card.DenominationType == "RANGE" ? card.MinRecipientDenomination : null,
                    MaxPrice = card.DenominationType == "RANGE" ? card.MaxRecipientDenomination : null,

                    // ✅ 2. التصحيح الجوهري: نحن الآن نستخلص الأسعار من القائمة الصحيحة
                    FixedPrices = card.DenominationType == "FIXED"
                                  ? card.GiftCardPricesReloadlyApis
                                        .Where(p => p.RecipientAmount.HasValue)
                                        .Select(p => p.RecipientAmount.Value)
                                        .ToList()
                                  : new List<decimal>()
                })
                .ToListAsync();

            // هذا الجزء يبقى كما هو (مع التنبيه لتعديله ليلائم جدولك الداخلي)
            var internalCards = await _Db.Cards
                .Where(c => internalIds.Contains(c.Id))
                .Select(card => new SemiColon.Models.ViewModel.temporaryFavorite
                {
                    CardID = card.Id,
                    CardName = card.CardName,
                    ImageUrl = card.ImageUrl,
                    CardSource = "Internal",

                    // تنبيه: عدّل هذا الجزء ليناسب بنية جدول "Cards" الداخلي لديك
                    DenominationType = "FIXED",
                    MinPrice = null,
                    MaxPrice = null,
                    FixedPrices = new List<decimal> { 10, 20, 50 }
                })
                .ToListAsync();

            var allCards = reloadlyCards.Concat(internalCards);

            return Json(new { success = true, cards = allCards });
        }

        [HttpGet]
        public async Task<IActionResult> Favorites()
        {
            string userIdStr = HttpContext.Session.GetString("UserId");
            if (string.IsNullOrEmpty(userIdStr) || !int.TryParse(userIdStr, out int userId))
            {
                ViewBag.IsAnonymous = true;
                return View(new List<temporaryFavorite>());
            }

            try
            {
                var userFavorites = await _Db.Favorites
                    .Where(f => f.UserId == userId)
                    .AsNoTracking()
                    .ToListAsync();

                if (!userFavorites.Any())
                {
                    return View(new List<temporaryFavorite>());
                }

                var finalFavoritesList = new List<temporaryFavorite>();

                // قاموس لتخزين كل معلومات التسعير الإضافية
                var pricingInfo = new Dictionary<int, (string Type, decimal? Min, decimal? Max, List<decimal> Prices)>();

                // جلب كل IDs المنتجات المفضلة مرة واحدة
                var allFavoritedCardIds = userFavorites.Select(f => f.CardId.Value).Distinct().ToList();

                // جلب تفاصيل كل المنتجات بطلبات قليلة من قاعدة البيانات
                var internalProducts = await _Db.Cards
                    .Where(c => allFavoritedCardIds.Contains(c.Id))
                    .ToDictionaryAsync(c => c.Id);

                var reloadlyProducts = await _Db.GiftCardsReloadlyApis
                    .Include(p => p.GiftCardPricesReloadlyApis)
                    .Where(p => allFavoritedCardIds.Contains(p.Id))
                    .ToDictionaryAsync(p => p.Id);

                // بناء القائمة النهائية وتعبئة قاموس معلومات التسعير
                foreach (var fav in userFavorites)
                {
                    if (!fav.CardId.HasValue) continue;

                    int cardId = fav.CardId.Value;

                    if (fav.CardSource == "Reloadly" && reloadlyProducts.ContainsKey(cardId))
                    {
                        var product = reloadlyProducts[cardId];
                        finalFavoritesList.Add(new temporaryFavorite { CardID = product.Id, CardName = product.ProductName, ImageUrl = product.LogoUrl, CardSource = "Reloadly" });
                        pricingInfo[cardId] = (product.DenominationType, product.MinSenderDenomination, product.MaxSenderDenomination, product.GiftCardPricesReloadlyApis.Select(p => p.SenderAmount ?? 0).ToList());
                    }
                    else if (fav.CardSource == "Internal" && internalProducts.ContainsKey(cardId))
                    {
                        var product = internalProducts[cardId];
                        finalFavoritesList.Add(new temporaryFavorite { CardID = product.Id, CardName = product.CardName, ImageUrl = $"/assets/images/product/{product.ImageUrl}", CardSource = "Internal" });
                        pricingInfo[cardId] = ("FIXED", product.Price, product.Price, new List<decimal> { product.Price });
                    }
                }

                // تمرير معلومات التسعير الإضافية إلى الـ View
                ViewData["PricingInfo"] = pricingInfo;

                ViewBag.IsAnonymous = false;
                return View(finalFavoritesList.OrderBy(f => f.CardName).ToList());
            }
            catch (Exception ex)
            {
                // Log the exception ex
                TempData["ErrorMessage"] = "An error occurred while loading your wishlist.";
                return RedirectToAction("Index", "Home");
            }
        }

        // في ProductsController.cs
        [HttpGet]
        public IActionResult CheckLoginStatus()
        {
            // ✅ استخدام نفس طريقة التحقق المعتمدة في تطبيقك
            string userIdStr = HttpContext.Session.GetString("UserId");

            // إذا كانت قيمة "UserId" موجودة في الـ Session، فالمستخدم مسجل دخوله
            bool isAuthenticated = !string.IsNullOrEmpty(userIdStr);

            return Json(new { isAuthenticated });
        }


        [HttpPost]
        [ValidateAntiForgeryToken]

        public IActionResult checkDiscountCheckout(string discount)
        {

            int userId;
            if (int.TryParse(HttpContext.Session.GetString("UserId"), out userId))
            {
                decimal discountValue = 0;
                decimal sub = 0;
                decimal total = 0;
                // Fix: Use nameof(Card) to specify the navigation property as a string
                var cartItems = _Db.CartItems.Where(id => id.UserId == userId).Include(nameof(Card)).ToList();
                var discountCode = _Db.Discounts.FirstOrDefault(x => x.DiscountCode == discount);

                if (discountCode != null)
                {
                    discountValue = discountCode.DiscountValue;
                }
                else
                {
                    discountValue = 0;
                }

                if (cartItems.Any())
                {
                    var temporaryCartItems = cartItems.Select(cartItem => new temporaryCart
                    {
                        CardID = cartItem.CardId, // Accessing CardId from individual CartItem
                        CardName = cartItem.Card.CardName, // Accessing CardName from the related Card entity
                        Quantity = cartItem.Quantity,
                        Price = cartItem.Price,


                    }).ToList();

                    foreach (var temp in temporaryCartItems)
                    {
                        sub += temp.Quantity * temp.Price;
                    }
                    total = sub - (sub * discountValue / 100);

                    temporaryCartItems[0].Subtotal = sub;
                    temporaryCartItems[0].Total = total;
                    temporaryCartItems[0].discount = sub * discountValue / 100;

                    return View("checkout", temporaryCartItems);
                }
                return RedirectToAction("checkout");
            }
            else
                return RedirectToAction(nameof(checkout));
        }




        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> CheckoutBtn(
          string phone,
          string email,
          bool sendAsGift,
          string firstNameGift,
          string lastNameGift,
          string phoneGift,
          string emailGift,
          string massegeGift,
          string payment,
          decimal discount,
          decimal subtotal,
          decimal total

      )
        {
            int userId;
            if (int.TryParse(HttpContext.Session.GetString("UserId"), out userId))
            {

                var cart = await _Db.Carts.FirstOrDefaultAsync(uId => uId.UserId == userId);
                var cartItems = await _Db.CartItems.Where(x => x.CartId == cart.Id).ToListAsync();

                if (cartItems != null)
                {
                    var order = new Order
                    {
                        UserId = userId,
                        OrderDate = DateTime.Now,
                        TotalAmount = total,

                        Status = "Completed", // أو أي حالة أخرى تناسب تطبيقك

                        CreatedAt = DateTime.Now,


                        PhoneNumber = phone,

                        Email = email,
                        IsSendAsGift = sendAsGift,
                        FirstNameGift = firstNameGift,
                        LastNameGift = lastNameGift,
                        PhoneNumberGift = phoneGift,
                        EmailGift = emailGift,
                        MassegeGift = massegeGift,
                        PaymentMethod = payment,
                        DiscountValue = discount,
                        Subtotal = subtotal,
                    };
                    _Db.Orders.Add(order);
                    await _Db.SaveChangesAsync();
                    foreach (var item in cartItems)
                    {
                        var orderDetail = new OrderDetail
                        {
                            OrderId = order.Id,
                            CardId = item.CardId,
                            Quantity = item.Quantity,
                            Price = item.Price
                        };
                        _Db.OrderDetails.Add(orderDetail);
                    }
                    await _Db.SaveChangesAsync();
                }

                if (cartItems.Any())
                {
                    _Db.CartItems.RemoveRange(cartItems);
                    await _Db.SaveChangesAsync();
                }
                _Db.Remove(cart);
                await _Db.SaveChangesAsync();




            }
            return RedirectToAction("index", "Home");
        }

        [HttpPost]
        public async Task<IActionResult> inc(int id)
        {
            int newQuantity = 0;
            bool success = false;
            string message = "";

            if (HttpContext.Session.GetString("UserId") != null)
            {
                // المستخدم مسجل
                var cart = await _Db.CartItems.FindAsync(id);
                if (cart != null)
                {
                    cart.Quantity++;
                    _Db.CartItems.Update(cart);
                    await _Db.SaveChangesAsync();
                    newQuantity = cart.Quantity;
                    success = true;
                    message = "تم زيادة الكمية.";
                }
                else
                {
                    message = "العنصر غير موجود.";
                }
            }
            else
            {
                // المستخدم غير مسجل
                const string cartCookie = "temporaryCart";
                string cartCookieValue = Request.Cookies[cartCookie];
                List<temporaryCart> cartList = new List<temporaryCart>();

                if (!string.IsNullOrEmpty(cartCookieValue))
                {
                    try
                    {
                        cartList = JsonSerializer.Deserialize<List<temporaryCart>>(cartCookieValue);
                        var item = cartList.FirstOrDefault(x => x.Id == id);
                        if (item != null)
                        {
                            item.Quantity++;
                            newQuantity = item.Quantity;
                            success = true;
                            message = "تم زيادة الكمية.";
                        }
                        else
                        {
                            message = "العنصر غير موجود.";
                        }

                        Response.Cookies.Append(cartCookie, JsonSerializer.Serialize(cartList), new CookieOptions
                        {
                            Expires = DateTime.Now.AddDays(30)
                        });
                    }
                    catch (JsonException ex)
                    {
                        Console.WriteLine("Error in inc cookie: " + ex.Message);
                        message = "خطأ في معالجة البيانات.";
                    }
                }
                else
                {
                    message = "السلة فارغة.";
                }
            }

            return Json(new { success, newQuantity, message });
        }

        [HttpPost]
        public async Task<IActionResult> dec(int id)
        {
            int newQuantity = 0;
            bool success = false;
            string message = "";

            if (HttpContext.Session.GetString("UserId") != null)
            {
                // المستخدم مسجل
                var cart = await _Db.CartItems.FindAsync(id);
                if (cart != null)
                {
                    cart.Quantity--;
                    if (cart.Quantity <= 0)
                    {
                        _Db.CartItems.Remove(cart);
                        message = "تم حذف العنصر.";
                    }
                    else
                    {
                        _Db.CartItems.Update(cart);
                        newQuantity = cart.Quantity;
                        success = true;
                        message = "تم تقليل الكمية.";
                    }
                    await _Db.SaveChangesAsync();
                }
                else
                {
                    message = "العنصر غير موجود.";
                }
            }
            else
            {
                // المستخدم غير مسجل
                const string cartCookie = "temporaryCart";
                string cartCookieValue = Request.Cookies[cartCookie];
                List<temporaryCart> cartList = new List<temporaryCart>();

                if (!string.IsNullOrEmpty(cartCookieValue))
                {
                    try
                    {
                        cartList = JsonSerializer.Deserialize<List<temporaryCart>>(cartCookieValue);
                        var item = cartList.FirstOrDefault(x => x.Id == id);
                        if (item != null)
                        {
                            item.Quantity--;
                            if (item.Quantity <= 0)
                            {
                                cartList.Remove(item);
                                message = "تم حذف العنصر.";
                            }
                            else
                            {
                                newQuantity = item.Quantity;
                                success = true;
                                message = "تم تقليل الكمية.";
                            }
                        }
                        else
                        {
                            message = "العنصر غير موجود.";
                        }

                        Response.Cookies.Append(cartCookie, JsonSerializer.Serialize(cartList), new CookieOptions
                        {
                            Expires = DateTime.Now.AddDays(30)
                        });
                    }
                    catch (JsonException ex)
                    {
                        Console.WriteLine("Error in dec cookie: " + ex.Message);
                        message = "خطأ في معالجة البيانات.";
                    }
                }
                else
                {
                    message = "السلة فارغة.";
                }
            }

            return Json(new { success, newQuantity, message });
        }




        public async Task<IActionResult> Shopp(string category = "", string country = "", string brand = "", string searchTerm = "")
        {
            const int pageSize = 21;

            // --- ✅ الخطوة 1: جلب البيانات المفلترة مباشرة من خدمة الكاش الذكية ---
            // نمرر كل الفلاتر (category, country, brand) إلى خدمة الكاش
            var filteredViewModels = await _giftCardCache.GetOrSetAsync(category, country, brand);

            // --- ✅ الخطوة 2: تطبيق فلتر البحث فقط (لأنه ديناميكي ولا يمكن تخزينه في الكاش) ---
            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                searchTerm = searchTerm.ToLower();
                // القائمة مفلترة مسبقًا، نحن فقط نبحث بداخلها
                filteredViewModels = filteredViewModels.Where(c =>
                    (c.ProductName?.ToLower().Contains(searchTerm) == true) ||
                    (c.Brand?.ToLower().Contains(searchTerm) == true)
                ).ToList();
            }

            // --- ❌ تم حذف الفلترة اليدوية القديمة للـ country والـ brand من هنا ---

            // --- الخطوة 3: تطبيق الـ Paging وتجهيز الموديل النهائي (تبقى كما هي) ---
            var pagedViewModels = filteredViewModels.Take(pageSize).ToList();
            var (availableCountries, availableBrands) = await _brandAndCountryCache.GetOrUpdateAsync(category);
            var categories = await _categoryCache.GetOrUpdateCategoriesAsync();

            var model = new PagedGiftCardsViewModel
            {
                Cards = pagedViewModels,
                TotalCount = filteredViewModels.Count,
                DisplayedCount = pagedViewModels.Count,
                SelectedCategory = category,
                SelectedCountry = country,
                SelectedBrand = brand,
                SearchTerm = searchTerm,
                CategoriesWithCount = categories,
                AvailableCountries = availableCountries,
                AvailableBrands = availableBrands,
            };

            return View("_shop", model);
        }
        public async Task<IActionResult> LoadMore(int page, string category = "", string country = "", string brand = "")
        {
            var pageSize = 21;

            // ✅ 1. استدعاء خدمة الكاش مع كل الفلاتر (category, country, brand)
            var cards = await _giftCardCache.GetOrSetAsync(category, country, brand);

            // ❌ 2. حذف الفلترة اليدوية البطيئة (لم نعد بحاجة إليها)
            //    if (!string.IsNullOrEmpty(country)) ...
            //    if (!string.IsNullOrEmpty(brand)) ...

            // 3. تطبيق الـ Paging على القائمة المفلترة مسبقًا
            var pagedCards = cards.Skip((page - 1) * pageSize).Take(pageSize).ToList();

            return PartialView("_GiftCardListPartial", new PagedGiftCardsViewModel
            {
                Cards = pagedCards,
                TotalCount = cards.Count,
                DisplayedCount = pagedCards.Count
            });
        }
        [HttpGet]
        public async Task<IActionResult> GetCountriesByCategory(string category)
        {
            var (availableCountries, _) = await _brandAndCountryCache.GetOrUpdateAsync(category);
            return Json(availableCountries);
        }

        
        [HttpGet]
        public async Task<IActionResult> GetBrandsByCategory(string category, string country = "")
        {
            // 🧠 استخدام الكاش الجديد لجلب الدول والبراندات حسب الفئة
            var (availableCountries, availableBrands) = await _brandAndCountryCache.GetOrUpdateAsync(category);

            // ✅ إذا حدد الدولة، فلتر البراندات حسب البطاقات الموجودة فعلياً في هذه الدولة
            if (!string.IsNullOrEmpty(country))
            {
                var cards = await _giftCardCache.GetOrSetAsync(category, country, "");
                
                availableBrands = cards
                    .Where(c => c.CountryCode == country && !string.IsNullOrEmpty(c.Brand))
                    .Select(c => c.Brand)
                    .Distinct()
                    .OrderBy(b => b)
                    .ToList();
            }

            return Json(availableBrands);
        }


        [HttpGet]
        public async Task<IActionResult> GetBrandsByCategoryAndCountry(string category, string country)
        {
            var brands = await _Db.GiftCardsReloadlyApis
                .AsNoTracking()
                .Where(c =>
                    (string.IsNullOrEmpty(category) || c.Category == category) &&
                    (string.IsNullOrEmpty(country) || c.CountryCode == country))
                .Where(c => !string.IsNullOrEmpty(c.Brand))
                .Select(c => c.Brand)
                .Distinct()
                .OrderBy(b => b)
                .ToListAsync();

            return Json(brands);
        }


        public async Task<IActionResult> FilterCards(string category = "", string country = "", string brand = "", string searchTerm = "", int page = 1)
        {
            const int pageSize = 21;

            var cards = await _giftCardCache.GetOrSetAsync(category, country, brand);

            if (!string.IsNullOrEmpty(country))
                cards = cards.Where(c => c.CountryCode == country).ToList();

            if (!string.IsNullOrEmpty(brand))
                cards = cards.Where(c => c.Brand == brand).ToList();

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var terms = searchTerm.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries);

                cards = cards.Where(c =>
                {
                    var product = c.ProductName?.ToLower() ?? "";
                    var brandName = c.Brand?.ToLower() ?? "";

                    return terms.All(term =>
                        product.Contains(term) ||
                        brandName.Contains(term)
                    );
                }).ToList();
            }

            var totalCount = cards.Count;
            var pagedCards = cards.Skip((page - 1) * pageSize).Take(pageSize).ToList();

            var model = new PagedGiftCardsViewModel
            {
                Cards = pagedCards,
                TotalCount = totalCount,
                DisplayedCount = pagedCards.Count,
                SelectedCategory = category,
                SelectedCountry = country,
                SelectedBrand = brand,
                SearchTerm = searchTerm
            };

            return PartialView("_GiftCardListPartial", model);
        }

        public static int LevenshteinDistance(string s, string t)
        {
            if (string.IsNullOrEmpty(s)) return t?.Length ?? 0;
            if (string.IsNullOrEmpty(t)) return s.Length;

            int[,] d = new int[s.Length + 1, t.Length + 1];

            for (int i = 0; i <= s.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= t.Length; j++) d[0, j] = j;

            for (int i = 1; i <= s.Length; i++)
            {
                for (int j = 1; j <= t.Length; j++)
                {
                    int cost = s[i - 1] == t[j - 1] ? 0 : 1;
                    d[i, j] = Math.Min(
                        Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                        d[i - 1, j - 1] + cost);
                }
            }

            return d[s.Length, t.Length];
        }


    }

}