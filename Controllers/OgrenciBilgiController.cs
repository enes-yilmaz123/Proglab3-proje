using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StajYonetimSistemi.Data;
using StajYonetimSistemi.Validation;
using StajYonetimSistemi.ViewModels;

namespace StajYonetimSistemi.Controllers
{
    // öğrencinin kendi Ek-16 bilgilerini siteden elle girip kaydettiği controller
    [Authorize(Roles = "ROLE_STUDENT")] // sadece öğrenciler girebilir
    public class OgrenciBilgiController : Controller
    {
        private readonly StajDbContext _context; 

        public OgrenciBilgiController(StajDbContext context) 
        {
            _context = context;
        }

        // kayıtlı bilgileri dolu olarak gösteren sayfa
        [HttpGet]
        public IActionResult Index()
        {
            string email = User.Identity?.Name ?? ""; // giriş yapan kullanıcının e-postası
            var ogrenci = _context.Students.FirstOrDefault(s => s.Email == email);
            if (ogrenci == null)
            {
                return NotFound();
            }

            return View(new OgrenciBilgiViewModel
            {
                Uyruk = ogrenci.Uyruk,
                TcKimlikNo = ogrenci.TcKimlikNo,
                DogumTarihi = ogrenci.DogumTarihi == default ? null : ogrenci.DogumTarihi, // hiç girilmemişse kutu boş gelsin
                Address = ogrenci.Address,
                Department = ogrenci.Department,
                PhoneNumber = ogrenci.PhoneNumber,
                OgretimYili = ogrenci.Ek16TeslimYili,
                OncekiStajGunu = ogrenci.StajGunu,
                SaglikYardimi = ogrenci.SaglikYaridimiVarMi
            });
        }

        // formdan gelen bilgileri kontrol edip öğrencinin kaydına yazar
        [HttpPost]
        public IActionResult Index(OgrenciBilgiViewModel formInfo)
        {
            string email = User.Identity?.Name ?? "";
            var ogrenci = _context.Students.FirstOrDefault(s => s.Email == email);
            if (ogrenci == null)
            {
                return NotFound();
            }

            if (!ModelState.IsValid) // boş alan varsa formu geri gönder
            {
                return View(formInfo);
            }

            // kimlik kuralı uyruğa göre seçilir, belge yüklemedeki mantığın aynısı
            string uyruk = formInfo.Uyruk.Replace(".", "").Trim().ToUpper(new CultureInfo("tr-TR"));
            Kural kimlikKurali;
            if (uyruk == "TC" || uyruk == "TÜRKİYE")
            {
                kimlikKurali = new TcKimlikDogrulayici();
            }
            else
            {
                kimlikKurali = new YabanciKimlikDogrulayici();
            }

            HataEkle(nameof(formInfo.TcKimlikNo), kimlikKurali.Dogrula(formInfo.TcKimlikNo.Trim()));
            HataEkle(nameof(formInfo.PhoneNumber), new TelefonDogrulayici().Dogrula(formInfo.PhoneNumber.Trim()));
            HataEkle(nameof(formInfo.Address), new AdresDogrulayici().Dogrula(formInfo.Address));
            HataEkle(nameof(formInfo.OgretimYili), new OgretimYiliDogrulayici().Dogrula(formInfo.OgretimYili)); // 2025/2026 Bahar biçimi

            // doğum tarihi bugünden sonra ya da 1900 den önce olamaz tarayıcı kutusunu atlayan istekler için sunucuda da kontrol ediyoruz
            if (formInfo.DogumTarihi!.Value.Date > DateTime.Today || formInfo.DogumTarihi.Value.Year < 1900)
            {
                ModelState.AddModelError(nameof(formInfo.DogumTarihi), "geçerli bir doğum tarihi olmalı, bugünden sonrası olamaz");
            }

            if (!ModelState.IsValid) // kurallardan biri hata verdiyse kaydetmeden geri gönder
            {
                return View(formInfo);
            }

            // her şey doğruysa öğrencinin kaydını güncelliyoruz
            ogrenci.Uyruk = formInfo.Uyruk.Trim();
            ogrenci.TcKimlikNo = formInfo.TcKimlikNo.Trim();
            ogrenci.DogumTarihi = formInfo.DogumTarihi!.Value; // Required kontrolünden geçtiği için boş olamaz
            ogrenci.Address = formInfo.Address.Trim();
            ogrenci.Department = formInfo.Department.Trim();
            ogrenci.PhoneNumber = formInfo.PhoneNumber.Trim();
            ogrenci.Ek16TeslimYili = formInfo.OgretimYili.Trim();
            ogrenci.StajGunu = formInfo.OncekiStajGunu!.Value; // Required kontrolünden geçtiği için boş olamaz
            ogrenci.SaglikYaridimiVarMi = formInfo.SaglikYardimi!.Value;
            _context.SaveChanges();

            TempData["Mesaj"] = "Bilgilerin kaydedildi";
            return RedirectToAction("Index"); // sayfa yenilenince tekrar kaydetmesin
        }

        // kural geçersiz dediyse hatayı o alanın altına yazdırır
        private void HataEkle(string alan, Sonuc sonuc)
        {
            if (!sonuc.Gecerli)
            {
                ModelState.AddModelError(alan, sonuc.Mesaj);
            }
        }
    }
}