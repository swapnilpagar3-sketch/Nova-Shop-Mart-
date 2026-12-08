using EcommercePlatform.Data;
using EcommercePlatform.Services.CartService;
using EcommercePlatform.Services.DiscountService;
using EcommercePlatform.Services.EventBus;
using EcommercePlatform.Services.InventoryService;
using EcommercePlatform.Services.NotificationService;
using EcommercePlatform.Services.OrderService;
using EcommercePlatform.Services.PaymentService;
using EcommercePlatform.Services.ProductService;
using EcommercePlatform.Services.ReviewService;
using EcommercePlatform.Services.SagaOrchestrator;
using EcommercePlatform.Services.ShippingService;
using EcommercePlatform.Services.UserService;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Add MVC Controllers & Views
builder.Services.AddControllersWithViews();

// 2. Database Configuration (Reads DatabaseProvider & SqlServerConnection from appsettings.json)
var dbProvider = builder.Configuration.GetValue<string>("DatabaseProvider") ?? "Sqlite";
var connectionString = dbProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase)
    ? (builder.Configuration.GetConnectionString("SqlServerConnection")
       ?? "Data Source=TRANPLLAP003701\\SQLEXPRESS;Initial Catalog=EcommercePlatformDb;Integrated Security=True;Trust Server Certificate=True")
    : (builder.Configuration.GetConnectionString("DefaultConnection")
       ?? "Data Source=EcommercePlatform.db");

builder.Services.AddDbContext<EcommerceDbContext>(options =>
{
    if (dbProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
    {
        options.UseSqlServer(connectionString);
    }
    else
    {
        options.UseSqlite(connectionString);
    }
});

// 3. Distributed Cache & Session Management
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.Name = ".NovaMart.Session";
});

// 4. Cookie Authentication
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/Login";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
        options.Cookie.Name = ".NovaMart.Auth";
    });

builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();

// 5. Register Microservices & Event Bus
builder.Services.AddSingleton<IEventBus, InMemoryEventBus>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IDiscountService, DiscountService>();
builder.Services.AddScoped<IShippingService, ShippingService>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IOrderSagaCoordinator, OrderSagaCoordinator>();

var app = builder.Build();

// 6. Initialize & Seed Database
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<EcommerceDbContext>();
    await DbInitializer.InitializeAsync(context);
}

// 7. HTTP Request Pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();