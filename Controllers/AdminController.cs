using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StajYonetimSistemi.Data;
using StajYonetimSistemi.Models;
using StajYonetimSistemi.ViewModels;
using StajYonetimSistemi.Services;

namespace StajYonetimSistemi.Controllers
{
    [Authorize(Roles = "ROLE_ADMIN")]
    public class AdminController : Controller
    {
        private readonly StajDbContext _context; // veri tabanına erişim için
        private readonly VeriSetiAktarici _aktarici; // csv veri setini okuyup öğrencileri kaydeden servis
        private readonly Ek17Uretici _ek17Uretici; // Ek-17 Excel listesini üreten servis
        private readonly BelgeBilgiOkuyucu _belgeOkuyucu; // kayıtlı Ek-16 dosyasından staj bilgilerini yeniden okuyan servis
        private readonly PasswordService _sifreci; // şifreyi hashleyen servis
        private readonly string _uploadsKlasoru; // yüklenen dosyaların durduğu klasör
        private readonly BilgiKarsilastirici _karsilastirici = new BilgiKarsilastirici(); // belgedeki bilgiyle Bilgilerim sayfasındaki kaydı karşılaştırır
        private readonly GoogleFormGonderici _formGonderici; // bilgileri Google Form'a gönderen servis
        public AdminController(StajDbContext context, VeriSetiAktarici aktarici, Ek17Uretici ek17Uretici , PasswordService sifreci , IWebHostEnvironment ortam , GoogleFormGonderici formGonderici , BelgeBilgiOkuyucu belgeOkuyucu) // program cs deki kurallara göre controller oluşturulurken otomatik doldurulur
        {
            _context = context;
            _aktarici = aktarici;
            _ek17Uretici = ek17Uretici;
            _belgeOkuyucu = belgeOkuyucu;
            _sifreci = sifreci;
            _uploadsKlasoru = Path.Combine(ortam.ContentRootPath, "uploads"); // uploads klasörünün tam yolu
            _formGonderici = formGonderici;
        }    
        public IActionResult Index()
        {
            var ozet = new AdminOzetViewModel // tablodaki sutun sayılarını çeker tek tek öğrencileri çekip saymaz
            {
                OgrenciSayisi = _context.Students.Count(),
                ToplamBelge = _context.Documents.Count(),
                HataliEksik = _context.Documents.Count(d => d.Status == DocumentStatus.HataliEksik),
                Tamamlanan = _context.Documents.Count(d => d.Status == DocumentStatus.Tamamlandi)
            };
            return View(ozet);
        }

        // başvuru listesi: duruma göre sekme ve öğrenci adı ya da numarasına göre arama
        public IActionResult Basvurular(DocumentStatus? durum, string? arama)
        {
            // belgeleri al sekme seçildiyse sadece o durumdakileri bırak
            IQueryable<Document> belgeler = _context.Documents;
            if (durum != null)
            {
                belgeler = belgeler.Where(d => d.Status == durum);
            }

            //her belge için sahibi olan öğrenciyi bulup tablo satırı hazırla
            var satirlar = new List<BasvuruSatiriViewModel>();
            var ogrenciler = _context.Students.ToList(); // öğrencileri döngüden önce bir kez çekiyoruz her belge için tekrar sorgulamıyoruz
            foreach (var belge in belgeler.OrderByDescending(d => d.UploadDate).ToList())
            {
                var ogrenci = ogrenciler.FirstOrDefault(s => s.id == belge.StudentId); 
                //belgede sadece öğrenci numarası var idsi bu numaraya eşit olan ilk öğrenciyi döndürür
                if (ogrenci == null)
                {
                    continue; // öğrencisi bulunamayan belgeyi atla
                }

                string adSoyad = ogrenci.FirstName + " " + ogrenci.LastName; //format düzenler

                //arama yazıldıysa ad soyad ya da numara uymayan satırı atla
                if (!string.IsNullOrWhiteSpace(arama))
                {
                    string aranan = arama.Trim(); // başındaki ve sonundaki boşlukları siler
                    var tr = new System.Globalization.CultureInfo("tr-TR"); // Türkçe harf kurallarıyla (İ-i, I-ı) karşılaştırmak için
                    // IndexOf aranan yazıyı bulamazsa -1 döner, büyük küçük harf farkına bakmaz
                    if (tr.CompareInfo.IndexOf(adSoyad, aranan, System.Globalization.CompareOptions.IgnoreCase) < 0
                        && tr.CompareInfo.IndexOf(ogrenci.StudentNumber, aranan, System.Globalization.CompareOptions.IgnoreCase) < 0) //ad soyad veya numara uyuşuyormu diye test eder
                    {
                        continue;
                    }
                }

                satirlar.Add(new BasvuruSatiriViewModel // sahini eşlenen belgenin verileri atıyoruz
                {
                    Id = belge.id,
                    OgrenciAdSoyad = adSoyad,
                    OgrenciNo = ogrenci.StudentNumber,
                    DosyaAdi = belge.OriginalFileName,
                    YuklemeTarihi = belge.UploadDate,
                    Durum = belge.Status,
                    Rapor = belge.Rapor
                });
            }

            //satıralrı seçili sekmeyi ve arama yazısını sayfaya gönder
            var model = new BasvurularViewModel
            {
                Satirlar = satirlar,
                SecilenDurum = durum,
                Arama = arama
            };
            return View(model);
        }

