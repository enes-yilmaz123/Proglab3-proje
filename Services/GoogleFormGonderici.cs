using System.Globalization;
using System.Text.Json;
using StajYonetimSistemi.Validation;

namespace StajYonetimSistemi.Services
{
    // Google Form sayfasını okuyup sorularının numaralarını bulur, Ek-17 bilgilerini forma gönderir
    public class GoogleFormGonderici
    {
        private readonly HttpClient _istemci; // internetteki sayfaları çekmek ve veri göndermek için

        // formdaki bir sorunun başlığını ve google'ın o soruya verdiği numarayı tutar
        private record Soru(string Baslik, long EntryId);

        public GoogleFormGonderici(HttpClient istemci) // asp.net kendisi doldurur
        {
            _istemci = istemci;
        }

        // formu açar, soruları bilgilerle eşleştirir, cevapları gönderir ve sonucu döndürür
        public async Task<Sonuc> Gonder(string formUrl, Ek17Bilgi bilgi)
        {
            try
            {
                var sayfa = await _istemci.GetAsync(formUrl); // forms.gle kısa bağlantısı yönlendirilirse HttpClient takip eder
                var sonAdres = sayfa.RequestMessage?.RequestUri; // yönlendirmelerden sonra gelinen asıl adres

                // form açılmadıysa ya da google dışına yönlendirildiyse durduruyoruz
                if (!sayfa.IsSuccessStatusCode || sonAdres == null || sonAdres.Host != "docs.google.com")
                {
                    return new Sonuc(false, "form açılamadı, herkese açık olmayabilir");
                }

                string html = await sayfa.Content.ReadAsStringAsync();
                var sorular = SorulariBul(html);
                if (sorular.Count == 0)
                {
                    return new Sonuc(false, "formdaki sorular okunamadı");
                }

                // her soru için uygun bilgiyi bulup gönderilecek alan listesine ekliyoruz
                var alanlar = new List<KeyValuePair<string, string>>();
                foreach (var soru in sorular)
                {
                    string? deger = DegerBul(soru.Baslik, bilgi);
                    if (deger != null)
                    {
                        alanlar.Add(new KeyValuePair<string, string>("entry." + soru.EntryId, deger));
                    }
                }

                if (alanlar.Count == 0)
                {
                    return new Sonuc(false, "form sorularıyla eşleşen bilgi bulunamadı");
                }

                // gönderme adresi: sayfa adresindeki viewform yerine formResponse yazılır
                string gonderAdresi = sonAdres.GetLeftPart(UriPartial.Path).Replace("/viewform", "/formResponse");
                var cevap = await _istemci.PostAsync(gonderAdresi, new FormUrlEncodedContent(alanlar));

                if (cevap.IsSuccessStatusCode)
                {
                    return new Sonuc(true, "forma gönderildi");
                }
                return new Sonuc(false, "form gönderimi reddedildi");
            }
            catch (HttpRequestException)
            {
                return new Sonuc(false, "forma bağlanılamadı");
            }
        }

        // sayfanın içine gömülü soru listesini okuyup başlık ve numara çiftlerini çıkarır
        private List<Soru> SorulariBul(string html)
        {
            var liste = new List<Soru>();
            try
            {
                const string isaret = "FB_PUBLIC_LOAD_DATA_ = "; // google soru bilgisini sayfada bu değişkene yazıyor
                int bas = html.IndexOf(isaret);
                if (bas < 0)
                {
                    return liste;
                }
                bas += isaret.Length;
                int son = html.IndexOf(";</script>", bas);
                if (son < 0)
                {
                    return liste;
                }

                using var belge = JsonDocument.Parse(html.Substring(bas, son - bas)); // yazıyı json olarak okur
                var maddeler = belge.RootElement[1][1]; // soruların durduğu liste

                foreach (var madde in maddeler.EnumerateArray())
                {
                    // bölüm başlığı gibi cevap alanı olmayan maddeleri atlıyoruz
                    if (madde.GetArrayLength() < 5 || madde[4].ValueKind != JsonValueKind.Array)
                    {
                        continue;
                    }
                    string baslik = madde[1].GetString() ?? "";
                    long entryId = madde[4][0][0].GetInt64();
                    liste.Add(new Soru(baslik, entryId));
                }
            }
            catch (Exception)
            {
                // beklenmeyen bir yapı çıkarsa o ana kadar bulunanları döndürür
            }
            return liste;
        }

