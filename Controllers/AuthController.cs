using Microsoft.AspNetCore.Mvc; // controller çalışması için 
using StajYonetimSistemi.Data;  //context oluşturmak için ef core
using StajYonetimSistemi.Services;     // hashlemek için 
using StajYonetimSistemi.ViewModels;  
using StajYonetimSistemi.Models;
using Microsoft.AspNetCore.Authorization;// yetkilendirme ile alakalı
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

//bu sayfa kullanıcının girdiği bilgileri data basedekilerle karşılaştırıcak olan controller için 

namespace StajYonetimSistemi.Controllers
{
    public class AuthController : Controller
    {
        private const int EnFazlaDeneme = 5; // üst üste bu kadar yanlış şifreden sonra hesap kilitlenir

        private readonly StajDbContext _context; // bu mesajın nerede aranacağını taşıyan değişken sadece oluşturulurken yazılıyor 
        private readonly PasswordService _passwordService; // bu da karşılaştırılak olan şifrenin taşındığı değişken 

        // EF core programcs deki ayarlarımıza göre otomatik olarak doldurur bu bilgileri 
        public AuthController(StajDbContext context, PasswordService passwordService)
        {
            _context = context;
            _passwordService = passwordService;
        }

        
        [HttpGet] // tarayıcının sunucudan bilgi isterse verir fakat bilgi gönderirse lamaz
        public IActionResult Login()
        {
            return View(new LoginViewModel());
        }// boş bir giriş sayfası fırlatır


        [HttpPost] // form gönderilince çalışıcak metod
        public async Task<IActionResult> Login(LoginViewModel formInfo)// burayı form verilerini ASP.net core dolduruyor ve değişkenin içine atıyor bizde onları erkana veriyorz
        {            
            //cookie kullanabilmek için fonksiyonumuzu async olarak değiştiriyoruz çünkü kütüphaneden gelen bir zorunluluk bize bitmemiş bir iş döndürüyor

            // kullanıcı formu eksik yada hatalı doldurursa tekrar göndericke fonksiyon 
            // ModelState formdan alan bilgileri doğrulama durumu oluyor Isvalid de aralarından biri false ise false döndürüyor 
            // hata mesajınıda ModelState ye atar 
            if (!ModelState.IsValid)
            {
                return View(formInfo);// kullanıcıya aynı sayfayı kendi yazdığı verilerle tekrar gösterir form info zaten loginviewmodel olduğu için
            }

            formInfo.Email = formInfo.Email.Trim().ToLowerInvariant(); // e-postayı küçük harfe çeviriyoruz, büyük küçük harf farkı giriş yapmayı engellemesin

            // data base de user tablosundaki e maili eşleşen ilk maili bulur yoksa null döner
            var user = _context.Users.FirstOrDefault(u => u.Email == formInfo.Email);

            // kullanıcı yoksa
            if (user == null)
            {
                _context.LoginLogs.Add(new LoginLog { Email = formInfo.Email, IsSuccess = false }); // yanlış giriş denemmesi logu kaydedioyoruz
                _context.SaveChanges(); // veri tabanını günceller bu olmazsa kaydetmez 

                ModelState.AddModelError("", "E-posta veya şifre hatalı"); // hata fırlat
                return View(formInfo);// tekar hatalı şifre ve e posta ile tekrar formu gönderiyoruz
            }
            if (user.IsLocked) //kullanıcı  kilitliyse
            {
                _context.LoginLogs.Add(new LoginLog { Email = formInfo.Email , IsSuccess = false}); //log oluşturur
                _context.SaveChanges();

                ModelState.AddModelError("", "Hesabınız kilitlendi yönetici ile iletişime geçin!!"); //error mesajı fırlatır
                return View(formInfo);
            }
            bool sifreDogruMu = _passwordService.Verify(user.Password , formInfo.Password);
            if (!sifreDogruMu)
            {
                user.FailAttempts ++; //deneme başarısız olursa sayacı arttır 5 e ulaşırsa da kilitle 
                if(user.FailAttempts >= EnFazlaDeneme)
                {
                    user.IsLocked = true;
                }
                _context.LoginLogs.Add(new LoginLog {Email = formInfo.Email , IsSuccess = false}); // log oluşturur
                _context.SaveChanges();

                if (user.IsLocked) // bu son hatalı denemeydi, hesap şimdi kilitlendi
                {
                    ModelState.AddModelError("", "E-posta veya şifre hatalı"); // hata fırlat
                    ModelState.AddModelError("", "Hesabınız 5 hatalı denemeden sonra kilitlendi, yönetici ile iletişime geçin"); // ikinci satır
                }
                else
                {
                    int kalan = EnFazlaDeneme - user.FailAttempts; // kilitlenmeden önce kaç deneme hakkı kaldı
                    ModelState.AddModelError("", "E-posta veya şifre hatalı"); // hata fırlat
                    ModelState.AddModelError("", $"Kalan deneme hakkı: {kalan}"); // ikinci satır, kutuda altta görünür
                    ModelState.AddModelError("", $"{EnFazlaDeneme} hatalı denemede hesap kilitlenir."); // üçüncü satır
                }
                return View(formInfo);// tekar hatalı şifre ve e posta ile tekrar formu gönderiyoruz
            }

            // buradan sonra sadece başarılı olduğu durum kalıyor 
            user.FailAttempts = 0;
            _context.LoginLogs.Add(new LoginLog { Email = formInfo.Email , IsSuccess = true});
            _context.SaveChanges();

            string rol; // rol için değişken oluşturuyoruz ki cookie ye atabilelim
            if(user is Admin)
                {rol = "ROLE_ADMIN";}
            else 
                {rol = "ROLE_STUDENT";}


            var claims = new List<Claim>   // cookie ye yazılacak bilgileri atıyoruz
            {
                new Claim(ClaimTypes.Name, user.Email),
                new Claim(ClaimTypes.Role, rol)
            };

            var kimlik = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            //yukarıdaki kimlik bilgilerini tek bir nesneye atar

            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(kimlik));
            //cookie yi oluşturuyoruz async kullanmamızın sebebi burada await kullanmak zorunda olduğumuz için işlemi bitirmeden devam edilebilmesini sağlıyor
            //bu satır çalışınca tarayıcıya bir cookie gider ve her istekte tekrar tekerar o gönderilir