        // veri seti yükleme sayfası şimdilik sadece arayüz
        [HttpGet] // iki tane metod olucağı için bunu sadece sayfa girişlerinde vericek 
        public IActionResult VeriSeti()
        {
            return View();
        }

        [HttpPost] // veri seti formu gönderilince çalışır dosyanın uygun olup oladığına bakar
        public IActionResult VeriSeti(IFormFile? dosya)
        {
            if (dosya == null || dosya.Length == 0) // dosya seçilmemişse ya da boşsa uyar
            {
                TempData["Hata"] = "Lütfen bir dosya seçin";
                return RedirectToAction("VeriSeti");
            }

            if (Path.GetExtension(dosya.FileName).ToLower() != ".csv") // dosya uzantıları kontrol edilir ve sadece csv kabul edilir
            {
                TempData["Hata"] = "Sadece .csv dosyası yüklenebilir";
                return RedirectToAction("VeriSeti");
            }

            using var akis = dosya.OpenReadStream(); // dosyanın içeriğini okunabilir hale getirir
            TempData["Mesaj"] = _aktarici.Aktar(akis); // servis satırları kaydedip sonuç mesajını döndürür
            return RedirectToAction("VeriSeti"); // dosyanın iki kere kaydedilmesini önlemek için direkt olrak get olarak açar
        }

        [HttpPost] // durum değiştirme formu gönderilince çalışır
        public async Task<IActionResult> DurumDegistir(int id, DocumentStatus yeniDurum) // değişecek olan belgenin id si ve yeni durum girdi olarak girilir
        {
            var belge = _context.Documents.FirstOrDefault(d => d.id == id); // belgeyi id ile bul
            if (belge == null)
            {
                return NotFound(); // böyle bir belge yoksa 404 döndür
            }

            // belge şimdi ilk kez Tamamlandı oluyorsa true, aynı durumu tekrar seçince tekrar göndermesin diye
            bool yeniTamamlandi = belge.Status != DocumentStatus.Tamamlandi && yeniDurum == DocumentStatus.Tamamlandi;

            belge.Status = yeniDurum;
            _context.SaveChanges(); // değişikliği veri tabanına yazar

            if (yeniTamamlandi)
            {
                var ogrenci = _context.Students.FirstOrDefault(s => s.id == belge.StudentId);
                if (ogrenci != null)
                {
                    if (string.IsNullOrWhiteSpace(ogrenci.GoogleFormUrl))
                    {
                        TempData["Hata"] = "Belge tamamlandı ancak öğrenci Google Form bağlantısı girmediği için forma gönderilemedi";
                    }
                    else
                    {
                        var formBilgisi = BilgiHazirla(ogrenci); // önce öğrenci kaydındaki bilgiler (belge okunamazsa bunlar gider)
                        var ek16 = BelgeBilgisiniEkle(formBilgisi, belge.StoredPath); // staj tarihleri işletme gibi belge bilgileri
                        if (ek16 != null)
                        {
                            BelgedekiKisiselBilgileriYaz(formBilgisi, ek16); // belgede yazan kişisel bilgiler kayıttakinin yerine geçer
                            // belgedeki bilgi Bilgilerim sayfasındakinden farklıysa o alanın yanına forma not düşülür Uyarı ile başlayanlar gerçek fark sayılmaz
                            var farklar = _karsilastirici.Karsilastir(ek16, ogrenci).Where(f => !f.StartsWith("Uyarı")).ToList();
                            UyusmayanlariIsaretle(formBilgisi, ogrenci, farklar);
                        }
                        var sonuc = await _formGonderici.Gonder(ogrenci.GoogleFormUrl, formBilgisi);
                        if (sonuc.Gecerli)
                        {
                            TempData["Mesaj"] = "Belge tamamlandı ve belgedeki bilgiler Google Form'a gönderildi";
                        }
                        else
                        {
                            TempData["Hata"] = "Belge tamamlandı ancak forma gönderilemedi: " + sonuc.Mesaj;
                        }
                    }
                }
            }

            return RedirectToAction("Basvurular"); // listeye geri dön
        }

