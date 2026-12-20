using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StajYonetimSistemi.Data;
using StajYonetimSistemi.Services;
using StajYonetimSistemi.Validation;

namespace StajYonetimSistemi.Controllers
{
    // formdan gelen alanları taşıyan sınıf [FromForm] ile multipart form olarak okunur
    public class AnalizIstegi
    {
        public IFormFile? Dosya { get; set; } // analiz edilecek Ek-16 belgesi
        public string? Baslangic { get; set; } // yyyy-MM-dd
        public string? Bitis { get; set; } // yyyy-MM-dd
        public string[]? Gunler { get; set; } // Monday Tuesday gibi
        public string? MuhendisSayisi { get; set; }
        public string? MuhendisBolumu { get; set; }
    }

    // belge analizini JSON olarak veren API
    // POST /api/belge/analiz        belgeyi kaydetmeden analiz eder hangi alanların boş ya da hatalı olduğunu döner
    // GET  /api/belge/{id}/rapor    daha önce yüklenmiş belgenin kayıtlı raporunu aynı biçimde döner
    [ApiController]
    [Route("api/belge")]
    [Authorize(Roles = "ROLE_STUDENT,ROLE_ADMIN")]
    public class BelgeApiController : ControllerBase
    {
        private readonly StajDbContext veritabani;
        private readonly BelgeAnalizServisi analizServisi; // sitedeki yükleme ile aynı servis
        private readonly DosyaFormatDogrulayici formatKurali = new DosyaFormatDogrulayici();

        public BelgeApiController(StajDbContext context, BelgeAnalizServisi analizServisi)
        {
            veritabani = context;
            this.analizServisi = analizServisi;
        }

        [HttpPost("analiz")]
        [Authorize(Roles = "ROLE_STUDENT")] // belge sahibi öğrenci olduğu için sadece öğrenci analiz ettirir
        public IActionResult Analiz([FromForm] AnalizIstegi istek)
        {
            if (istek.Dosya == null || istek.Dosya.Length == 0)
            {
                return BadRequest(new { hata = "Dosya seçilmedi" });
            }
            var format = formatKurali.Dogrula(istek.Dosya.FileName);
            if (!format.Gecerli)
            {
                return BadRequest(new { hata = format.Mesaj });
            }
            if (!DateTime.TryParseExact(istek.Baslangic ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime baslangic)
                || !DateTime.TryParseExact(istek.Bitis ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime bitis))
            {
                return BadRequest(new { hata = "baslangic ve bitis yyyy-MM-dd biçiminde olmalı" });
            }
            if (bitis < baslangic)
            {
                return BadRequest(new { hata = "Bitiş tarihi başlangıçtan önce olamaz" });
            }
            var gunler = new List<DayOfWeek>();
            foreach (string g in istek.Gunler ?? Array.Empty<string>())
            {
                if (Enum.TryParse(g, out DayOfWeek gun))
                {
                    gunler.Add(gun);
                }
            }
            if (gunler.Count == 0)
            {
                return BadRequest(new { hata = "En az bir haftalık gün seçilmeli (Monday, Tuesday ...)" });
            }

            string email = User.Identity?.Name ?? "";
            var ogrenci = veritabani.Students.FirstOrDefault(s => s.Email == email);
            if (ogrenci == null)
            {
                return NotFound(new { hata = "Öğrenci kaydı bulunamadı" });
            }

            // belgeyi veritabanına kaydetmiyoruz sadece analiz için geçici bir dosyaya yazıp işimiz bitince siliyoruz
            string gecici = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + Path.GetExtension(istek.Dosya.FileName).ToLowerInvariant());
            try
            {
                using (var akis = System.IO.File.Create(gecici))
                {
                    istek.Dosya.CopyTo(akis);
                }
                var sonuc = analizServisi.Analiz(gecici, new AnalizGirdisi
                {
                    Ogrenci = ogrenci,
                    Baslangic = baslangic,
                    Bitis = bitis,
                    Gunler = gunler,
                    MuhendisSayisi = istek.MuhendisSayisi,
                    MuhendisBolumu = istek.MuhendisBolumu
                });
                return Ok(JsonYap(sonuc.Rapor, sonuc.BosAlanlar, sonuc.Durum.ToString(), sonuc.Okundu, sonuc.OcrKullanildi));
            }
            finally
            {
                if (System.IO.File.Exists(gecici))
                {
                    System.IO.File.Delete(gecici);
                }
            }
        }

        [HttpGet("{id:int}/rapor")]
        public IActionResult Rapor(int id)
        {
            var belge = veritabani.Documents.FirstOrDefault(d => d.id == id);
            if (belge == null)
            {
                return NotFound(new { hata = "Belge bulunamadı" });
            }
            // öğrenci sadece kendi belgesini görebilir admin hepsini görebilir
            if (User.IsInRole("ROLE_STUDENT"))
            {
                string email = User.Identity?.Name ?? "";
                var ogrenci = veritabani.Students.FirstOrDefault(s => s.Email == email);
                if (ogrenci == null || belge.StudentId != ogrenci.id)
                {
                    return Forbid();
                }
            }
            var satirlar = belge.Rapor.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            return Ok(JsonYap(satirlar, new List<string>(), belge.Status.ToString(), true, false));
        }

        // rapor satırlarını "Alan: mesaj" diye bölüp türüne göre gruplayarak JSON nesnesi yapar
        private static object JsonYap(List<string> satirlar, List<string> bosAlanlar, string durum, bool okundu, bool ocr)
        {
            var maddeler = satirlar.Select(s =>
            {
                int i = s.IndexOf(':');
                return new
                {
                    alan = i > 0 ? s.Substring(0, i).Trim() : "",
                    mesaj = i > 0 ? s.Substring(i + 1).Trim() : s,
                    tur = BelgeAnalizServisi.SatirTuru(s) // gecerli, hata, uyari ya da bilgi
                };
            }).ToList();

            return new
            {
                belgeDurumu = durum,
                okundu,
                ocrKullanildi = ocr,
                hataliAlanlar = maddeler.Where(m => m.tur == "hata"),
                bosAlanlar,
                uyarilar = maddeler.Where(m => m.tur == "uyari"),
                bilgiler = maddeler.Where(m => m.tur == "bilgi"),
                gecerliAlanlar = maddeler.Where(m => m.tur == "gecerli")
            };
        }
    }
}
