using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using System.IO.Compression;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using MyShop.BLL.Mapping;
using MyShop.BLL.Models.Common;
using MyShop.BLL.Services.AttachmentServices;
using MyShop.BLL.Services.CartServices;
using MyShop.BLL.Services.CategoryServices;
using MyShop.BLL.Services.CurrentUserServices;
using MyShop.BLL.Services.FavoriteServices;
using MyShop.BLL.Services.IdentityServices;
using MyShop.BLL.Services.OrderServices;
using MyShop.BLL.Services.PaymentServices;
using MyShop.BLL.Services.ProductServices;
using MyShop.BLL.Services.ReviewServices;
using MyShop.DAL;
using MyShop.DAL.Entities.IdentityEntity;
using MyShop.DAL.Presistence.Data.DbInitializer;
using MyShop.PL.Extensions;
using MyShop.PL.Mapping;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

var publicBaseUrl = builder.Configuration["App:PublicBaseUrl"];
if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing")
    && (!Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var publicUri)
        || publicUri.Scheme != Uri.UriSchemeHttps
        || publicUri.AbsolutePath != "/"
        || !string.IsNullOrEmpty(publicUri.UserInfo)
        || !string.IsNullOrEmpty(publicUri.Query)
        || !string.IsNullOrEmpty(publicUri.Fragment)))
{
    throw new InvalidOperationException("App:PublicBaseUrl must be configured as the public HTTPS origin outside Development and Testing.");
}

// Add services to the container
builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages().AddRazorRuntimeCompilation();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("registration", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromHours(1),
            AutoReplenishment = true,
            QueueLimit = 0
        }));

    options.AddPolicy("otp-send", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 3,
            Window = TimeSpan.FromMinutes(15),
            AutoReplenishment = true,
            QueueLimit = 0
        }));

    options.AddPolicy("otp-verify", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(10),
            AutoReplenishment = true,
            QueueLimit = 0
        }));

    options.AddPolicy("confirmation-resend", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 3,
            Window = TimeSpan.FromMinutes(15),
            AutoReplenishment = true,
            QueueLimit = 0
        }));
});
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(options =>
    options.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(options =>
    options.Level = CompressionLevel.Fastest);
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto;
    options.KnownProxies.Add(IPAddress.Loopback);
    options.KnownProxies.Add(IPAddress.IPv6Loopback);
});

builder.Services.AddPersistenceServices(builder.Configuration);

// Configure AutoMapper
builder.Services.AddAutoMapper(M => M.AddProfile(new MappingProfile()));
builder.Services.AddAutoMapper(cfg => cfg.AddProfile<PresentationProfile>());

// Configure Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromDays(4);
    options.User.RequireUniqueEmail = true;
    options.SignIn.RequireConfirmedEmail = true;
    options.SignIn.RequireConfirmedAccount = true;
})
.AddDefaultTokenProviders()
.AddDefaultUI()
.AddEntityFrameworkStores<ApplicationDbContext>();

// Register application services
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IAttachmentServices, AttachmentService>();
builder.Services.AddScoped<IEmailSender, EmailSender>();
builder.Services.AddScoped<IPasswordResetManager, PasswordResetManager>();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddScoped<IEmailTemplateService, EmailTemplateService>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddScoped<IFavoriteService, FavoriteService>();

// Stripe
builder.Services.Configure<StripeSettings>(
    builder.Configuration.GetSection("Stripe"));

builder.Services.AddScoped<IPaymentGateway, StripePaymentGateway>();
builder.Services.AddScoped<IPaymentService, PaymentService>();

builder.Services.AddHttpContextAccessor();

//Paymob
builder.Services.Configure<PaymobSettings>(
    builder.Configuration.GetSection("Paymob"));

builder.Services.Configure<AnalyticsSettings>(
    builder.Configuration.GetSection("Analytics"));

builder.Services.AddHttpClient<IPaymobPaymentGateway,
    PaymobPaymentGateway>();

// Use an isolated in-memory session cache for integration and local UI checks.
// Production and Development continue to use the configured Redis cache.
if (builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddDistributedMemoryCache();
}
else
{
    var redisConnectionString = builder.Configuration.GetConnectionString("Redis");

    if (string.IsNullOrWhiteSpace(redisConnectionString))
        throw new InvalidOperationException("Redis connection string is missing.");

    var redisUri = new Uri(redisConnectionString);
    var userInfo = redisUri.UserInfo.Split(':', 2);

    var redisOptions = new ConfigurationOptions
    {
        Ssl = true,
        SslHost = redisUri.Host,
        AbortOnConnectFail = false,
        User = userInfo[0],
        Password = Uri.UnescapeDataString(userInfo[1])
    };

    redisOptions.EndPoints.Add(redisUri.Host, 6379);

    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.ConfigurationOptions = redisOptions;
        options.InstanceName = "MyShop:";
    });
}

// Session
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// HybridCache
builder.Services.AddHybridCache(options =>
{
    options.DefaultEntryOptions = new HybridCacheEntryOptions
    {
        Expiration = TimeSpan.FromMinutes(30),
        LocalCacheExpiration = TimeSpan.FromMinutes(5)
    };
});

var app = builder.Build();

if (!app.Environment.IsEnvironment("Testing"))
{
    app.InitializeDatabase();
}

// Configure the HTTP request pipeline
app.UseForwardedHeaders();
app.UseResponseCompression();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        context.Context.Response.Headers.CacheControl = "public,max-age=604800,stale-while-revalidate=86400";
    }
});

app.UseRouting();
app.UseRateLimiter();

app.UseSession();

app.UseAuthentication();
app.UseAuthorization();
app.UseStatusCodePagesWithReExecute("/Home/ErrorStatus", "?statusCode={0}");

app.MapRazorPages();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Register}/{id?}");

app.Run();

public partial class Program { }