        // soru başlığına bakıp hangi bilginin yazılacağını seçer, eşleşme yoksa null döner
        // hocanın açıklamasına göre form sütunları Ek-17 sütunları artı öğrenci no telefon e-posta olduğu için başlıklar Ek-17 başlıklarına göre düşünüldü
        private string? DegerBul(string baslik, Ek17Bilgi bilgi)
        {
            string b = baslik.ToLower(new CultureInfo("tr-TR")); // türkçe kurallarıyla küçük harfe çevir

            if (b.Contains("danışman") || b.Contains("yetkili")) return null; // danışman ve işveren bilgisi bizde yok öğrencinin bilgisiyle karışmasın

            // iletişim bilgileri en başta bakılır çünkü "öğrencinin iletişim numarası" başlığında öğrenci ve numara da geçiyor öğrenci numarası sanılmasın
            if (b.Contains("telefon") || b.Contains("gsm") || b.Contains("cep") || b.Contains("iletişim")) return bilgi.Telefon;
            if (b.Contains("posta") || b.Contains("mail")) return bilgi.Eposta;

            // işletme adı-adresi Ek-17 de tek sütun olduğu için hem ad hem adres geçiyorsa ikisini birleştiririz
            if (b.Contains("işletme") || b.Contains("firma") || b.Contains("kurum") || b.Contains("iş yeri") || b.Contains("işyeri"))
            {
                bool adresVar = b.Contains("adres");
                bool adVar = b.Contains("adı") || b.Contains("isim") || b.Contains("ünvan") || b.Contains("unvan");
                if (adresVar && adVar)
                {
                    return (bilgi.IsletmeAdi + (bilgi.IsletmeAdresi == "" ? "" : " - " + bilgi.IsletmeAdresi)).Trim();
                }
                return adresVar ? bilgi.IsletmeAdresi : bilgi.IsletmeAdi;
            }

            // staj bilgileri
            if (b.Contains("başlangıç") || b.Contains("başlama") || b.Contains("başlayış")) return bilgi.StajBaslangic;
            if (b.Contains("bitiş") || b.Contains("bitme")) return bilgi.StajBitis;
            if (b.Contains("devam")) return string.IsNullOrWhiteSpace(bilgi.DevamEtmedigiGunler) ? "Yok" : bilgi.DevamEtmedigiGunler; // Ek-16 da yok boş gitmesin diye Yok yazıyoruz
            if (b.Contains("gün") && (b.Contains("sayı") || b.Contains("süre"))) return bilgi.StajGunSayisi;
            if (b.Contains("öğretim") || b.Contains("dönem") || b.Contains("yarıyıl")) return bilgi.OgretimYili;
            if (b.Contains("sağlık")) return bilgi.SaglikYardimi;
            if (b.Contains("yurt dışı") || b.Contains("yurtdışı") || b.Contains("yurt dis")) return bilgi.Yurtdisi;
            if (b.Contains("sıra")) return "1"; // Ek-17 deki sıra no tek öğrenci gönderdiğimiz için 1

            // kimlik: Ek-17 de "T.C. No / Uyruğu" tek sütun 99 ile başlıyorsa (yabancı) yanına uyruk da yazılır
            bool tc = b.Contains("tc") || b.Contains("t.c") || b.Contains("kimlik");
            bool uyruk = b.Contains("uyruk");
            if (tc && uyruk)
            {
                return bilgi.TcKimlikNo.StartsWith("99") && bilgi.Uyruk.Trim() != "" ? bilgi.TcKimlikNo + " " + bilgi.Uyruk.Trim() : bilgi.TcKimlikNo;
            }
            if (tc) return bilgi.TcKimlikNo;
            if (uyruk) return bilgi.Uyruk;

            if (b.Contains("öğrenci") && (b.Contains(" no") || b.Contains("numara"))) return bilgi.OgrenciNo;
            if (b.Contains("adres")) return bilgi.Adres;
            if (b.Contains("bölüm")) return bilgi.Bolum;
            if (b.Contains("doğum")) return bilgi.DogumTarihi;

            // ad ve soyad: "Adı Soyadı" birlikte "Adı" ve "Soyadı" ayrı ayrı gelebilir (Ek-17 de ayrı sütunlar)
            if (System.Text.RegularExpressions.Regex.IsMatch(b, @"\bad(ı)?\b.*soyad") || b.Contains("isim")) return bilgi.AdSoyad;
            if (b.Contains("soyad")) return bilgi.Soyadi;
            if (System.Text.RegularExpressions.Regex.IsMatch(b, @"\bad(ı)?\b")) return bilgi.Adi;

            return null;
        }
    }
}