using LMKit;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using WebApplication1.Service;
using WebApplication1.Services;

var builder = WebApplication.CreateBuilder(args);

// ------------------------
// Logging
// ------------------------
builder.Logging.AddConsole();
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();

// ------------------------
// DbContext SQL Server
// ------------------------
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ------------------------
// Services HTTP pour AI
// ------------------------
builder.Services.AddHttpClient<GoogleAIService>();
builder.Services.AddHttpClient<RagGoogleAIService>();

// ------------------------
// Redis
// ------------------------
builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
{
    var configuration = ConfigurationOptions.Parse(
        builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379,abortConnect=false");
    configuration.AbortOnConnectFail = false;
    configuration.ConnectTimeout = 5000;
    configuration.ReconnectRetryPolicy = new ExponentialRetry(1000);

    return ConnectionMultiplexer.Connect(configuration);
});

// ------------------------
// Services vectoriels
// ------------------------
builder.Services.AddSingleton<VectorStoreService>();
builder.Services.AddSingleton<EmbeddingService>();
builder.Services.AddScoped<ProductVectorStoreService>();
builder.Services.AddScoped<RagGoogleAIService>();
builder.Logging.AddConsole();

// ------------------------
// Services applicatifs
// ------------------------
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ICartService, CartService>();

// ------------------------
// Redis Initializer pour préremplir au démarrage
// ------------------------
builder.Services.AddScoped<RedisInitializer>();

// ------------------------
// Sessions
// ------------------------
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.Name = ".AspNetCore.Session";
});

// ------------------------
// Antiforgery (désactivé pour pages POST)
// ------------------------
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
    options.Cookie.Name = ".AspNetCore.Antiforgery";
});

// ------------------------
// Razor Pages
// ------------------------
builder.Services.AddRazorPages();

var app = builder.Build();

// ------------------------
// Middleware
// ------------------------
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();
app.UseSession();

app.MapRazorPages();

// ------------------------
// Initialiser Redis au démarrage
// ------------------------
using (var scope = app.Services.CreateScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<RedisInitializer>();
    await initializer.InitializeAsync();  // <-- ici tous les produits sont envoyés dans Redis
}

app.Run();
