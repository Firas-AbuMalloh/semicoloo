using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;


namespace SemiColon.ServicesApi
{
    [AttributeUsage(AttributeTargets.Method)]
    public class RateLimitAttribute : ActionFilterAttribute
    {
        public int Limit { get; set; } = 10;
        public int Seconds { get; set; } = 10;

        public override void OnActionExecuting(ActionExecutingContext context)
        {
            var ip = context.HttpContext.Connection.RemoteIpAddress?.ToString();
            var memoryCache = context.HttpContext.RequestServices.GetService<IMemoryCache>();

            var requestCountKey = $"RateLimit_Requests_{ip}";
            var blockedKey = $"RateLimit_Blocked_{ip}";

            // 🚫 إذا الـ IP محظور حاليًا
            if (memoryCache.TryGetValue(blockedKey, out _))
            {
                context.Result = new PartialViewResult
                {
                    ViewName = "_RateLimitedPartial"
                };


                return;
            }

            // ✅ عدّاد عدد الطلبات خلال المدة
            int count = memoryCache.Get<int?>(requestCountKey) ?? 0;
            count++;

            if (count >= Limit)
            {
                // ❌ تخطّى الحد → احظره
                memoryCache.Set(blockedKey, true, TimeSpan.FromSeconds(30)); // ⏱️ حظر 30 ثانية
                memoryCache.Remove(requestCountKey); // reset العدّاد

                context.Result = new PartialViewResult
                {
                    ViewName = "_RateLimitedPartial"
                };

                return;
            }
            else
            {
                // ✅ حدّث العدّاد
                memoryCache.Set(requestCountKey, count, TimeSpan.FromSeconds(Seconds));
            }

            base.OnActionExecuting(context);
        }
    }
}
