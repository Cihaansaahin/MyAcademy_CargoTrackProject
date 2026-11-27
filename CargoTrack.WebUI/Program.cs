using CargoTrack.Business.Extensions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.WebUI.Middlewares;
using CargoTrack.WebUI.Services;

var builder = WebApplication.CreateBuilder(args);


// Add services to the container.
builder.Services.AddControllersWithViews();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("DefaultConnection bulunamadı.");

builder.Services.AddBusinessLayer(connectionString);

//  Business sözleşmeyi yazdı, uygulama WebUI'da
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

// Login cookie ayarları: yollar WebUI'ın bilgisi olduğu için burada
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";              // 401 → buraya
    options.AccessDeniedPath = "/Account/AccessDenied"; // 403 → buraya
    options.LogoutPath = "/Account/Logout";

    options.Cookie.Name = "CargoTrack.Auth";
    options.Cookie.HttpOnly = true;                          // JavaScript okuyamaz
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always; // sadece HTTPS
    options.Cookie.SameSite = SameSiteMode.Lax;

    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

var app = builder.Build();

await app.Services.InitializeBusinessLayerAsync(
    includeDemoData: app.Environment.IsDevelopment());

// Configure the HTTP request pipeline.
// En dışta: sonraki her middleware'in ve controller'ın hatasını yakalar.
// UseRouting'den ÖNCE olmalı ki hata sayfasına yeniden yönlendirince routing tekrar çalışsın.
app.UseMiddleware<GlobalExceptionMiddleware>();

if (!app.Environment.IsDevelopment())
{
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

// Önce kimsin (cookie'yi oku), sonra ne yapabilirsin (rol kontrolü) — sıra önemli
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

// Area rotası default'tan ÖNCE: /Admin/Dashboard gibi adresler önce burada eşleşsin
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
