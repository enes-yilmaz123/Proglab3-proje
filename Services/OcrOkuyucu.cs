#if WINDOWS // bu dosya sadece Windows ta derlenir Mac ve Linux ta Windows OCR yok
using System.Runtime.InteropServices.WindowsRuntime; // AsBuffer için
using Windows.Data.Pdf; // taranmış pdf sayfasını resme çevirmek için
using Windows.Globalization; // Language için
using Windows.Graphics.Imaging; // resmi açmak için
using Windows.Media.Ocr; // Windows in kendi OCR motoru
using Windows.Storage; // dosyayı açmak için
using Windows.Storage.Streams; // bellekteki resim akışı için

namespace StajYonetimSistemi.Services
{
    // resimdeki (jpg, png) Ek-16 yazısını OCR ile okuyup başlık ve değer sözlüğü olarak veren sınıf
    public class OcrOkuyucu : BelgeOkuyucu
    // BelgeOkuyucu dan türetiyoruz kalıtım DocxOkuyucu ve PdfOkuyucu ile aynı soyut sınıfı kullanıyor
    {
        // OCR yazıyı tablo olarak değil satır satır ve konumlarıyla verir bu yüzden her satırın yerine bakıp değeri başlığın sağında arıyoruz
        // satırların her parçası bir hücre içindedir yani bir satır ya bir başlıktır ya da bir değerdir
        private class Satir
        {
            public string Metin = "";
            public double Sol, Ust, Sag, Alt; // satırın resimdeki konumu
            public List<(string Metin, double Sol, double Ust, double Sag, double Alt)> Kelimeler = new();
            public bool BaslikMi; // başlık olarak eşleşti mi
            public bool Tuketildi; // bir başlığa ya da başlığın ikinci satırına verildi mi
        }

        // her başlığın sözlükteki adı ve OCR in o başlığın ilk satırını okuyabileceği yazılar
        // aynı başlıktan iki tane varsa (E-posta gibi) listedeki sıraya göre yukarıdan aşağı eşleşir bu yüzden öğrenci başlıkları üstte yazılı
        private static readonly (string Ad, string[] Satirlar)[] Basliklar =
        {
            ("T.C. KİMLİK NO/ UYRUĞU", new[] { "T.C. KİMLİK NO/", "T.C. KİMLİK NO/ UYRUĞU" }),
            ("BÖLÜMÜ", new[] { "BÖLÜMÜ" }),
            ("ADI SOYADI", new[] { "ADI SOYADI" }),
            ("DAHA ÖNCE YAPTIĞI STAJ GÜN SAYISI", new[] { "DAHA ÖNCE", "DAHA ÖNCE YAPTIĞI" }),
            ("DOĞUM TARİHİ", new[] { "DOĞUM TARİHİ" }),
            ("ÖĞRETİM YILI", new[] { "ÖĞRETİM YILI" }),
            ("ÖĞRENCİ NUMARASI", new[] { "ÖĞRENCİ", "ÖĞRENCİ NUMARASI" }),
            ("E-POSTA ADRESİ /TELEFON NO", new[] { "E-POSTA ADRESİ", "E-POSTA ADRESİ /TELEFON NO" }),
            ("İKAMETGAH ADRESİ", new[] { "İKAMETGAH", "İKAMETGAH ADRESİ" }),
            ("SAĞLIK YARDIM STATÜSÜ", new[] { "SAĞLIK YARDIM", "SAĞLIK YARDIM STATÜSÜ" }),
            ("STAJ YAPILAN YERİN", new[] { "STAJ YAPILAN YERİN" }),
            ("Hizmet Alanı", new[] { "Hizmet Alanı" }),
            ("Yurtdışı Stajımı? (E / H)", new[] { "Yurtdışı Stajımı? (E /", "Yurtdışı Stajımı? (E / H)" }),
            ("Staj Başlama Tarihi", new[] { "Staj Başlama Tarihi" }),
            ("Telefon No", new[] { "Telefon No" }),
            ("Staj Bitiş Tarihi", new[] { "Staj Bitiş Tarihi" }),
            ("Fax No", new[] { "Fax No", "Faks No" }),
            ("Staj Gün Sayısı", new[] { "Staj Gün Sayısı" }),
            ("E-Posta Adresi", new[] { "E-Posta Adresi" }),
            ("Hafta Sonu Çalışıyor mu? (E / H)", new[] { "Hafta Sonu Çalışıyor", "Hafta Sonu Çalışılıyor", "Hafta Sonu Çalışıyor mu? (E / H)" }),
            ("Web Adresi", new[] { "Web Adresi" }),
            ("Çalışan Sayısı", new[] { "Çalışan Sayısı" }),
            ("Mühendis Sayısı", new[] { "Mühendis Sayısı" }),
            ("Ücret Alıyor mu? (E / H)", new[] { "Ücret Alıyor mu? (E /", "Ücret Alıyor mu? (E / H)" }),
            ("Adres Bilgisi", new[] { "Adres Bilgisi" }),
            ("İŞVEREN VEYA YETKİLİNİN", new[] { "İŞVEREN VEYA YETKİLİNİN" }),
            ("ÖĞRENCİNİN ONAYI / STAJ DANIŞMANI ONAYI", new[] { "ÖĞRENCİNİN ONAYI / STAJ DANIŞMANI ONAYI" }),
        };

        // bazı başlıklar iki satıra bölünmüş yazılır örnek E-POSTA ADRESİ ve altında /TELEFON NO
        // ikinci satırları da bir başlığa aitmiş gibi ayırıyoruz yoksa başka başlıkla karışırlar
        private static readonly Dictionary<string, string[]> Devamlar = new()
        {
            ["T.C. KİMLİK NO/ UYRUĞU"] = new[] { "UYRUĞU" },
            ["DAHA ÖNCE YAPTIĞI STAJ GÜN SAYISI"] = new[] { "YAPTIĞI STAJ GÜN", "SAYISI" },
            ["ÖĞRENCİ NUMARASI"] = new[] { "NUMARASI" },
            ["E-POSTA ADRESİ /TELEFON NO"] = new[] { "/TELEFON NO", "TELEFON NO" },
            ["İKAMETGAH ADRESİ"] = new[] { "ADRESİ" },
            ["SAĞLIK YARDIM STATÜSÜ"] = new[] { "STATÜSÜ" },
            ["Yurtdışı Stajımı? (E / H)"] = new[] { "H)" },
            ["Hafta Sonu Çalışıyor mu? (E / H)"] = new[] { "mu? (E / H)" },
            ["Ücret Alıyor mu? (E / H)"] = new[] { "H)" },
        };

        // ana sınıftaki Oku metodunu resme göre dolduruyoruz çok biçimlilik
        public override Dictionary<string, string> Oku(string dosyaYolu)
        {
            var ham = HamResmiAl(dosyaYolu);
            var motor = OcrEngine.TryCreateFromLanguage(new Language("tr")) ?? OcrEngine.TryCreateFromUserProfileLanguages();
            if (motor == null)
            {
                throw new InvalidOperationException("Bu bilgisayarda Türkçe OCR dili yüklü değil");
            }

            // fotoğraflar çok farklı olabilir bu yüzden birkaç hazırlık yöntemi deniyoruz hangisi daha çok bilgiyi okursa onu alıyoruz
            var denemeler = new (bool Duzlestir, bool Esikle)[] { (false, true), (false, false), (true, true), (true, false) };
            Dictionary<string, string>? enIyi = null;
            int enIyiPuan = -1;
            var tumSonuclar = new List<Dictionary<string, string>>(); // her yöntemin sonucunu oy vermek için saklıyoruz
            foreach (var (duzlestir, esikle) in denemeler)
            {
                var resim = ResimHazirlayici.Hazirla(ham, duzlestir, esikle, 0);
                resim = TabloCizgileriniSil(resim); // tablo çizgileri yazıya değince OCR harfleri kaçırıyor
                var satirlar = SatirlariOku(motor, resim);
                var sonuc = Ayristir(satirlar, out int puan, out int baslikSayisi);
                if (baslikSayisi >= 3)
                {
                    tumSonuclar.Add(sonuc);
                    if (puan > enIyiPuan)
                    {
                        enIyi = sonuc;
                        enIyiPuan = puan;
                    }
                }
            }

            // hâlâ başlık bulunamadıysa resim yan ya da ters çekilmiş olabilir döndürerek deniyoruz
            for (int donus = 1; donus <= 3 && enIyi == null; donus++)
            {
                foreach (var esikle in new[] { true, false })
                {
                    var resim = ResimHazirlayici.Hazirla(ham, false, esikle, donus);
                    resim = TabloCizgileriniSil(resim);
                    var sonuc = Ayristir(SatirlariOku(motor, resim), out int puan, out int baslikSayisi);
                    if (baslikSayisi >= 3)
                    {
                        tumSonuclar.Add(sonuc);
                        if (puan > enIyiPuan)
                        {
                            enIyi = sonuc;
                            enIyiPuan = puan;
                        }
                    }
                }
            }

            if (enIyi == null)
            {
                // hiçbir yöntemde Ek-16 başlıkları bulunamadı bu Ek-16 değil ya da yazı okunamıyor
                throw new InvalidOperationException("Resimde okunabilir Ek-16 alanı bulunamadı");
            }

            // OCR her okumada tek bir rakamı farklı okuyabilir bu yüzden önemli alanlarda yöntemlerin çoğunluğunun okuduğu değeri alıyoruz
            foreach (var anahtar in OyAlanlari)
            {
                var degerler = tumSonuclar.Select(d => d.GetValueOrDefault(anahtar, "")).Where(v => v != "").ToList();
                if (degerler.Count < 2)
                {
                    continue;
                }
                var kazanan = degerler.GroupBy(v => v).OrderByDescending(g => g.Count()).First();
                string mevcut = enIyi.GetValueOrDefault(anahtar, "");
                int mevcutOy = degerler.Count(v => v == mevcut);
                if (kazanan.Count() > mevcutOy)
                {
                    enIyi[anahtar] = kazanan.Key;
                }
            }
            // adres bazı yöntemlerde son satırı (İlçe/İl) kaçırabiliyor bu yüzden adresi geçerli sayılan ilk yöntemden alıyoruz yoksa en uzun olanı seçiyoruz
            var adresler = tumSonuclar.Select(d => d.GetValueOrDefault("İKAMETGAH ADRESİ", "")).Where(v => v != "").ToList();
            if (adresler.Count > 0)
            {
                var adresKurali = new StajYonetimSistemi.Validation.AdresDogrulayici();
                enIyi["İKAMETGAH ADRESİ"] = adresler.FirstOrDefault(v => adresKurali.Dogrula(v).Gecerli) ?? adresler.OrderByDescending(v => v.Length).First();
            }

            // kısa sayılar (staj gün sayısı gibi) bazı yöntemlerde hiç okunmayabiliyor bir yöntem bile okuduysa onu alıyoruz çoğunluk varsa çoğunluğu
            foreach (var anahtar in new[] { "Staj Gün Sayısı", "Mühendis Sayısı" })
            {
                if (enIyi.GetValueOrDefault(anahtar, "") == "")
                {
                    var bulunan = tumSonuclar.Select(d => d.GetValueOrDefault(anahtar, "")).Where(v => v != "").GroupBy(v => v).OrderByDescending(g => g.Count()).FirstOrDefault();
                    if (bulunan != null)
                    {
                        enIyi[anahtar] = bulunan.Key;
                    }
                }
            }
            return enIyi;
        }

        // oy verilecek alanlar sadece biçimi belli olanlar ad ve adres gibi uzun yazılarda oylama anlamsız
        private static readonly string[] OyAlanlari =
        {
            "T.C. KİMLİK NO/ UYRUĞU", "ÖĞRENCİ NUMARASI", "ÖĞRETİM YILI", "DOĞUM TARİHİ",
            "Staj Başlama Tarihi", "Staj Bitiş Tarihi", "E-POSTA ADRESİ /TELEFON NO",
        };

        // satırları ve konumlarını alıp başlık değer sözlüğüne çevirir puan ise kaç kritik alanın okunduğudur
        private static Dictionary<string, string> Ayristir(List<Satir> satirlar, out int puan, out int baslikSayisi)
        {

            // başlık satırlarını buluyoruz her başlık için en üstteki eşleşen satırı alıyoruz
            var bulunanlar = new List<(string Ad, Satir Satir)>();
            foreach (var (ad, ornekler) in Basliklar)
            {
                Satir? secilen = null;
                foreach (var satir in satirlar.Where(s => !s.Tuketildi).OrderBy(s => s.Ust))
                {
                    if (ornekler.Any(o => Benzer(satir.Metin, o)))
                    {
                        secilen = satir;
                        break; // satırlar yukarıdan aşağı geziliyor ilk eşleşen en üsttekidir
                    }
                }

                if (secilen != null)
                {
                    secilen.BaslikMi = true;
                    secilen.Tuketildi = true; // aynı satır iki başlığa verilmesin
                    bulunanlar.Add((ad, secilen));

                    // başlığın ikinci satırı varsa onu da bu başlığa veriyoruz
                    if (Devamlar.TryGetValue(ad, out var devamYazilari))
                    {
                        double yuk = secilen.Alt - secilen.Ust;
                        foreach (var devam in devamYazilari)
                        {
                            var devamSatir = satirlar.FirstOrDefault(s => !s.Tuketildi
                                && Math.Abs(s.Sol - secilen.Sol) < yuk
                                && s.Ust > secilen.Alt - 2 && s.Ust < secilen.Alt + yuk * 3
                                && Benzer(s.Metin, devam));
                            if (devamSatir != null)
                            {
                                devamSatir.Tuketildi = true; // başlık sayılmaz ama başka başlığa da verilmez
                            }
                        }
                    }
                }
            }

            baslikSayisi = bulunanlar.Count;
            var alanlar = new Dictionary<string, string>();

            foreach (var (ad, baslik) in bulunanlar)
            {
                double yukseklik = baslik.Alt - baslik.Ust; // bir satırın yüksekliği payları buna göre belirliyoruz

                // başlıkla aynı hücredeki satırlar (örneğin ÖĞRENCİ ile altındaki NUMARASI) aynı hizadan başlar
                // değer bu hücrenin sağında başlar
                double hucreSag = satirlar
                    .Where(s => !s.BaslikMi || s == baslik)
                    .Where(s => Math.Abs(s.Sol - baslik.Sol) < yukseklik && s.Ust >= baslik.Ust - 2 && s.Ust < baslik.Alt + yukseklik * 1.5)
                    .Max(s => s.Sag);

                // değerin sağ sınırı aynı hizadaki bir sonraki başlığın başladığı yerdir
                double sagSinir = bulunanlar
                    .Where(b => b.Satir != baslik && Math.Abs((b.Satir.Ust + b.Satir.Alt) / 2 - (baslik.Ust + baslik.Alt) / 2) < yukseklik * 0.8 && b.Satir.Sol > baslik.Sag)
                    .Select(b => b.Satir.Sol)
                    .DefaultIfEmpty(double.MaxValue)
                    .Min();

                // değerin alt sınırı aynı sütundaki bir sonraki başlıktır yoksa dört satır payı veriyoruz
                double altSinir = bulunanlar
                    .Where(b => b.Satir != baslik && Math.Abs(b.Satir.Sol - baslik.Sol) < yukseklik * 1.5 && b.Satir.Ust > baslik.Alt - 2)
                    .Select(b => b.Satir.Ust)
                    .DefaultIfEmpty(baslik.Alt + yukseklik * 4)
                    .Min();

                // sınırların içine düşen kelimeler bu başlığın değeridir
                var kelimeler = satirlar
                    .Where(s => !s.BaslikMi)
                    .SelectMany(s => s.Kelimeler)
                    .Where(k => k.Sol >= hucreSag - 2 && k.Sag <= sagSinir + 2 && (k.Ust + k.Alt) / 2 >= baslik.Ust - yukseklik * 0.5 && (k.Ust + k.Alt) / 2 < altSinir)
                    .OrderBy(k => Math.Round(k.Ust / (yukseklik * 0.6))) // aynı satırdaki kelimeler yan yana gelsin
                    .ThenBy(k => k.Sol)
                    .Select(k => k.Metin);

                if (!alanlar.ContainsKey(ad))
                {
                    alanlar[ad] = string.Join(" ", kelimeler).Trim();
                }
            }

            puan = KesinBilgileriDuzelt(satirlar, alanlar);
            return alanlar;
        }

        // başlıklarda geçen kelimeler isim olamaz bunları eleriz
        private static readonly HashSet<string> BaslikKelimeleri = new(
            Basliklar.SelectMany(b => b.Satirlar).Concat(Devamlar.SelectMany(d => d.Value))
                .Concat(new[] { "YAZILIM", "MÜHENDİSLİĞİ", "KOCAELİ", "ÜNİVERSİTESİ", "FAKÜLTESİ", "DEKANLIĞI", "STAJ", "FORMU", "ÖĞRENCİNİN", "T.C" })
                .SelectMany(x => x.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Select(Sadelestir));

        // tc numarasının altında ve aynı sütunda duran büyük harfli kelimeler ad soyaddır
        private static string? AdSoyadBul(List<Satir> satirlar)
        {
            var tcKelime = satirlar.SelectMany(s => s.Kelimeler)
                .Where(k => System.Text.RegularExpressions.Regex.IsMatch(RakamDuzelt(k.Metin), @"^\d{11}$"))
                .Cast<(string Metin, double Sol, double Ust, double Sag, double Alt)?>().FirstOrDefault();
            if (tcKelime == null)
            {
                return null;
            }
            var tc = tcKelime.Value;
            double h = tc.Alt - tc.Ust;

            // değer hücresinin sağ sınırı sağdaki sütunun başlığıdır örneğin BÖLÜMÜ böylece yandaki hücrenin yazıları karışmaz
            double sagSinir = SagSutunBasligi(satirlar, tc.Sol, tc.Ust, tc.Alt + h * 5, h);

            var adaylar = satirlar.SelectMany(s => s.Kelimeler)
                .Where(k => k.Ust > tc.Alt - h * 0.3 && k.Ust < tc.Alt + h * 5
                         && k.Sol > tc.Sol - h * 2 && k.Sol < sagSinir - 2
                         && k.Metin.Length >= 2 && k.Metin.All(c => char.IsLetter(c) && (char.IsUpper(c) || c == 'İ'))
                         && !BaslikKelimeleri.Contains(Sadelestir(k.Metin)))
                .OrderBy(k => k.Ust).ThenBy(k => k.Sol).ToList();
            if (adaylar.Count == 0)
            {
                return null;
            }
            // dar hücrede ad soyad alt satıra taşabilir bu yüzden ard arda gelen satırları alıyoruz bir satırdan sonra boşluk varsa duruyoruz
            var ad = new List<string>();
            double oncekiUst = adaylar[0].Ust;
            foreach (var satirGrubu in adaylar.GroupBy(k => Math.Round((k.Ust - adaylar[0].Ust) / (h * 0.8))).OrderBy(g => g.Key))
            {
                double grupUst = satirGrubu.Min(k => k.Ust);
                if (grupUst - oncekiUst > h * 2.2)
                {
                    break; // araya boşluk girdi bu yazı başka bir hücreden
                }
                oncekiUst = grupUst;
                ad.AddRange(satirGrubu.OrderBy(k => k.Sol).Select(k => k.Metin));
            }
            return string.Join(" ", ad.Take(4));
        }

        // verilen hücrenin sağındaki ilk başlığın sol kenarını verir yoksa çok büyük bir sayı döner
        private static double SagSutunBasligi(List<Satir> satirlar, double hucreSol, double ust, double alt, double h)
        {
            return satirlar
                .Where(s => s.BaslikMi && s.Sol > hucreSol + h * 3 && s.Ust >= ust - h * 2 && s.Ust < alt)
                .Select(s => s.Sol)
                .DefaultIfEmpty(hucreSol + h * 11)
                .Min();
        }

        // öğrenci numarasının hemen altındaki hücre ikametgah adresidir o bölgedeki kelimeleri sırayla birleştiririz
        private static string? AdresBul(List<Satir> satirlar)
        {
            var no = satirlar.SelectMany(s => s.Kelimeler)
                .Where(k => System.Text.RegularExpressions.Regex.IsMatch(RakamDuzelt(k.Metin), @"^\d{9}$"))
                .Cast<(string Metin, double Sol, double Ust, double Sag, double Alt)?>().FirstOrDefault();
            if (no == null)
            {
                return null;
            }
            var n = no.Value;
            double h = n.Alt - n.Ust;

            // adres hücresinin sağ sınırı sağdaki sütunun başlığıdır örneğin SAĞLIK YARDIM STATÜSÜ yazıları adrese karışmasın
            double sagSinir = SagSutunBasligi(satirlar, n.Sol, n.Ust, n.Alt + h * 8, h);

            // adres uzun olunca hücrede beş altı satıra yayılabilir alt sınır adresin altındaki ilk başlıktır (STAJ YAPILAN YERİN) yoksa 14 satır payı
            double altSinir = satirlar
                .Where(x => x.BaslikMi && x.Ust > n.Alt + h * 2 && x.Sag > n.Sol && x.Sol < sagSinir)
                .Select(x => x.Ust)
                .DefaultIfEmpty(n.Alt + h * 14)
                .Min();

            var kelimeler = satirlar.SelectMany(s => s.Kelimeler)
                .Where(k => k.Ust > n.Alt - h * 0.1 && k.Ust < altSinir - 2
                         && k.Sol > n.Sol - h * 2 && k.Sol < sagSinir - 2)
                .OrderBy(k => Math.Round(k.Ust / (h * 0.8))).ThenBy(k => k.Sol).Select(k => k.Metin).ToList();
            if (kelimeler.Count < 3)
            {
                return null;
            }
            return string.Join(" ", kelimeler);
        }

        // rakam olması kesin olan kısa parçalardaki (telefon grubu gün ay yıl) harfleri rakama çevirir
        private static string KisaRakam(string parca)
        {
            return new string(parca.Select(c => c switch { 'O' or 'o' => '0', 'I' or 'l' or 'i' or '|' => '1', 'S' => '5', 'B' => '8', _ => c }).ToArray());
        }

        // OCR in karıştırdığı harfleri rakama çevirir sadece uzun ve çoğu rakam olan kelimelerde yapıyoruz
        private static string RakamDuzelt(string kelime)
        {
            if (kelime.Length < 8)
            {
                return kelime;
            }
            int rakamBenzeri = kelime.Count(c => char.IsDigit(c) || "OoIl|SBZ".Contains(c));
            if (rakamBenzeri < kelime.Length * 0.8 || !kelime.Any(char.IsDigit))
            {
                return kelime;
            }
            var sb = new System.Text.StringBuilder();
            foreach (char c in kelime)
            {
                sb.Append(c switch { 'O' or 'o' => '0', 'I' or 'l' or '|' => '1', 'S' => '5', 'B' => '8', 'Z' => '2', _ => c });
            }
            return sb.ToString();
        }

        // tc no öğrenci no telefon e-posta öğretim yılı ve tarihler biçimleri belli olduğu için tablodaki yerine bakmadan yazıdan arıyoruz
        // dönüş değeri kaç tanesinin bulunduğu
        private static int KesinBilgileriDuzelt(List<Satir> satirlar, Dictionary<string, string> alanlar)
        {
            int puan = 0;
            var sirali = satirlar.OrderBy(s => s.Ust).ThenBy(s => s.Sol).ToList();
            var metinler = sirali.Select(s => string.Join(" ", s.Kelimeler.Select(k => RakamDuzelt(k.Metin)))).ToList();

            // tc kimlik 11 haneli
            foreach (var m in metinler)
            {
                var e = System.Text.RegularExpressions.Regex.Match(m, @"(?<!\d)\d{11}(?!\d)");
                if (e.Success)
                {
                    string eski = alanlar.GetValueOrDefault("T.C. KİMLİK NO/ UYRUĞU", "");
                    string uyruk = eski.Contains('/') ? eski.Substring(eski.IndexOf('/') + 1).Trim() : "";
                    if (uyruk.Any(char.IsDigit)) uyruk = ""; // uyruğun yanına tarih karışmışsa atıyoruz
                    alanlar["T.C. KİMLİK NO/ UYRUĞU"] = e.Value + " / " + (uyruk.Length > 0 ? uyruk : "T.C.");
                    puan++;
                    break;
                }
            }

            // öğrenci numarası 9 haneli
            foreach (var m in metinler)
            {
                var e = System.Text.RegularExpressions.Regex.Match(m, @"(?<!\d)\d{9}(?!\d)");
                if (e.Success)
                {
                    alanlar["ÖĞRENCİ NUMARASI"] = e.Value;
                    puan++;
                    break;
                }
            }

            // öğretim yılı
            foreach (var m in metinler)
            {
                var e = System.Text.RegularExpressions.Regex.Match(m, @"(\d{4})\s*[/\-]\s*(\d{4})\s*(G[uü]z|Bahar)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (e.Success)
                {
                    string donem = e.Groups[3].Value.ToLower().StartsWith("g") ? "Güz" : "Bahar";
                    alanlar["ÖĞRETİM YILI"] = e.Groups[1].Value + "/" + e.Groups[2].Value + " " + donem;
                    puan++;
                    break;
                }
            }

            // telefon ve e-posta öğrencinin olanı belgede ilk geçen telefondur
            // e-posta ise o telefonun hemen yanındaki satırlarda aranır yoksa işyerinin e-postasını almış oluruz
            string telefon = "", eposta = "";
            double telefonUst = 0, satirYuksekligi = 0;
            // işyeri bölümü STAJ YAPILAN YERİN başlığıyla başlar bunun altındaki telefon işyerinindir öğrencinin değildir
            double isyeriUst = sirali.Where(x => Benzer(x.Metin, "STAJ YAPILAN YERİN")).Select(x => x.Ust).DefaultIfEmpty(double.MaxValue).Min();
            for (int i = 0; i < sirali.Count && telefon == ""; i++)
            {
                var t = System.Text.RegularExpressions.Regex.Match(metinler[i], @"\+?\s*90\s*([0-9OoIliSB|]{3})\s*([0-9OoIliSB|]{3})\s*([0-9OoIliSB|]{2})\s*([0-9OoIliSB|]{2})");
                if (t.Success && sirali[i].Ust < isyeriUst)
                {
                    // telefondaki rakam yerine okunmuş harfleri düzeltiyoruz
                    telefon = "+90 " + KisaRakam(t.Groups[1].Value) + " " + KisaRakam(t.Groups[2].Value) + " " + KisaRakam(t.Groups[3].Value) + " " + KisaRakam(t.Groups[4].Value);
                    telefonUst = sirali[i].Ust;
                    satirYuksekligi = sirali[i].Alt - sirali[i].Ust;
                }
            }
            for (int i = 0; i < sirali.Count; i++)
            {
                var p = System.Text.RegularExpressions.Regex.Match(metinler[i], @"[\w.+\-]+@[\w\-]+(\.[\w\-]+)+");
                if (!p.Success)
                {
                    continue;
                }
                bool yakin = telefon != "" && Math.Abs(sirali[i].Ust - telefonUst) < satirYuksekligi * 3;
                if (yakin)
                {
                    eposta = p.Value;
                    break;
                }
            }
            if (telefon != "" || eposta != "")
            {
                alanlar["E-POSTA ADRESİ /TELEFON NO"] = telefon + " / " + eposta;
                if (telefon != "") puan++;
                if (eposta != "") puan++;
            }

            // tarihler doğum tarihi geçmişte staj tarihleri yakın yıllarda olur ilk staj ikincisi bitiştir
            var tarihler = new List<DateTime>();
            foreach (var m in metinler)
            {
                foreach (System.Text.RegularExpressions.Match e in System.Text.RegularExpressions.Regex.Matches(m, @"(?<![0-9A-Za-z])([0-9OoIlS]{2})\s*[/.\-]\s*([0-9OoIlS]{2})\s*[/.\-]\s*([0-9OoIlS]{4})(?![0-9A-Za-z])"))
                {
                    if (DateTime.TryParseExact(KisaRakam(e.Groups[1].Value) + "/" + KisaRakam(e.Groups[2].Value) + "/" + KisaRakam(e.Groups[3].Value), "dd/MM/yyyy",
                        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var t))
                    {
                        tarihler.Add(t);
                    }
                }
            }
            var dogum = tarihler.Where(t => t.Year < 2015).Cast<DateTime?>().FirstOrDefault();
            var stajlar = tarihler.Where(t => t.Year >= 2015).ToList();
            if (dogum != null)
            {
                alanlar["DOĞUM TARİHİ"] = dogum.Value.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
                puan++;
            }
            if (stajlar.Count >= 2)
            {
                alanlar["Staj Başlama Tarihi"] = stajlar[0].ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
                alanlar["Staj Bitiş Tarihi"] = stajlar[1].ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
                puan += 2;
            }

            // adres öğrenci numarasının altındaki hücre
            string? adresBulunan = AdresBul(satirlar);
            if (adresBulunan != null)
            {
                alanlar["İKAMETGAH ADRESİ"] = adresBulunan;
            }

            // ad soyad tc numarasının hemen altındaki hücrededir büyük harfli ve başlıklarda olmayan kelimeleri arıyoruz
            string? adBulunan = AdSoyadBul(satirlar);
            if (adBulunan != null)
            {
                alanlar["ADI SOYADI"] = adBulunan;
            }
            else if (alanlar.TryGetValue("ADI SOYADI", out var ad))
            {
                // bulunamazsa tablodan gelen değerdeki rakam ve bozuk parçaları atıyoruz
                var temiz = ad.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Where(k => k.Length >= 2 && k.All(c => char.IsLetter(c) && (char.IsUpper(c) || c == 'İ')) && !BaslikKelimeleri.Contains(Sadelestir(k))).Take(4);
                alanlar["ADI SOYADI"] = string.Join(" ", temiz);
            }

            return puan;
        }

        // dosyayı açıp ham resim olarak verir pdf ise ilk sayfasını resme çevirir taranmış pdf ler için
        private static SoftwareBitmap HamResmiAl(string dosyaYolu)
        {
            var dosya = StorageFile.GetFileFromPathAsync(Path.GetFullPath(dosyaYolu)).AsTask().GetAwaiter().GetResult();
            IRandomAccessStream akis;
            if (Path.GetExtension(dosyaYolu).ToLowerInvariant() == ".pdf")
            {
                var pdf = PdfDocument.LoadFromFileAsync(dosya).AsTask().GetAwaiter().GetResult();
                using var sayfa = pdf.GetPage(0);
                akis = new InMemoryRandomAccessStream();
                var secenekler = new PdfPageRenderOptions { DestinationWidth = 1500 }; // yükseklik oranla kendisi ayarlanır
                sayfa.RenderToStreamAsync(akis, secenekler).AsTask().GetAwaiter().GetResult();
            }
            else
            {
                akis = dosya.OpenReadAsync().AsTask().GetAwaiter().GetResult();
            }

            using (akis)
            {
                var cozucu = BitmapDecoder.CreateAsync(akis).AsTask().GetAwaiter().GetResult();
                if (Math.Min(cozucu.PixelWidth, cozucu.PixelHeight) < 600)
                {
                    throw new InvalidOperationException("Resim çok küçük, daha net ve büyük bir görüntü yükleyin");
                }
                return cozucu.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
                    new BitmapTransform(), ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage).AsTask().GetAwaiter().GetResult();
            }
        }

        // resmi Windows OCR ile okur satırları konumlarıyla döndürür
        private static List<Satir> SatirlariOku(OcrEngine motor, SoftwareBitmap resim)
        {
            var sonuc = motor.RecognizeAsync(resim).AsTask().GetAwaiter().GetResult();

            var liste = new List<Satir>();
            foreach (var l in sonuc.Lines)
            {
                var satir = new Satir { Metin = l.Text };
                foreach (var w in l.Words)
                {
                    var r = w.BoundingRect;
                    satir.Kelimeler.Add((w.Text, r.Left, r.Top, r.Right, r.Bottom));
                }
                if (satir.Kelimeler.Count == 0)
                {
                    continue;
                }
                satir.Sol = satir.Kelimeler.Min(k => k.Sol);
                satir.Ust = satir.Kelimeler.Min(k => k.Ust);
                satir.Sag = satir.Kelimeler.Max(k => k.Sag);
                satir.Alt = satir.Kelimeler.Max(k => k.Alt);
                liste.Add(satir);
            }
            return liste;
        }

        // resimdeki uzun yatay ve dikey koyu çizgileri (tablo kenarları) beyaza boyar yazı harfleri kısa olduğu için silinmez
        private static SoftwareBitmap TabloCizgileriniSil(SoftwareBitmap resim)
        {
            int en = resim.PixelWidth;
            int boy = resim.PixelHeight;
            var px = new byte[en * boy * 4]; // her piksel mavi yeşil kırmızı ve saydamlık olmak üzere 4 bayt
            resim.CopyToBuffer(px.AsBuffer());

            // koyu pikselleri işaretliyoruz
            var koyu = new bool[en * boy];
            for (int i = 0; i < en * boy; i++)
            {
                double parlaklik = 0.114 * px[i * 4] + 0.587 * px[i * 4 + 1] + 0.299 * px[i * 4 + 2];
                koyu[i] = parlaklik < 150;
            }

            int enAzYatay = en / 16; // bundan uzun kesintisiz yatay koyu çizgi harf olamaz
            int enAzDikey = boy / 28; // bundan uzun kesintisiz dikey koyu çizgi de harf olamaz

            var sil = new bool[en * boy];
            for (int y = 0; y < boy; y++) // yatay çizgiler
            {
                int baslangic = 0;
                for (int x = 0; x <= en; x++)
                {
                    bool kd = x < en && koyu[y * en + x];
                    if (!kd)
                    {
                        if (x - baslangic >= enAzYatay)
                        {
                            for (int k = baslangic; k < x; k++) sil[y * en + k] = true;
                        }
                        baslangic = x + 1;
                    }
                }
            }
            for (int x = 0; x < en; x++) // dikey çizgiler
            {
                int baslangic = 0;
                for (int y = 0; y <= boy; y++)
                {
                    bool kd = y < boy && koyu[y * en + x];
                    if (!kd)
                    {
                        if (y - baslangic >= enAzDikey)
                        {
                            for (int k = baslangic; k < y; k++) sil[k * en + x] = true;
                        }
                        baslangic = y + 1;
                    }
                }
            }

            for (int i = 0; i < en * boy; i++)
            {
                if (sil[i])
                {
                    px[i * 4] = px[i * 4 + 1] = px[i * 4 + 2] = 255; // beyaza boyuyoruz
                }
            }

            return SoftwareBitmap.CreateCopyFromBuffer(px.AsBuffer(), BitmapPixelFormat.Bgra8, en, boy, BitmapAlphaMode.Premultiplied);
        }

        // iki yazıyı harf boşluk ve Türkçe karakter farkı gözetmeden karşılaştırır OCR küçük hataları yapabilir
        private static bool Benzer(string a, string b)
        {
            string x = Sadelestir(a);
            string y = Sadelestir(b);
            if (x.Length == 0 || y.Length == 0)
            {
                return false;
            }
            int izin = Math.Max(0, y.Length / 5); // uzun yazıda küçük hataya izin veriyoruz kısa yazıda vermiyoruz
            return Uzaklik(x, y) <= izin;
        }

        // sadece harf ve rakamları küçük harf ve Türkçe karaktersiz bırakır
        private static string Sadelestir(string metin)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char c in metin)
            {
                switch (c)
                {
                    case 'ç': case 'Ç': sb.Append('c'); break;
                    case 'ğ': case 'Ğ': sb.Append('g'); break;
                    case 'ı': case 'İ': case 'I': case 'i': sb.Append('i'); break;
                    case 'ö': case 'Ö': sb.Append('o'); break;
                    case 'ş': case 'Ş': sb.Append('s'); break;
                    case 'ü': case 'Ü': sb.Append('u'); break;
                    default:
                        if (char.IsLetterOrDigit(c))
                        {
                            sb.Append(char.ToLowerInvariant(c));
                        }
                        break;
                }
            }
            return sb.ToString();
        }

        // iki yazının kaç harf değişince birbirine dönüştüğünü bulur
        private static int Uzaklik(string a, string b)
        {
            var onceki = Enumerable.Range(0, b.Length + 1).ToArray();
            for (int i = 1; i <= a.Length; i++)
            {
                var simdiki = new int[b.Length + 1];
                simdiki[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int maliyet = a[i - 1] == b[j - 1] ? 0 : 1;
                    simdiki[j] = Math.Min(Math.Min(simdiki[j - 1] + 1, onceki[j] + 1), onceki[j - 1] + maliyet);
                }
                onceki = simdiki;
            }
            return onceki[b.Length];
        }
    }
}
#else
// Windows dışındaki sistemlerde (Mac Linux) OCR çalışmaz ama proje yine de derlensin diye boş bir OcrOkuyucu bırakıyoruz
namespace StajYonetimSistemi.Services
{
    public class OcrOkuyucu : BelgeOkuyucu
    {
        public override Dictionary<string, string> Oku(string dosyaYolu)
        {
            throw new InvalidOperationException("Resimden okuma (OCR) sadece Windows ta çalışıyor");
        }
    }
}
#endif
