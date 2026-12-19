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

        private readonly Ek16Ayiklayici ayiklayici = new Ek16Ayiklayici(); // okunan sözlüğü düzenli bilgiye çevirir

        private readonly BilgiKarsilastirici karsilastirici = new BilgiKarsilastirici(); // belgedeki bilgiyle kayıtlı bilgiyi karşılaştırır

        private readonly StajGunHesaplayici gunHesaplayici; // seçilen günlerden resmi tatilleri çıkarıp staj gününü sayar program.cs ten gelir

        public DocumentsController(StajDbContext context, IWebHostEnvironment ortam, StajGunHesaplayici gunHesaplayici) // normalde new ile sınıfı biz oluştururken burada asp.net kendisi oluştruyor
        // asp.net parantez içindekileri bize hazır olarak verir StajDbContext context veri tabanı bağlantısı IWebHostEnvironment ortam ise projenin bilgisini verir
        {
            veritabani = context;
            this.gunHesaplayici = gunHesaplayici;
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

            string uzanti = Path.GetExtension(kaydedilenAd).ToLowerInvariant(); // kaydedilen belge docx ise okuyup kurallara veriyoruz
            var rapor = new List<string>(); // ekranda göstereceğimiz satırlar

            bool okundu = false; // belge başarıyla okunabildi mi
            bool hataVar = false; // kontrollerden en az biri hata verdi mi
            bool ocrKullanildi = false; // belge resimden OCR ile mi okundu OCR hata yapabilir

            if (uzanti == ".docx" || uzanti == ".pdf" || uzanti == ".jpg" || uzanti == ".jpeg" || uzanti == ".png")
            {
                try
                {
                    string dosyaYolu = Path.Combine(uploadsKlasoru, kaydedilenAd);
                    // türü BelgeOkuyucu ama içinde dosyaya göre Docx Pdf ya da Ocr okuyucu var çok biçimlilik sağlıyor
                    BelgeOkuyucu okuyucu = uzanti == ".docx" ? new DocxOkuyucu() : (uzanti == ".pdf" ? new PdfOkuyucu() : new OcrOkuyucu());
                    ocrKullanildi = okuyucu is OcrOkuyucu;
                    Dictionary<string, string> alanlar;
                    try
                    {
                        alanlar = okuyucu.Oku(dosyaYolu);
                    }
                    catch (InvalidOperationException) when (uzanti == ".pdf")
                    {
                        // pdf in içinde yazı yoksa taranmış resim olabilir OCR ile deniyoruz
                        okuyucu = new OcrOkuyucu();
                        ocrKullanildi = true;
                        alanlar = okuyucu.Oku(dosyaYolu);
                    }
                    var bilgi = ayiklayici.Ayikla(alanlar);

                    string uyruk = bilgi.Uyruk.Replace(".", "").Trim().ToUpper(new CultureInfo("tr-TR")); // uyruğu karşılaştırmaya için noktaları at boşlukları sil büyük harfe çevir 

                    if (uyruk == "")
                    {
                        rapor.Add("Kimlik: uyruk belgeden okunamadı, kontrol yapılamadı"); // uyruğu okuyamadıysak hangi kuralın çalışacağını bilemeyiz
                        hataVar = true;
                    }
                    else
                    {
                        Kural kimlikKurali;
                        if (uyruk == "TC" || uyruk == "TÜRKİYE")
                        {
                            kimlikKurali = new TcKimlikDogrulayici();
                        }
                        else
                        {
                            kimlikKurali = new YabanciKimlikDogrulayici(); // ülke adı yazan herkes yabancı sayılır
                        }

                        var kimlikSonuc = kimlikKurali.Dogrula(bilgi.TcNo);
                        rapor.Add("Kimlik: " + (kimlikSonuc.Gecerli ? "geçerli" : kimlikSonuc.Mesaj));
                        if (!kimlikSonuc.Gecerli) 
                        { 
                            hataVar = true; 
                        }
                }

                    var telefonSonuc = new TelefonDogrulayici().Dogrula(bilgi.Telefon);
                    rapor.Add("Telefon: " + (telefonSonuc.Gecerli ? "geçerli" : telefonSonuc.Mesaj));
                    if (!telefonSonuc.Gecerli) 
                    { 
                        hataVar = true; 
                    }

                    var epostaSonuc = new EpostaDogrulayici().Dogrula(bilgi.Eposta);
                    rapor.Add("E-posta: " + (epostaSonuc.Gecerli ? "geçerli" : epostaSonuc.Mesaj));
                    if (!epostaSonuc.Gecerli) 
                    { 
                        hataVar = true; 
                    }
                    var ogretimSonuc = new OgretimYiliDogrulayici().Dogrula(bilgi.OgretimYili);
                    rapor.Add("Öğretim yılı: " + (ogretimSonuc.Gecerli ? "geçerli" : ogretimSonuc.Mesaj));
                    if (!ogretimSonuc.Gecerli)
                    {
                        hataVar = true;
                    }
                    var teslimSonuc = new TeslimTarihiDogrulayici(DateTime.Today).Dogrula(bilgi.StajBaslangic);
                    // DateTime.Today bugünün tarihi teslim günü sayıyoruz
                    rapor.Add("Teslim tarihi: " + (teslimSonuc.Gecerli ? "geçerli" : teslimSonuc.Mesaj + " (" + teslimSonuc.Uyari + ")"));
                    if (!teslimSonuc.Gecerli)
                    {
                        hataVar = true;
                    }
                    // formda girilen staj tarihleri belgedekiyle aynı olmalı
                    bool belgeBasOk = DateTime.TryParseExact(bilgi.StajBaslangic.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime belgeBas);
                    bool belgeBitOk = DateTime.TryParseExact(bilgi.StajBitis.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime belgeBit);
                    if (!belgeBasOk || !belgeBitOk)
                    {
                        rapor.Add("Staj tarihleri: belgedeki başlama ya da bitiş tarihi okunamadı, karşılaştırılamadı");
                        hataVar = true;
                    }
                    else if (belgeBas.Date != formBaslangic.Date || belgeBit.Date != formBitis.Date)
                    {
                        rapor.Add("Staj tarihleri: formda " + formBaslangic.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + " - " + formBitis.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                            + " yazıyor ama belgede " + belgeBas.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + " - " + belgeBit.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + " yazıyor");
                        hataVar = true;
                    }
                    else
                    {
                        rapor.Add("Staj tarihleri: formla belge uyuşuyor, geçerli");
                    }

                    // staj gün sayısı: form tarihleri ve seçilen günlerden resmi tatiller çıkarılarak hesaplanır belgedeki gün sayısıyla karşılaştırılır
                    int hesaplananGun = gunHesaplayici.Hesapla(formBaslangic, formBitis, secilenGunler);
                    var gunSonuc = new StajGunSayisiDogrulayici(hesaplananGun).Dogrula(bilgi.StajGunSayisi);
                    rapor.Add("Staj gün sayısı: " + (gunSonuc.Gecerli ? hesaplananGun + " gün, geçerli" : gunSonuc.Mesaj));
                    if (!gunSonuc.Gecerli)
                    {
                        hataVar = true;
                    }
                    if (formBaslangic.Year != 2026 || formBitis.Year != 2026)
                    {
                        // dini bayramlar sadece 2026 için tanımlı başka yıl için hesap eksik olabilir
                        rapor.Add("Uyarı: dini bayram tarihleri sadece 2026 için tanımlı, staj gün sayısı eksik hesaplanmış olabilir");
                    }

                    // mühendis sayısı formdan gelir 1 den küçükse hata 1-4 arası uyarı mezun olunan bölüm de yazılmalı
                    var muhendisSonuc = new MuhendisSayisiDogrulayici().Dogrula((muhendisSayisi ?? "").Trim());
                    if (!muhendisSonuc.Gecerli)
                    {
                        rapor.Add("Mühendis sayısı: " + muhendisSonuc.Mesaj);
                        hataVar = true;
                    }
                    else
                    {
                        rapor.Add("Mühendis sayısı: geçerli");
                        if (muhendisSonuc.Uyari != null)
                        {
                            // 5 in altında bölüm sorulur boşsa ayrıca uyarırız
                            bool bolumBos = string.IsNullOrWhiteSpace(muhendisBolumu);
                            rapor.Add("Uyarı: mühendis sayısı 5'in altında, " + (bolumBos ? "mühendisin mezun olduğu bölüm boş bırakılmış, bölüm belirtilmeli" : "mühendisin mezun olduğu bölüm: " + muhendisBolumu!.Trim()));
                        }
                        // formdaki sayı belgedekiyle farklıysa belgede de aynı sayı yazmalı
                        if (int.TryParse(bilgi.MuhendisSayisi.Trim(), out int belgedekiMuhendis) && int.TryParse((muhendisSayisi ?? "").Trim(), out int formdakiMuhendis) && belgedekiMuhendis != formdakiMuhendis)
                        {
                            rapor.Add("Mühendis sayısı: formda " + formdakiMuhendis + " belgede " + belgedekiMuhendis + " yazıyor");
                            hataVar = true;
                        }
                    }

                    var adresSonuc = new AdresDogrulayici().Dogrula(bilgi.Adres);
                    rapor.Add("Adres: " + (adresSonuc.Gecerli ? "geçerli" : adresSonuc.Mesaj));
                    if (!adresSonuc.Gecerli)
                    {
                        hataVar = true;
                    }
                    // 6.4 onay alanları resimden okumada imza kaşe tanınmadığı için sadece pdf ve docx te kontrol ediyoruz
                    if (ocrKullanildi || bilgi.OnayOkunamadi)
                    {
                        rapor.Add("Onay alanları: otomatik okunamadı (resim ya da farklı düzen), imza ve kaşe elle kontrol edilmeli");
                    }
                    else
                    {
                        var bosKural = new BosOlmaliDogrulayici(); // öğrenci ve danışman kısmı boş olmalı
                        var doluKural = new DoluOlmaliDogrulayici(); // işveren kısmı dolu olmalı

                        var ogrenciOnay = bosKural.Dogrula(bilgi.OgrenciOnay);
                        rapor.Add("Öğrenci onay alanı: " + (ogrenciOnay.Gecerli ? "boş (doğru)" : ogrenciOnay.Mesaj));
                        var danismanOnay = bosKural.Dogrula(bilgi.DanismanOnay);
                        rapor.Add("Danışman onay alanı: " + (danismanOnay.Gecerli ? "boş (doğru)" : danismanOnay.Mesaj));
                        if (!ogrenciOnay.Gecerli || !danismanOnay.Gecerli)
                        {
                            hataVar = true;
                        }

                        // işveren kısmındaki her alanı sırayla kontrol ediyoruz eksik olanların adını yazıyoruz
                        var isverenAlanlari = new Dictionary<string, string>
                        {
                            { "ad soyad", bilgi.IsverenAd },
                            { "görev/unvan", bilgi.IsverenGorev },
                            { "e-posta", bilgi.IsverenEposta },
                            { "telefon", bilgi.IsverenTelefon },
                            { "imza/kaşe", bilgi.IsverenImza },
                        };
                        var eksikler = isverenAlanlari.Where(a => !doluKural.Dogrula(a.Value).Gecerli).Select(a => a.Key).ToList();
                        if (eksikler.Count == 0)
                        {
                            rapor.Add("İşveren alanları: tamamen dolu");
                        }
                        else
                        {
                            rapor.Add("İşveren alanları: eksik (" + string.Join(", ", eksikler) + ")");
                            hataVar = true;
                        }
                    }
                    // belgedeki bilgiyi kayıtlı öğrencinin bilgisiyle karşılaştırıyoruz
                    var farklar = karsilastirici.Karsilastir(bilgi, ogrenci, ocrKullanildi);
                    if (farklar.Count == 0)
                    {
                        rapor.Add("Kayıt karşılaştırması: geçerli"); // hiç fark yoksa bunu yazıyoruz
                    }
                    else
                    {
                        foreach (var fark in farklar) // her farkı rapora ekliyoruz
                        {
                            rapor.Add(fark);
                        }
                        hataVar = true; // uyuşmazlık varsa belge hatalı sayılır
                    }
                    okundu = true;
                }
                catch (InvalidOperationException ex)
                {
                    // bizim yazdığımız anlaşılır hata mesajı varsa (resim küçük OCR dili yok gibi) kullanıcıya gösteriyoruz
                    rapor.Add("Belge okunamadı: " + ex.Message);
                }
                catch (Exception)
                {
                    // bozuk ya da beklenmeyen bir docx gelirse site çökmesin
                    rapor.Add("Belge okunamadı, dosya bozuk olabilir");
                }
            }
            else
            {
                rapor.Add("Bu formatta otomatik okuma henüz desteklenmiyor");
            }
            // OCR ile okunan belgede hata çıktıysa bu OCR in yanlış okumasından olabilir bu yüzden otomatik reddetmiyoruz yetkili baksın
            if (okundu && hataVar && ocrKullanildi)
            {
                rapor.Add("Belge resimden okundu, okuma hatası olabilir yetkili elle kontrol edecek");
                okundu = false;
            }
            // kontrol sonucuna göre belgenin durumunu belirliyoruz
            if (!okundu)
            {
                belge.Status = DocumentStatus.Inceleniyor; // otomatik okunamadı elle bakılmalı
            }
            else if (hataVar)
            {
                belge.Status = DocumentStatus.HataliEksik;
            }
            else
            {
                belge.Status = DocumentStatus.Onaylandi;
            }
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