using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SemiColon.Application.Dtos;
using SemiColon.Models;
using System.Net.Http.Headers;
using static System.Net.WebRequestMethods;


namespace SemiColon.Application.Services.Reloadly
{
    public class ReloadlyAuthService
    {
        // ✅ 1. تعريف متغيرات جديدة لتخزين الإعدادات الديناميكية
        private readonly string? _clientId;
        private readonly string? _clientSecret;
        private readonly string? _authUrl;
        private readonly string? _apiUrl;
        private readonly string? _audience;
        private readonly IMemoryCache _cache;
        private readonly HttpClient _http;
        private readonly ILogger<ReloadlyAuthService> _logger;


        // ✅ 2. تحديث الـ Constructor ليقرأ كل الإعدادات ويختار الروابط الصحيحة
        public ReloadlyAuthService(IMemoryCache cache, IConfiguration config, ILogger<ReloadlyAuthService> logger)
        {
            _cache = cache;
            _http = new HttpClient();
            _logger = logger;

            var reloadlyConfig = config.GetSection("Reloadly");

            // قراءة الإعدادات
            _clientId = reloadlyConfig["ClientId"];
            _clientSecret = reloadlyConfig["ClientSecret"];
            bool isSandbox = reloadlyConfig.GetValue<bool>("IsSandbox");

            // اختيار الروابط بناءً على وضع التشغيل
            if (isSandbox)
            {
                _authUrl = reloadlyConfig["AuthUrlSandbox"];
                _apiUrl = reloadlyConfig["ApiUrlSandbox"];
                _audience = reloadlyConfig["ApiUrlSandbox"];
            }
            else
            {
                _authUrl = reloadlyConfig["AuthUrl"];
                _apiUrl = reloadlyConfig["ApiUrl"];
                _audience = reloadlyConfig["ApiUrl"];
            }

            // ✅ --- التحقق الدفاعي --- ✅
            // هذا الكود سيتأكد من أن الإعدادات تم تحميلها بنجاح
            if (string.IsNullOrEmpty(_clientId))
                throw new InvalidOperationException("Reloadly 'ClientId' is missing in configuration.");
            if (string.IsNullOrEmpty(_clientSecret))
                throw new InvalidOperationException("Reloadly 'ClientSecret' is missing in configuration.");
            if (string.IsNullOrEmpty(_authUrl))
                throw new InvalidOperationException("Reloadly Auth URL is missing in configuration. Check 'AuthUrl' or 'AuthUrlSandbox'.");
            if (string.IsNullOrEmpty(_apiUrl))
                throw new InvalidOperationException("Reloadly API URL is missing in configuration. Check 'ApiUrl' or 'ApiUrlSandbox'.");
        }
        public async Task<string> GetAccessToken()
        {
            if (_cache.TryGetValue("reloadly_token", out string token))
                return token;

            var form = new Dictionary<string, string>
            {
                { "client_id", _clientId },
                { "client_secret", _clientSecret },
                { "grant_type", "client_credentials" },
                { "audience", _audience } // ✅ 3. استخدام الـ audience الديناميكي
            };

            // ✅ 4. استخدام رابط المصادقة الديناميكي
            var response = await _http.PostAsync($"{_authUrl}/oauth/token", new FormUrlEncodedContent(form));
            var json = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                // لعرض الخطأ بشكل أوضح في الكونسول
                Console.Error.WriteLine("Error getting Reloadly token: " + json);
                throw new Exception("فشل في الحصول على التوكن: " + json);
            }

            dynamic result = JsonConvert.DeserializeObject(json);
            token = result.access_token;

            _cache.Set("reloadly_token", token, TimeSpan.FromMinutes(55));
            return token;
        }

        public async Task<string> GetGiftCards(int page = 1, int size = 1000)
        {
            string token = await GetAccessToken();

            _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            _http.DefaultRequestHeaders.Accept.Clear();
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/com.reloadly.giftcards-v1+json"));

            // ✅ 5. استخدام رابط الـ API الديناميكي لجلب المنتجات
            var url = $"{_apiUrl}/products?page={page}&size={size}";
            var response = await _http.GetAsync(url);
            var json = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                throw new Exception("فشل في جلب البطاقات: " + json);

            return json;
        }

