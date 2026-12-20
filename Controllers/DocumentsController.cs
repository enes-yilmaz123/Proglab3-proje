using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StajYonetimSistemi.Data;
using StajYonetimSistemi.Models;
using StajYonetimSistemi.Services;
using StajYonetimSistemi.Validation;
using System.Globalization; // tr-TR için 
using StajYonetimSistemi.ViewModels;

namespace StajYonetimSistemi.Controllers
{
    // öğrencinin Ek-16 belgesini yüklediği sayfaları yöneten controller
    [Authorize(Roles = "ROLE_STUDENT")]
    // eğer sadece öğrenci ise girebilir
    public class DocumentsController : Controller
    {
        private readonly StajDbContext veritabani; // veri tabanına erişiip satır eklemek için

        private readonly DosyaKaydedici kaydedici;  // dosyayı diske kaydetmek icin

        private readonly string uploadsKlasoru; // yüklenen dosyaların durduğu klasör okuyup kontrol etmek icin

        private readonly DosyaFormatDogrulayici formatKurali = new DosyaFormatDogrulayici(); // dosya uzantısını kontrol eden kural

        private readonly BelgeAnalizServisi analizServisi; // belgeyi okuyup kuralları çalıştıran servis program.cs ten gelir

        public DocumentsController(StajDbContext context, IWebHostEnvironment ortam, BelgeAnalizServisi analizServisi) // normalde new ile sınıfı biz oluştururken burada asp.net kendisi oluştruyor
        // asp.net parantez içindekileri bize hazır olarak verir StajDbContext context veri tabanı bağlantısı IWebHostEnvironment ortam ise projenin bilgisini verir
        {
            veritabani = context;
            this.analizServisi = analizServisi;
            uploadsKlasoru = Path.Combine(ortam.ContentRootPath, "uploads"); // uploads klasörünün tam yolu
            kaydedici = new DosyaKaydedici(uploadsKlasoru); // kaydediciye de aynı yolu veriyoruz
        }
        [HttpGet]
// öğrencinin yüklediği belgeleri, durumları ve raporlarıyla listeler
        public IActionResult Index()
        {
            string email = User.Identity?.Name ?? "";
            var ogrenci = veritabani.Students.FirstOrDefault(s => s.Email == email);
            if (ogrenci == null)
            {
                return RedirectToAction("Upload"); // öğrenci kaydı yoksa listeleyecek bir şey yok
            }

            // sadece bu öğrencinin belgeleri, en yeni en üstte
            var belgeler = veritabani.Documents
                .Where(d => d.StudentId == ogrenci.id)
                .OrderByDescending(d => d.UploadDate)
                .Select(d => new BelgeSatiriViewModel
                {
                    Id = d.id,
                    DosyaAdi = d.OriginalFileName,
                    YuklemeTarihi = d.UploadDate,
                    Durum = d.Status,
                    Rapor = d.Rapor
                })
                .ToList();

            return View(new BelgelerimViewModel { Belgeler = belgeler });
        }

        [HttpPost]
        // öğrencinin kendi belgesini silmesini sağlar, tamamlanmış belgeyi silemez
        public IActionResult Sil(int id)
        {
            // giriş yapan kullanıcının e-postasını al, yoksa boş yazı olsun
            string email = User.Identity?.Name ?? "";

            // e-postaya göre öğrenciyi bul
            var ogrenci = veritabani.Students.FirstOrDefault(s => s.Email == email);
            if (ogrenci == null)
            {
                return RedirectToAction("Upload"); // öğrenci kaydı yoksa silecek belge de yok
            }

            // belge hem bu id'ye hem bu öğrenciye ait olmalı, başkasının belgesini silemesin
            var belge = veritabani.Documents
                .FirstOrDefault(d => d.id == id && d.StudentId == ogrenci.id);

            // böyle bir belge yoksa mesaj verip listeye dön
            if (belge == null)
            {
                TempData["Mesaj"] = "Belge bulunamadı.";
                return RedirectToAction("Index");
            }

            // Tamamlandı kilidi: öğrenci tamamlanmış belgeyi silemez, sadece admin silebilir
            if (belge.Status == DocumentStatus.Tamamlandi)
            {
                TempData["Mesaj"] = "Tamamlanmış belge silinemez.";
                return RedirectToAction("Index");
            }

            // StoredPath sadece dosya adını tutuyor, o yüzden uploads klasörüyle birleştirip tam yolu buluyoruz
            string tamYol = Path.Combine(uploadsKlasoru, belge.StoredPath);

            // önce diskteki dosyayı sil (dosya yoksa hata vermesin diye önce kontrol ediyoruz)
            if (System.IO.File.Exists(tamYol))
            {
                System.IO.File.Delete(tamYol);
            }

            // sonra veritabanındaki kaydı sil ve değişikliği kaydet
            veritabani.Documents.Remove(belge);
            veritabani.SaveChanges();

            // silindi mesajını bırakıp listeye geri dön (yenileyince tekrar silmesin diye redirect)
            TempData["Mesaj"] = "Belge silindi.";
            return RedirectToAction("Index");
        }