            if (user is Admin) //giriş yapan admin hesabı ise driekt olarak admin sayfasına atar
            {
                return RedirectToAction("Index", "Admin");
            }
            return RedirectToAction("Index", "Home");
        }


        [Authorize]//giriş yapmamış kullanıcıların logout metodunu çalıştırmaması lazım
        [HttpPost]// çıkış yapılınca cookie yi göndermeyi bırakır
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme); // az önce kullandığımız fonksiyonun out versiyonu
            return RedirectToAction("Login"); // tekrardan giriş sayfasına yönlendiriyoruz
        }
        public IActionResult AccessDenied() // erişim reddedildi sayfası
        {
            Response.StatusCode = 403; // tarayıcıya ve testlere 403 döndüğünü bildirir
            return View(); 
        }

        [HttpGet] // kayıt ekranını fırlatan fonksiyon 
        public IActionResult Register()
        {
            return View(new RegisterViewModel());
        }

        [HttpPost] // ekranında bilgileri alan fonksiyon
        public async Task<IActionResult> Register(RegisterViewModel formInfo)
        {
            if (!ModelState.IsValid) //boşsa formu  tekrar gönder
            {
                return View(formInfo);
            }

            formInfo.Email = formInfo.Email.Trim().ToLowerInvariant(); // kayıtta da küçük harfe çeviriyoruz, veri tabanında hep aynı biçimde dursun

            // admin veri seti yüklediyse öğrenci satırı tabloda zaten var ama şifresi boş
            // eposta ve öğrenci numarası formdakiyle aynı olan şifresi boş satırı arıyoruz
            var veriSetiOgrencisi = _context.Students.FirstOrDefault(s =>
                s.Email == formInfo.Email &&
                s.StudentNumber == formInfo.StudentNumber &&
                s.Password == "");

            Student student; // iki yoldan da dolacak aşağıda cookie için kullanıyoruz

            if (veriSetiOgrencisi != null)
            {
                // satır var yeni satır eklemiyoruz sadece şifresini yazıyoruz
                veriSetiOgrencisi.Password = _passwordService.Hash(formInfo.Password);
                student = veriSetiOgrencisi;
            }
            else
            {
                // veri setinde yok ya da bilgiler uyuşmuyor aynı eposta ile kayıt var mı
                if (_context.Users.Any(u => u.Email == formInfo.Email))
                {
                    ModelState.AddModelError("", "Bu e-posta ile zaten bir hesap var");
                    return View(formInfo);
                }

                student = new Student //sıfırdan kayıt olma
                {
                    FirstName = formInfo.FirstName,
                    LastName = formInfo.LastName,
                    StudentNumber = formInfo.StudentNumber,
                    Email = formInfo.Email,
                    Password = _passwordService.Hash(formInfo.Password) // şifreyi direkt yüklemek yerine hashleyip gönderiyoruz
                };

                _context.Students.Add(student);
            }

            _context.SaveChanges(); // yeni öğrenciyi ekler ya da var olan satırın şifresini günceller
        
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, student.Email),
                new Claim(ClaimTypes.Role, "ROLE_STUDENT")
            };

            var kimlik = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(kimlik));

            // burada register yapınca direkt olarak giriş yapılmış olunması için cookie oluştuyoruz

            return RedirectToAction("Index", "Home");
        }
        
        // sistemde hiç admin yokken ilk admin hesabını oluşturma sayfası
        [HttpGet]
        public IActionResult AdminKurulum()
        {
            if (_context.Admins.Any())
            {
                return NotFound(); // admin varsa bu sayfa kapalı
            }
            return View(new AdminKurulumViewModel());
        }

        [HttpPost]
        public IActionResult AdminKurulum(AdminKurulumViewModel formInfo)
        {
            if (_context.Admins.Any())
            {
                return NotFound(); // formu elle gönderenlere de kapalı
            }

            if (!ModelState.IsValid)
            {
                return View(formInfo);
            }

            string email = formInfo.Email.Trim().ToLowerInvariant(); // e-postayı küçük harfe çevir
            if (_context.Users.Any(u => u.Email == email))
            {
                ModelState.AddModelError("", "Bu e-posta ile zaten bir hesap var");
                return View(formInfo);
            }

            _context.Admins.Add(new Admin { Email = email, Password = _passwordService.Hash(formInfo.Password) });
            _context.SaveChanges();

            return RedirectToAction("Login"); // admin oluştu giriş sayfasına git
        }
    }
}