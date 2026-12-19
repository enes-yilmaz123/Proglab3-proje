using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StajYonetimSistemi.Data;
using StajYonetimSistemi.Validation;
using StajYonetimSistemi.ViewModels;

namespace StajYonetimSistemi.Controllers
{
    // öğrencinin staj evrakı teslim Google Form bağlantısını girip kaydettiği controller
    [Authorize(Roles = "ROLE_STUDENT")]
    public class GoogleFormController : Controller
    {
        private readonly StajDbContext _context; // veri tabanına erişim için

        public GoogleFormController(StajDbContext context)
        {
            _context = context;
        }

        // kayıtlı bağlantıyı gösteren sayfa
        [HttpGet]
        public IActionResult Index()
        {
            string email = User.Identity?.Name ?? ""; // giriş yapan kullanıcının e-postası (claim içinde)
            var ogrenci = _context.Students.FirstOrDefault(s => s.Email == email);
            if (ogrenci == null)
            {
                return NotFound();
            }

            return View(new GoogleFormViewModel { GoogleFormUrl = ogrenci.GoogleFormUrl });
        }

        // formdan gelen bağlantıyı doğrulayıp kaydeder
        [HttpPost]
        public IActionResult Index(GoogleFormViewModel formInfo)
        {
            string email = User.Identity?.Name ?? "";
            var ogrenci = _context.Students.FirstOrDefault(s => s.Email == email);
            if (ogrenci == null)
            {
                return NotFound();
            }

            // yazılan bağlantıyı kurala göre kontrol ediyoruz
            var sonuc = new GoogleFormDogrulayici().Dogrula(formInfo.GoogleFormUrl);
            if (!sonuc.Gecerli)
            {
                // geçersizse hatayı sayfaya ekleyip formu geri gösteriyoruz popup uyarısı bu hatadan çıkacak
                ModelState.AddModelError(nameof(formInfo.GoogleFormUrl), sonuc.Mesaj);
                return View(formInfo);
            }

            ogrenci.GoogleFormUrl = formInfo.GoogleFormUrl.Trim(); // başındaki ve sonundaki boşlukları silip kaydediyoruz
            _context.SaveChanges();

            TempData["Mesaj"] = "Google Form bağlantısı kaydedildi";
            return RedirectToAction("Index"); // sayfa yenilenince tekrar kaydetmesin
        }
    }
}