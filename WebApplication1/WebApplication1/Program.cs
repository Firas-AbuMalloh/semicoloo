using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.CookiePolicy;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SemiColon.Models;
using SemiColon.Service;
using SemiColon.ServicesApi;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<MyDbContext>(options =>
  
//options.UseSqlServer(builder.Configuration.GetConnectionString("MyConnectionString"))


      options.UseSqlServer(builder.Configuration.GetConnectionString("MyConnectionString"))
           .LogTo(Console.WriteLine, LogLevel.Information) // <-- ✅ أضف هذا السطر
           .EnableSensitiveDataLogging()

    );


builder.Services.AddMemoryCache();
builder.Services.AddScoped<ReloadlySyncService>();
builder.Services.AddScoped<ReloadlyAuthService>();
builder.Services.AddScoped<CategoryCacheService>();
builder.Services.AddScoped<TotalCountCacheService>();
builder.Services.AddHostedService<GiftCardSyncBackgroundService>();
builder.Services.AddSingleton<GiftCardCacheService>();
builder.Services.AddScoped<BrandAndCountryCacheService>();

builder.Services.AddScoped<PricingService>();


// في Program.cs
builder.Services.AddSingleton<GiftCardCacheService>(); // تأكد من أن خدمة الكاش مسجلة كـ Singleton
builder.Services.AddHostedService<CacheWarmerService>(); // ✅ أضف هذا السطر لتشغيل الخدمة





// إعدادات الكوكي العامة (تطبق على جميع الكوكيز)
builder.Services.Configure<CookiePolicyOptions>(options =>
{
    options.CheckConsentNeeded = context => false;
    options.MinimumSameSitePolicy = SameSiteMode.Lax;
    options.HttpOnly = HttpOnlyPolicy.Always;
    options.Secure = CookieSecurePolicy.Always; // استخدم SameAsRequest أثناء التطوير
});

// إعدادات المصادقة بالكوكيز
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/User/signIn";
        options.AccessDeniedPath = "/Home/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.IsEssential = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        //options.Cookie.Name = "Auth.Cookie";
    }); ;
// إعدادات الجلسة (كما هي لديك)
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromDays(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    //options.Cookie.Name = "Session.Cookie";
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
});



var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.UseSession();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");


//using (var scope = app.Services.CreateScope())
//{
//    try
//    {
//        var syncService = scope.ServiceProvider.GetRequiredService<ReloadlySyncService>();
//        await syncService.SyncGiftCardsFromApiAsync(); // ✅ مزامنة البيانات من Reloadly
//    }
//    catch (Exception ex)
//    {
//        Console.WriteLine("⚠️ فشل أثناء مزامنة البطاقات مع Reloadly:");
//        Console.WriteLine(ex.Message);
//    }
//}

app.Run();
