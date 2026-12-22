using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace StajYonetimSistemi.Services
{
    // el yazısıyla doldurulmuş belgeleri okuyan okuyucu (HTR)
    // windows OCR basılı yazı için yapılmış el yazısını okuyamaz bu yüzden resmi görme yeteneği olan Google Gemini modeline gönderiyoruz (ücretsiz anahtar yeterli)
    // BelgeOkuyucu dan türediği için DocxOkuyucu PdfOkuyucu OcrOkuyucu ile aynı şekilde kullanılır (kalıtım ve çok biçimlilik)
    public class HtrOkuyucu : BelgeOkuyucu
    {
        private static readonly HttpClient Istemci = new() { Timeout = TimeSpan.FromSeconds(90) };

        private readonly string _anahtar; // api anahtarı kodda durmuyor ortam değişkeninden geliyor
        private readonly string _adres; // gönderilecek adres model adı da içinde
        private readonly string _model;

        // anahtar yoksa HTR kullanılamaz bu durumu servis anlar ve OCR a döner
        public static bool Kullanilabilir => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GEMINI_API_KEY"));

        public HtrOkuyucu()
        {
            _anahtar = Environment.GetEnvironmentVariable("GEMINI_API_KEY") ?? "";
            // model adı eskirse HTR_MODEL ortam değişkeniyle kodu değiştirmeden yenisi yazılabilir
            _model = Environment.GetEnvironmentVariable("HTR_MODEL") ?? "gemini-3.5-flash-lite";
            string kok = (Environment.GetEnvironmentVariable("GEMINI_BASE_URL") ?? "https://generativelanguage.googleapis.com").TrimEnd('/');
            _adres = kok + "/v1beta/models/" + _model + ":generateContent";
        }

        // modele ne istediğimizi söyleyen yazı sadece json cevap istiyoruz
        private const string Istek =
            "Bu bir Kocaeli Üniversitesi Staj Kabul Formu (Ek-16) fotoğrafı. Alanlar el yazısıyla ya da bilgisayarla doldurulmuş olabilir. " +
            "Aşağıdaki alanları belgede yazdığı gibi oku, tahmin etme, okuyamadığın ya da boş olan alanı boş yazı (\"\") olarak bırak. " +
            "Sadece şu anahtarlarla tek bir JSON nesnesi döndür, başka hiçbir yazı ekleme: " +
            "{\"adSoyad\":\"\",\"tcNo\":\"\",\"uyruk\":\"\",\"ogrenciNo\":\"\",\"dogumTarihi\":\"gg/aa/yyyy\",\"ogretimYili\":\"\"," +
            "\"telefon\":\"\",\"eposta\":\"\",\"adres\":\"\",\"stajBaslangic\":\"gg/aa/yyyy\",\"stajBitis\":\"gg/aa/yyyy\"," +
            "\"stajGunSayisi\":\"\",\"muhendisSayisi\":\"\",\"bolum\":\"\",\"saglikYardimi\":\"\",\"yurtdisi\":\"\",\"isletmeAdi\":\"\",\"isletmeAdresi\":\"\"}. " +
            "adres öğrencinin ikametgâh adresidir (staj yapılan yerin adresi değil). " +
            "isletmeAdi ve isletmeAdresi staj yapılan yerin adı ve adresidir (Adres Bilgisi). saglikYardimi işaretlenmiş tek rakamdır (1-6), işaretli kutu yoksa boş bırak. yurtdisi sadece E ya da H olmalı. Rakamları dikkatli oku.";

        public override Dictionary<string, string> Oku(string dosyaYolu)
        {
            string uzanti = Path.GetExtension(dosyaYolu).ToLowerInvariant();
            string tur = uzanti == ".png" ? "image/png" : "image/jpeg";
            byte[] resim = File.ReadAllBytes(dosyaYolu);
            if (resim.Length > 4_500_000)
            {
                throw new InvalidOperationException("Resim HTR için fazla büyük"); // servis OCR a döner
            }

            // isteği hazırlıyoruz önce resim sonra istek yazısı cevabı sadece json olarak istiyoruz
            var govde = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new object[]
                        {
                            new { inline_data = new { mime_type = tur, data = Convert.ToBase64String(resim) } },
                            new { text = Istek },
                        },
                    },
                },
                generationConfig = new { responseMimeType = "application/json", temperature = 0 },
            };

            using var mesaj = new HttpRequestMessage(HttpMethod.Post, _adres);
            mesaj.Headers.Add("x-goog-api-key", _anahtar);
            mesaj.Content = new StringContent(JsonSerializer.Serialize(govde), Encoding.UTF8, new MediaTypeHeaderValue("application/json"));

            // okuma metodu eşzamanlı olduğu için cevabı bekliyoruz
            using var cevap = Istemci.Send(mesaj);
            string yazi = cevap.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            if (!cevap.IsSuccessStatusCode)
            {
                // nedeni sunucu penceresinde görebilmek için yazdırıyoruz (anahtar yazdırılmaz)
                Console.WriteLine("HTR servisi hata verdi " + (int)cevap.StatusCode + ": " + yazi[..Math.Min(300, yazi.Length)]);
                throw new InvalidOperationException("HTR servisi hata verdi: " + (int)cevap.StatusCode);
            }

            // cevabın içindeki metni alıp ilk { ile son } arasını json olarak okuyoruz
            using var cevapJson = JsonDocument.Parse(yazi);
            string metin = "";
            foreach (var aday in cevapJson.RootElement.GetProperty("candidates").EnumerateArray())
            {
                foreach (var parca in aday.GetProperty("content").GetProperty("parts").EnumerateArray())
                {
                    if (parca.TryGetProperty("text", out var t))
                    {
                        metin += t.GetString();
                    }
                }
                break; // ilk adayı almak yeterli
            }
            int bas = metin.IndexOf('{');
            int son = metin.LastIndexOf('}');
            if (bas < 0 || son <= bas)
            {
                throw new InvalidOperationException("HTR cevabı okunamadı");
            }
            using var alanJson = JsonDocument.Parse(metin.Substring(bas, son - bas + 1));
            var a = alanJson.RootElement;

            // diğer okuyucularla aynı başlıklarla sözlüğe çeviriyoruz böylece Ek16Ayiklayici hiç değişmeden çalışır
            var alanlar = new Dictionary<string, string>
            {
                ["ADI SOYADI"] = Al(a, "adSoyad"),
                ["T.C. KİMLİK NO/ UYRUĞU"] = Al(a, "tcNo") + " / " + Al(a, "uyruk"),
                ["ÖĞRENCİ NUMARASI"] = Al(a, "ogrenciNo"),
                ["DOĞUM TARİHİ"] = Tarih(Al(a, "dogumTarihi")),
                ["ÖĞRETİM YILI"] = Al(a, "ogretimYili"),
                ["E-POSTA ADRESİ /TELEFON NO"] = Al(a, "telefon") + " / " + Al(a, "eposta"),
                ["İKAMETGAH ADRESİ"] = Al(a, "adres"),
                ["Staj Başlama Tarihi"] = Tarih(Al(a, "stajBaslangic")),
                ["Staj Bitiş Tarihi"] = Tarih(Al(a, "stajBitis")),
                ["Staj Gün Sayısı"] = Al(a, "stajGunSayisi"),
                ["Mühendis Sayısı"] = Al(a, "muhendisSayisi"),
                ["BÖLÜMÜ"] = Al(a, "bolum"),
                ["SAĞLIK YARDIM STATÜSÜ"] = Al(a, "saglikYardimi"),
                ["Yurtdışı Stajımı? (E / H)"] = Al(a, "yurtdisi"),
                ["Adı"] = Al(a, "isletmeAdi"), // Ek16Ayiklayici işletme adını bu başlıkla arar
                ["Adres Bilgisi"] = Al(a, "isletmeAdresi"),
            };

            // hiçbir şey okunamadıysa bu Ek-16 değil demektir
            if (alanlar["ADI SOYADI"] == "" && alanlar["ÖĞRENCİ NUMARASI"] == "" && alanlar["İKAMETGAH ADRESİ"] == "")
            {
                throw new InvalidOperationException("Resimde okunabilir Ek-16 alanı bulunamadı");
            }
            // imza kaşe ve onay alanlarını yapay zekaya bırakmıyoruz uydurabilir bu yüzden elle kontrol notu çıkar
            alanlar["ONAY OKUNAMADI"] = "1";
            return alanlar;
        }

        // el yazısında tarih 30/1/2027 ya da 30.01.2027 gibi farklı yazılabilir hepsini gg/aa/yyyy biçimine çeviriyoruz kurallar bu biçimi bekliyor
        private static string Tarih(string yazi)
        {
            var eslesme = System.Text.RegularExpressions.Regex.Match(yazi, @"(\d{1,2})\s*[/.\-]\s*(\d{1,2})\s*[/.\-]\s*(\d{4})");
            if (!eslesme.Success)
            {
                return yazi;
            }
            return eslesme.Groups[1].Value.PadLeft(2, '0') + "/" + eslesme.Groups[2].Value.PadLeft(2, '0') + "/" + eslesme.Groups[3].Value;
        }

        // json alanını yazı olarak alır yoksa boş döner sayı gelirse yazıya çevirir
        private static string Al(JsonElement nesne, string ad)
        {
            if (!nesne.TryGetProperty(ad, out var deger))
            {
                return "";
            }
            return (deger.ValueKind == JsonValueKind.String ? deger.GetString() : deger.ToString())?.Trim() ?? "";
        }
    }
}
