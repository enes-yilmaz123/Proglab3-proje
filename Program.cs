using Microsoft.EntityFrameworkCore; // ef core kütüphanesini ekler
using StajYonetimSistemi.Data; // data base ile bağlantıyı sağlıyan köprüyü kullanmamızı sağlar
using StajYonetimSistemi.Services; // PasswordService i kaydetmek için
using StajYonetimSistemi.Models;

using Microsoft.AspNetCore.Authentication.Cookies;
//bir kullanıcının giriş bilgilerini karşılaşitırdıktan sonra eğerki doğru ise sunucu tarafından bir cookie göndeririz
//içinde eposta gibi bilgiler bulunur sunucu her istekde cookie ye bakar kullanıcıdan sürekli giriş verisi istemez çıkış yapana kadar saklanır


var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();


//ne zamana data base ye birşey kaydedilecek olursa bizim yazdığımız ayarları uygulamasını sağlıyan kod 
//projeyi çalıştırdığımda ana klasörün içine staj.db adında bir dosya oluştur ve bütün tabloları o dosyanın içine yaz demek oluyor
builder.Services.AddDbContext<StajDbContext>(options => options.UseSqlite("Data Source=staj.db"));
//                                                  sql lite kullanacağımızı bildiriyoruz

// AuthController şifre hashlemek için PasswordService ister, kayıtlı değilse sayfa açılmaz
builder.Services.AddScoped<PasswordService>();

//eğer vir sınıf v erisetiaktarici isterse bir tane oluşturur  verir
builder.Services.AddScoped<VeriSetiAktarici>();

// Ek-17 Excel listesini üreten servis controller isterse bir tane oluşturup verir
builder.Services.AddScoped<Ek17Uretici>();

// Ek-17 üretirken kayıtlı Ek-16 dosyasından staj bilgilerini yeniden okuyan servis
builder.Services.AddScoped<BelgeBilgiOkuyucu>();

// staj gün sayısını resmi tatilleri çıkararak hesaplayan servis
builder.Services.AddScoped<StajGunHesaplayici>();

// belgeyi okuyup kuralları çalıştıran servis hem site hem API kullanır
builder.Services.AddScoped<BelgeAnalizServisi>();

// Google Form'a bilgi gönderen servis, internete istek atabilmesi için HttpClient ile kaydedilir
builder.Services.AddHttpClient<GoogleFormGonderici>();



// admin sayfası yada öğrencilerin evrak yükleme sayfası gibi korumalı sayfalara girince buraya yönlendirilir
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.LoginPath = "/Auth/Login";              // giriş yapmamışsa
    options.AccessDeniedPath = "/Auth/AccessDenied"; // giriş yapmış ama rolü uygun değilse
    // /api ile başlayan isteklerde giriş sayfasına yönlendirmek yerine 401 ya da 403 döndürüyoruz
    options.Events.OnRedirectToLogin = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api")) { ctx.Response.StatusCode = 401; return Task.CompletedTask; }
        ctx.Response.Redirect(ctx.RedirectUri); return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api")) { ctx.Response.StatusCode = 403; return Task.CompletedTask; }
        ctx.Response.Redirect(ctx.RedirectUri); return Task.CompletedTask;
    };
});


var app = builder.Build();

using (var scope = app.Services.CreateScope())// kod ilk çalıştığında herhangi bir scope olmadığı için elle bir scope açıyoruz
{
    var db = scope.ServiceProvider.GetRequiredService<StajDbContext>();
    db.Database.Migrate(); // eksik tabloları kendisi oluşturur, dotnet ef database update gerekmez

    // admin hesabı otomatik oluşturulmuyor, güvenlik için veri tabanına elle ekleniyor (şifre kodda ya da ayar dosyasında durmasın diye)
}// geçici bir kod bloğu olucak büyük ihtimalle 

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();


app.UseAuthentication(); //cookie yi inceler ve bu kim olduğuna göre yetkisi olup olmadığına karar verir
app.UseAuthorization(); // bu fonksiyon kim oluğunu öğrenir

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();