        public async Task<List<GiftCardDtos>> GetGiftCardList(int maxPages = 20)
        {
            var fullList = new List<GiftCardDtos>();

            for (int page = 1; page <= maxPages; page++)
            {
                var json = await GetGiftCards(page, 1000);
                var root = JsonConvert.DeserializeObject<JObject>(json);
                var content = root["content"];
                if (content != null && content.Any())
                {
                    _logger.LogInformation("--- RAW PRODUCT JSON FROM API: {RawJson} ---", content.First().ToString());


                }
                if (content == null || !content.Any())
                    break;

                foreach (var item in content)
                {
                    fullList.Add(new GiftCardDtos
                    {
                        ProductId = (int?)item["productId"] ?? 0,
                        ProductName = (string?)item["productName"],
                        Brand = (string?)item["brand"]?["brandName"],
                        CountryCode = (string?)item["country"]?["isoName"] ?? "GLOBAL",
                        CountryName = (string?)item["country"]?["name"] ?? null,

                        LogoUrl = item["logoUrls"]?.First?.ToString() ?? "",
                        Category = (string?)item["category"]?["name"],
                        RedeemInstruction = (string?)item["redeemInstruction"]?["concise"],
                        DenominationType = (string?)item["denominationType"],
                        MinSenderDenomination = (decimal?)item["minSenderDenomination"],
                        MaxSenderDenomination = (decimal?)item["maxSenderDenomination"],
                        MinRecipientDenomination = (decimal?)item["minRecipientDenomination"],
                        MaxRecipientDenomination = (decimal?)item["maxRecipientDenomination"],
                        FixedSenderDenominations = item["fixedSenderDenominations"]?.ToObject<List<decimal>>() ?? new(),
                        FixedRecipientDenominations = item["fixedRecipientDenominations"]?.ToObject<List<decimal>>() ?? new(),
                        Source = "Reloadly",
                        DiscountPercentage = (decimal?)item["discountPercentage"],
                        SenderFee = (decimal?)item["senderFee"],
                        SenderFeePercentage = (decimal?)item["senderFeePercentage"],
                        // ... داخل new GiftCardViewModel
                        RecipientCurrencyCode = (string?)item["recipientCurrencyCode"], // <-- ✅ أضف هذا السطر
                        // ...

                    });
                }

                int totalItems = (int?)root["totalElements"] ?? 0;
                if (fullList.Count >= totalItems)
                    break;
            }

            return fullList;
        }

        public async Task<List<string>> GetAllCategories()
        {
            var json = await GetGiftCards();
            var root = JsonConvert.DeserializeObject<JObject>(json);
            var content = root["content"];

            var categories = content
                .Select(c => (string)c["category"]?["name"])
                .Where(name => !string.IsNullOrEmpty(name))
                .Distinct()
                .OrderBy(name => name)
                .ToList();

            return categories;
        }







        // كلاس لتمثيل الرد القادم من Pre-authorize
        public class PreAuthorizationResponse
        {
            public decimal Fee { get; set; }
            public decimal TotalAmount { get; set; }
            // ... يمكنك إضافة أي خصائص أخرى تحتاجها من الرد
        }

        // كلاس لتمثيل الطلب الذي سنرسله
        public class PreAuthorizationRequest
        {
            public int ProductId { get; set; }
            public int Quantity { get; set; } = 1;
            public decimal UnitPrice { get; set; }
            public string SenderName { get; set; } = "SemiColon Store";
            public string CountryCode { get; set; }
            // ... يمكنك إضافة أي خصائص أخرى يطلبها الـ API
        }


        public async Task<PreAuthorizationResponse?> GetFeeForProductAsync(GiftCardsReloadlyApi card)
        {
            // --- ✅ بداية الكود الجديد والأكثر أمانًا ---
            decimal priceToCheck = 0m;

         

            if (card.DenominationType == "RANGE")
            {
                // For range cards, we can test with the minimum value
                priceToCheck = card.MinSenderDenomination ?? 0m;
            }
            else if (card.DenominationType == "FIXED")
            {
                // For fixed cards, let's pick the FIRST actual price from the list
                // This is safer than Min() in a production environment.
                if (card.GiftCardPricesReloadlyApis != null && card.GiftCardPricesReloadlyApis.Any())
                {
                    priceToCheck = card.GiftCardPricesReloadlyApis.FirstOrDefault()?.SenderAmount ?? 0m;
                }
            }
            // --- ✅ END: More Robust Price Selection ---
            // --- نهاية الكود الجديد ---

            if (priceToCheck <= 0)
            {
                _logger.LogWarning("⚠️ Skipping fee check for ProductId {ProductId} because price is zero or could not be determined.", card.Id);
                return null;
            }

            string token = await GetAccessToken();
            _http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

            // ✅ --- الحل: إضافة ترويسة نسخة الـ API المفقودة --- ✅
            _http.DefaultRequestHeaders.Accept.Clear();
            _http.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/com.reloadly.giftcards-v1+json"));


            var requestBody = new PreAuthorizationRequest
            {
                ProductId = card.Id,
                UnitPrice = priceToCheck,
                CountryCode = card.CountryCode
            };

            var jsonPayload = Newtonsoft.Json.JsonConvert.SerializeObject(requestBody);
            var content = new StringContent(jsonPayload, System.Text.Encoding.UTF8, "application/json");

            _logger.LogInformation("➡️ Attempting Pre-Authorize for ProductId: {ProductId}, Payload: {Payload}", card.Id, jsonPayload);

            var response = await _http.PostAsync($"{_apiUrl}/orders/pre-authorize", content);
            var jsonResponse = await response.Content.ReadAsStringAsync();

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("✔️ Pre-Authorize SUCCESS for ProductId: {ProductId}. Response: {JsonResponse}", card.Id, jsonResponse);
                return Newtonsoft.Json.JsonConvert.DeserializeObject<PreAuthorizationResponse>(jsonResponse);
            }
            else
            {
                _logger.LogError("❌ Pre-Authorize FAILED for ProductId: {ProductId}. Status: {StatusCode}. Response: {JsonResponse}", card.Id, response.StatusCode, jsonResponse);
                return null;
            }
        }

    }
}