        [HttpPost] // silme formu gönderilince çalışır
        public IActionResult Sil(int id)
        {
            var belge = _context.Documents.FirstOrDefault(d => d.id == id); // belgeyi id ile bul
            if (belge == null)
            {
                return NotFound(); // böyle bir belge yoksa 404 döndür
            }
            
            // önce diskteki dosyayı sil, dosya yoksa hata vermesin diye kontrol ediyoruz
            string tamYol = Path.Combine(_uploadsKlasoru, belge.StoredPath);
            if (System.IO.File.Exists(tamYol))
            {
                System.IO.File.Delete(tamYol);
            }

            _context.Documents.Remove(belge); // belgeyi silinecekler arasına işaretler
            _context.SaveChanges(); // veri tabanından gerçekten siler

            return RedirectToAction("Basvurular"); // listeye geri dön
        }

        // tamamlanan bir belgenin sahibi için Ek-17 Excel listesi üretip indirtir
        [HttpGet] // veri değiştirmiyor sadece dosya veriyor o yüzden GET
        public IActionResult Ek17(int id)
        {
            var belge = _context.Documents.FirstOrDefault(d => d.id == id); // belgeyi id ile bul
            if (belge == null)
            {
                return NotFound(); // böyle bir belge yoksa 404 döndür
            }

            if (belge.Status != DocumentStatus.Tamamlandi)
            {
                return BadRequest("Ek-17 sadece Tamamlandı durumundaki belgeler için oluşturulur");
            }

            var ogrenci = _context.Students.FirstOrDefault(s => s.id == belge.StudentId); // belgenin sahibi olan öğrenciyi bul
            if (ogrenci == null)
            {
                return NotFound();
            }

            var bilgi = BilgiHazirla(ogrenci); // öğrenci bilgilerini taşıyıcı sınıfa doldurur

            var ek16 = BelgeBilgisiniEkle(bilgi, belge.StoredPath); // staj tarihleri işletme gibi bilgiler belgeden eklenir
            if (ek16 != null)
            {
                BelgedekiKisiselBilgileriYaz(bilgi, ek16); // ad soyad TC doğum tarihi gibi kişisel bilgiler de belgedeki gibi yazılır
            }

            byte[] dosya = _ek17Uretici.Uret(new List<Ek17Bilgi> { bilgi }); // Excel dosyasını bayt dizisi olarak üretir
            return File(dosya, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Ek-17-" + ogrenci.StudentNumber + ".xlsx");
        }

        // öğrenci kaydında olmayan staj tarihleri gün sayısı işletme gibi bilgileri yüklenen Ek-16 dosyasından yeniden okuyup Ek17Bilgi ye ekler
        // hem Ek-17 Excel i hem de Google Form gönderimi bunu kullanır böylece ikisinde de belgedeki bilgiler aynı olur
        private Ek16Bilgi? BelgeBilgisiniEkle(Ek17Bilgi bilgi, string kayitliDosya)
        {
            var ek16 = _belgeOkuyucu.Oku(Path.Combine(_uploadsKlasoru, kayitliDosya));
            if (ek16 == null) // dosya okunamadıysa belge bilgileri boş kalır
            {
                return null;
            }
            bilgi.OgretimYili = ek16.OgretimYili;
            bilgi.StajBaslangic = TarihiNoktaliYaz(ek16.StajBaslangic);
            bilgi.StajBitis = TarihiNoktaliYaz(ek16.StajBitis);
            bilgi.StajGunSayisi = ek16.StajGunSayisi;
            bilgi.Yurtdisi = ek16.Yurtdisi;
            bilgi.IsletmeAdi = ek16.IsletmeAdi;
            bilgi.IsletmeAdresi = ek16.IsletmeAdresi;
            if (ek16.SaglikYardimi.Trim() != "")
            {
                bilgi.SaglikYardimi = ek16.SaglikYardimi.Trim(); // Ek-17 şablonu Ek-16 da işaretlenen rakamı ister
            }
            return ek16; // çağıran belgedeki bilgilerle başka işler de yapabilsin
        }

        // belgedeki bilgi Bilgilerim sayfasındakinden farklıysa forma giden değerin yanına kayıttaki değeri yazar örnek: 05551112233 (UYUŞMUYOR - Bilgilerim sayfasında: +90 555 111 22 33)
        // hangi alanın farklı olduğunu karşılaştırıcının fark mesajlarının başlığından anlıyoruz
        private void UyusmayanlariIsaretle(Ek17Bilgi bilgi, Student ogrenci, List<string> farklar)
        {
            string Isaretle(string baslik, string deger, string kayitli)
            {
                bool fark = farklar.Any(f => f.StartsWith(baslik));
                return fark ? deger + " (UYUŞMUYOR - Bilgilerim sayfasında: " + kayitli + ")" : deger;
            }

            bilgi.AdSoyad = Isaretle("Ad soyad", bilgi.AdSoyad, ogrenci.FirstName + " " + ogrenci.LastName);
            bilgi.Adi = Isaretle("Ad soyad", bilgi.Adi, ogrenci.FirstName + " " + ogrenci.LastName); // formda sadece Adı sütunu varsa da not görünsün
            bilgi.OgrenciNo = Isaretle("Öğrenci numarası", bilgi.OgrenciNo, ogrenci.StudentNumber);
            bilgi.Eposta = Isaretle("E-posta", bilgi.Eposta, ogrenci.Email);
            bilgi.TcKimlikNo = Isaretle("T.C. kimlik no", bilgi.TcKimlikNo, ogrenci.TcKimlikNo);
            bilgi.Uyruk = Isaretle("Uyruk", bilgi.Uyruk, ogrenci.Uyruk);
            bilgi.Telefon = Isaretle("Telefon", bilgi.Telefon, ogrenci.PhoneNumber);
            bilgi.Adres = Isaretle("Adres", bilgi.Adres, ogrenci.Address);
            bilgi.Bolum = Isaretle("Bölüm", bilgi.Bolum, ogrenci.Department);
            bilgi.DogumTarihi = Isaretle("Doğum tarihi", bilgi.DogumTarihi, ogrenci.DogumTarihi == default ? "" : ogrenci.DogumTarihi.ToString("dd.MM.yyyy"));
            bilgi.OgretimYili = Isaretle("Öğretim yılı", bilgi.OgretimYili, ogrenci.Ek16TeslimYili);
        }

        // belgede boş olmayan kişisel bilgileri forma gidecek bilginin üstüne yazar belgede boş olan alan kayıttaki değerle kalır
        private void BelgedekiKisiselBilgileriYaz(Ek17Bilgi bilgi, Ek16Bilgi ek16)
        {
            if (ek16.AdSoyad.Trim() != "")
            {
                bilgi.AdSoyad = ek16.AdSoyad.Trim();
                int bosluk = bilgi.AdSoyad.LastIndexOf(' '); // Ek-17 de ad ve soyad ayrı sütun son boşluktan bölüyoruz iki isimli öğrenciler için
                bilgi.Adi = bosluk > 0 ? bilgi.AdSoyad.Substring(0, bosluk) : bilgi.AdSoyad;
                bilgi.Soyadi = bosluk > 0 ? bilgi.AdSoyad.Substring(bosluk + 1) : "";
            }
            if (ek16.OgrenciNo.Trim() != "") bilgi.OgrenciNo = ek16.OgrenciNo.Trim();
            if (ek16.TcNo.Trim() != "") bilgi.TcKimlikNo = ek16.TcNo.Trim();
            if (ek16.Uyruk.Trim() != "") bilgi.Uyruk = ek16.Uyruk.Trim();
            if (ek16.DogumTarihi.Trim() != "") bilgi.DogumTarihi = TarihiNoktaliYaz(ek16.DogumTarihi);
            if (ek16.Adres.Trim() != "") bilgi.Adres = ek16.Adres.Trim();
            if (ek16.Bolum.Trim() != "") bilgi.Bolum = ek16.Bolum.Trim();
            if (ek16.Telefon.Trim() != "") bilgi.Telefon = ek16.Telefon.Trim();
            if (ek16.Eposta.Trim() != "") bilgi.Eposta = ek16.Eposta.Trim();
        }

        // belgedeki 01/02/2027 gibi tarihi 01.02.2027 yapar tarih okunamazsa olduğu gibi bırakır
        private string TarihiNoktaliYaz(string tarih)
        {
            if (DateTime.TryParseExact(tarih.Trim(), "dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime sonuc))
            {
                return sonuc.ToString("dd.MM.yyyy");
            }
            return tarih.Trim();
        }
        // giriş yapmış bir admin başka bir admin hesabı oluşturabilir
        [HttpGet]
        public IActionResult YeniAdmin()
        {
            return View(new AdminKurulumViewModel());
        }

        [HttpPost]
        public IActionResult YeniAdmin(AdminKurulumViewModel formInfo)
        {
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

            _context.Admins.Add(new Admin { Email = email, Password = _sifreci.Hash(formInfo.Password) });
            _context.SaveChanges();

            TempData["Mesaj"] = "Yönetici hesabı oluşturuldu: " + email;
            return RedirectToAction("YeniAdmin"); // sayfa yenilenince tekrar oluşturmasın
        }

        // admin öğrencinin yüklediği belgeyi indirip inceleyebilir
        [HttpGet]
        public IActionResult BelgeIndir(int id)
        {
            var belge = _context.Documents.FirstOrDefault(d => d.id == id); // belgeyi id ile bul
            if (belge == null)
            {
                return NotFound();
            }

            string tamYol = Path.Combine(_uploadsKlasoru, belge.StoredPath);
            if (!System.IO.File.Exists(tamYol))
            {
                return NotFound(); // kayıt var ama dosya diskte yoksa 404
            }

            byte[] icerik = System.IO.File.ReadAllBytes(tamYol); // dosyayı bayt dizisi olarak okur
            return File(icerik, "application/octet-stream", belge.OriginalFileName); // öğrencinin yüklediği özgün adla indirtir
        }

        // kilitlenen hesapların listesi
        [HttpGet]
        public IActionResult KilitliHesaplar()
        {
            var hesaplar = _context.Users
                .Where(u => u.IsLocked) // sadece kilitli olanlar
                .Select(u => new KilitliHesapViewModel // şifre gibi bilgiler sayfaya gitmesin diye sadece gereken alanları alıyoruz
                {
                    Id = u.id,
                    Email = u.Email,
                    YanlisDenemeSayisi = u.FailAttempts
                })
                .ToList();

            return View(hesaplar);
        }

        // seçilen hesabın kilidini açar ve yanlış deneme sayacını sıfırlar
        [HttpPost]
        public IActionResult KilitAc(int id)
        {
            var kullanici = _context.Users.FirstOrDefault(u => u.id == id);
            if (kullanici == null)
            {
                return NotFound();
            }

            kullanici.IsLocked = false;
            kullanici.FailAttempts = 0; // sayaç sıfırlanmazsa ilk yanlış denemede tekrar kilitlenir
            _context.SaveChanges();

            TempData["Mesaj"] = kullanici.Email + " hesabının kilidi açıldı";
            return RedirectToAction("KilitliHesaplar");
        }

        // öğrencinin bilgilerini Ek-17 ve Google Form için ortak taşıyıcı sınıfa doldurur
        private Ek17Bilgi BilgiHazirla(Student ogrenci)
        {
            return new Ek17Bilgi
            {
                AdSoyad = ogrenci.FirstName + " " + ogrenci.LastName,
                Adi = ogrenci.FirstName,
                Soyadi = ogrenci.LastName,
                SaglikYardimi = ogrenci.SaglikYaridimiVarMi ? "Evet" : "Hayır", // Ek-16 okunabilirse oradaki rakamla değişir
                OgrenciNo = ogrenci.StudentNumber,
                TcKimlikNo = ogrenci.TcKimlikNo,
                Uyruk = ogrenci.Uyruk,
                DogumTarihi = ogrenci.DogumTarihi == default ? "" : ogrenci.DogumTarihi.ToString("dd.MM.yyyy"), // tarih hiç girilmemişse 01.01.0001 yerine boş gider
                Adres = ogrenci.Address,
                Bolum = ogrenci.Department,
                Telefon = ogrenci.PhoneNumber,
                Eposta = ogrenci.Email
            };
        }
    }
}