        [HttpGet]
        // Yükleme sayfasını gösterir
        public IActionResult Upload()
        {
            return View();
        }

        [HttpPost]
        // Yükle butonuna basılınca çalışır.
        public IActionResult Upload(IFormFile? dosya, string? baslangic, string? bitis, string[]? gunler, string? muhendisSayisi, string? muhendisBolumu)
        {
            if (dosya == null || dosya.Length == 0) // dosya seçilmemişse ya da boşsa uyarır
            {
                ModelState.AddModelError("", "Lütfen bir dosya seçin");
                return View();
            }
            var sonuc = formatKurali.Dogrula(dosya.FileName); // uzantı kuralına bak geçersizse kullanıcıya mesajı göster
            if (!sonuc.Gecerli)
            {
                ModelState.AddModelError("", sonuc.Mesaj);
                return View();
            }

            // formdaki staj tarihleri html date kutusundan yyyy-MM-dd biçiminde gelir
            bool formBaslangicOk = DateTime.TryParseExact(baslangic ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime formBaslangic);
            bool formBitisOk = DateTime.TryParseExact(bitis ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime formBitis);
            if (!formBaslangicOk || !formBitisOk)
            {
                ModelState.AddModelError("", "Lütfen staj başlangıç ve bitiş tarihini seçin");
                return View();
            }
            if (formBitis < formBaslangic)
            {
                ModelState.AddModelError("", "Staj bitiş tarihi başlangıç tarihinden önce olamaz");
                return View();
            }

            // haftalık günler Monday Tuesday gibi yazı olarak gelir DayOfWeek e çeviriyoruz
            var secilenGunler = new List<DayOfWeek>();
            foreach (string g in gunler ?? Array.Empty<string>())
            {
                if (Enum.TryParse(g, out DayOfWeek gun)) // tanımsız bir yazı gelirse atlıyoruz
                {
                    secilenGunler.Add(gun);
                }
            }
            if (secilenGunler.Count == 0)
            {
                ModelState.AddModelError("", "Lütfen staj yapacağınız en az bir haftalık gün seçin");
                return View();
            }

            string email = User.Identity?.Name ?? "";
            var ogrenci = veritabani.Students.FirstOrDefault(s => s.Email == email); // giriş yapan öğrenciyi e postasından bulur
            if (ogrenci == null)
            {
                ModelState.AddModelError("", "Öğrenci kaydı bulunamadı, lütfen çıkış yapıp yeniden giriş yap"); // eger bulursa öğrenciyi bulamazsa null döner
                return View();
            }

            string kaydedilenAd = kaydedici.Kaydet(dosya); // guild ile verilen yeni adı kaydeder

            var belge = new Document // burda mesaj satırı hazırlanır eklenir ve kaydedilir
            {
                StudentId = ogrenci.id,
                UploadDate = DateTime.Now,
                OriginalFileName = Path.GetFileName(dosya.FileName),
                StoredPath = kaydedilenAd
            };
            veritabani.Documents.Add(belge);

            // belgeyi okuyup bütün kuralları çalıştırmayı servis yapıyor API de aynı servisi kullanıyor
            var analiz = analizServisi.Analiz(Path.Combine(uploadsKlasoru, kaydedilenAd), new AnalizGirdisi
            {
                Ogrenci = ogrenci,
                Baslangic = formBaslangic,
                Bitis = formBitis,
                Gunler = secilenGunler,
                MuhendisSayisi = muhendisSayisi,
                MuhendisBolumu = muhendisBolumu
            });
            var rapor = analiz.Rapor;
            belge.Status = analiz.Durum;
            // rapor satırlarını alt alta tek yazı yapıp belgenin Rapor alanına kaydediyoruz
            belge.Rapor = string.Join("\n", rapor);
            veritabani.SaveChanges(); // belgeyi durumuyla birlikte kaydediyoruz

            // mesajı ve raporu TempData ile bir sonraki isteğe taşıyoruz 
            TempData["Mesaj"] = "Belge yüklendi";
            TempData["Rapor"] = rapor.ToArray();

            // sayfayı yeniden yönlendiriyoruz böylece F5'e basınca belge ikinci kez yüklenmez
            return RedirectToAction("Upload");
        }
    }
}