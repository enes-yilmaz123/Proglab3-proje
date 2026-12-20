using System.Text; // StringBuilder için
using UglyToad.PdfPig; // pdf dosyasını açmak için

namespace StajYonetimSistemi.Services
{
    // pdf belgesindeki yazıyı okuyup başlık ve değer sözlüğü olarak veren sınıf
    public class PdfOkuyucu : BelgeOkuyucu
    // BelgeOkuyucu dan türetiyoruz kalıtım DocxOkuyucu ile aynı soyut sınıfı kullanıyor
    {
        // Ek-16 formundaki başlıklar pdf düz yazı olarak okunduğu için değerin nerede başlayıp bittiğini bu listeyle anlıyoruz
        // Adı gibi kısa başlıkları koymadık çünkü Adıyaman gibi adres yazılarının içinde de geçebilir
        private static readonly string[] Basliklar =
        {
            "T.C. KİMLİK NO/ UYRUĞU", "BÖLÜMÜ", "ADI SOYADI", "DAHA ÖNCE YAPTIĞI STAJ GÜN SAYISI",
            "DOĞUM TARİHİ", "ÖĞRETİM YILI", "ÖĞRENCİ NUMARASI", "E-POSTA ADRESİ /TELEFON NO",
            "İKAMETGAH ADRESİ", "SAĞLIK YARDIM STATÜSÜ",
            "STAJ YAPILAN YERİN", "Yurtdışı Stajımı? (E / H)", "Hizmet Alanı", "Staj Başlama Tarihi",
            "Telefon No", "Staj Bitiş Tarihi", "Fax No", "Faks No", "Staj Gün Sayısı", "E-Posta Adresi",
            "Hafta Sonu Çalışıyor mu? (E / H)", "Hafta Sonu Çalışılıyor mu? (E / H)", "Web Adresi", "Çalışan Sayısı", "Mühendis Sayısı",
            "Ücret Alıyor mu? (E / H)", "Adres Bilgisi",
            "İŞVEREN VEYA YETKİLİNİN", "Görev / Unvanı", "İmza / Kaşe", "E-Posta adresi",
            "ÖĞRENCİNİN ONAYI / STAJ DANIŞMANI ONAYI",
        };

        // ana sınıftaki Oku metodunu pdf e göre dolduruyoruz çok biçimlilik
        public override Dictionary<string, string> Oku(string dosyaYolu)
        {
            var alanlar = new Dictionary<string, string>(); // başlık ve değer çiftleri burada tutulur

            string metin;
            var onay = new OnayBilgisi(); // imza kaşe ve onay kutularının içindekiler sayfa üzerindeki konumlarına bakılarak bulunur
            using (var pdf = PdfDocument.Open(dosyaYolu)) // pdf dosyasını açıyoruz using ile işi bitince kapanır
            {
                metin = string.Join(" ", pdf.GetPages().Select(sayfa => sayfa.Text)); // bütün sayfaların yazısını tek yazıda birleştiriyoruz
                foreach (var sayfa in pdf.GetPages())
                {
                    if (OnayAlaniniBul(sayfa, onay))
                    {
                        break; // işveren ve onay bölümünü bulduğumuz sayfada duruyoruz
                    }
                }
            }

            // gerçek şablonda İKAMETGÂH yazıyor Â harfini A ya çeviriyoruz harf sayısı değişmediği için yerler bozulmaz
            metin = metin.Replace('Â', 'A').Replace('â', 'a');

            // aramayı boşluksuz yazıda yapıyoruz böylece NO/ UYRUĞU ile NO/UYRUĞU aynı sayılır
            // yerler listesi boşluksuz yazıdaki her harfin asıl yazıdaki yerini tutar değeri sonra asıl yazıdan alacağız
            var duz = new StringBuilder();
            var yerler = new List<int>();
            for (int i = 0; i < metin.Length; i++)
            {
                if (!char.IsWhiteSpace(metin[i]))
                {
                    duz.Append(metin[i]);
                    yerler.Add(i);
                }
            }
            string duzMetin = duz.ToString();

            // başlıklarında boşluklarını atıyoruz çünkü aramayı boşluksuz yazıda yapıyoruz
            var duzBasliklar = Basliklar.Select(b => string.Concat(b.Where(c => !char.IsWhiteSpace(c)))).ToArray();

            // başlıkların metindeki yerlerini sırayla buluyoruz
            var bulunanlar = new List<(int Yer, int Uzunluk, string Baslik)>();
            int konum = 0; // aramaya nereden devam edeceğimizi tutar

            while (true)
            {
                int enYakin = -1; // konumdan sonra ilk gelen başlığın yeri
                int enIndeks = -1;

                for (int b = 0; b < duzBasliklar.Length; b++)
                {
                    int yer = duzMetin.IndexOf(duzBasliklar[b], konum, StringComparison.Ordinal);
                    if (yer < 0)
                    {
                        continue; // bu başlık bundan sonra hiç geçmiyor
                    }

                    // daha öne denk gelen başlığı seçiyoruz aynı yerde başlıyorsa uzun olanı
                    if (enYakin == -1 || yer < enYakin || (yer == enYakin && duzBasliklar[b].Length > duzBasliklar[enIndeks].Length))
                    {
                        enYakin = yer;
                        enIndeks = b;
                    }
                }

                if (enYakin == -1)
                {
                    break; // başka başlık kalmadı
                }

                bulunanlar.Add((enYakin, duzBasliklar[enIndeks].Length, Basliklar[enIndeks]));
                konum = enYakin + duzBasliklar[enIndeks].Length; // bir sonraki başlığı bunun bittiği yerden sonra arıyoruz
            }

            if (bulunanlar.Count == 0)
            {
                // hiç başlık yoksa bu Ek-16 değil ya da yazı okunamıyor taranmış resim olabilir
                throw new InvalidOperationException("PDF içinde okunabilir Ek-16 alanı bulunamadı");
            }

            // her başlığın değeri kendisi ile bir sonraki başlık arasındaki yazıdır asıl yazıdan alıyoruz ki boşluklar korunsun
            for (int i = 0; i < bulunanlar.Count; i++)
            {
                int duzSon = bulunanlar[i].Yer + bulunanlar[i].Uzunluk - 1; // başlığın son harfinin boşluksuz yazıdaki yeri
                int degerBaslangic = yerler[duzSon] + 1; // asıl yazıda o harften hemen sonrası

                int degerBitis = i + 1 < bulunanlar.Count ? yerler[bulunanlar[i + 1].Yer] : metin.Length; // sonuncunun değeri yazının sonuna kadar

                alanlar[bulunanlar[i].Baslik] = metin.Substring(degerBaslangic, degerBitis - degerBaslangic).Trim();
            }

            // konumdan bulduğumuz değerleri sözlüğe koyuyoruz bulunamadıysa eski düz yazı yöntemi kalır
            if (onay.Bulundu)
            {
                alanlar["İmza / Kaşe"] = onay.IsverenImza;
                alanlar["ÖĞRENCİ ONAY DEĞERİ"] = onay.Ogrenci;
                alanlar["DANIŞMAN ONAY DEĞERİ"] = onay.Danisman;
            }
            else
            {
                alanlar["ONAY OKUNAMADI"] = "1"; // konumlar bulunamadıysa yanlış hata vermemek için elle kontrole bırakıyoruz
            }

            return alanlar;
        }
            // konumdan bulunan değerleri taşımak için küçük sınıf
        private class OnayBilgisi
        {
            public bool Bulundu = false;
            public string IsverenImza = "";
            public string Ogrenci = "";
            public string Danisman = "";
        }

        // kelimeyi büyük harfe çevirip karşılaştırmaya hazırlıyoruz
        private static string Buyuk(string yazi)
        {
            return yazi.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
        }

        // sayfadaki İŞVEREN başlığı İmza / Kaşe yazısı ve ONAYI başlıklarının yerini bulup
        // o alanların içine düşen yazı ve resimlere bakar logo gibi sayfa başındaki resimler bu alanların dışında kaldığı için karışmaz
        private bool OnayAlaniniBul(UglyToad.PdfPig.Content.Page sayfa, OnayBilgisi onay)
        {
            var kelimeler = sayfa.GetWords().ToList();

            // İŞVEREN başlığı sayfada yoksa bu sayfada Ek-16 işveren bölümü yok
            var isveren = kelimeler.FirstOrDefault(k => Buyuk(k.Text).StartsWith("İŞVEREN"));
            if (isveren == null)
            {
                return false;
            }

            // işverenin altındaki ilk ONAYI kelimesi öğrenci onay başlığıdır sayfada iki tane ONAYI var
            var onayBasliklari = kelimeler.Where(k => Buyuk(k.Text).StartsWith("ONAYI") && k.BoundingBox.Top < isveren.BoundingBox.Bottom)
                                          .OrderByDescending(k => k.BoundingBox.Top).ToList();
            if (onayBasliklari.Count == 0)
            {
                return false;
            }
            double onayUst = onayBasliklari.Max(k => k.BoundingBox.Top);
            double onayAlt = onayBasliklari.Min(k => k.BoundingBox.Bottom);

            // İmza / Kaşe yazısının sol kenarını buluyoruz imza alanı o yazıdan sağa doğru uzanır
            var kase = kelimeler.FirstOrDefault(k => Buyuk(k.Text).StartsWith("KAŞE") && k.BoundingBox.Top < isveren.BoundingBox.Bottom && k.BoundingBox.Bottom > onayUst);
            if (kase == null)
            {
                return false;
            }
            // gerçek şablonda İmza / Kaşe kutusu sayfanın sağ yarısındadır alttaki alanlarla alt alta duruyorsa düzen farklıdır
            // yanlış sonuç vermemek için bu belgeyi elle kontrole bırakıyoruz
            if (kase.BoundingBox.Left < sayfa.Width * 0.4)
            {
                return false;
            }
            var imzaYazisi = kelimeler.Where(k => Buyuk(k.Text).StartsWith("İMZA") && Math.Abs(k.BoundingBox.Top - kase.BoundingBox.Top) < 3 && k.BoundingBox.Left < kase.BoundingBox.Left)
                                      .OrderByDescending(k => k.BoundingBox.Left).FirstOrDefault();
            double imzaSol = (imzaYazisi != null ? imzaYazisi.BoundingBox.Left : kase.BoundingBox.Left) - 5;

            // ÖNEMLİ NOT yazısı onay kutularının bittiği yeri gösterir yoksa başlıktan 120 puan aşağıya bakıyoruz
            var onemli = kelimeler.FirstOrDefault(k => Buyuk(k.Text).StartsWith("ÖNEMLİ") && k.BoundingBox.Top < onayAlt);
            double onayTaban = onemli != null ? onemli.BoundingBox.Top : onayAlt - 120;

            double ortaX = sayfa.Width * 0.517; // sol kutu öğrenci sağ kutu danışman

            // işveren imza kutusu: İŞVEREN başlığının altı ile ONAYI başlığının üstü arası ve imza yazısından sağı
            string imzaYazi = "";
            foreach (var k in kelimeler)
            {
                double y = (k.BoundingBox.Top + k.BoundingBox.Bottom) / 2;
                double x = (k.BoundingBox.Left + k.BoundingBox.Right) / 2;
                if (x < imzaSol || y > isveren.BoundingBox.Bottom || y < onayUst)
                {
                    continue; // kutunun dışında
                }
                string t = Buyuk(k.Text);
                if (t == "İMZA" || t == "/" || t == "KAŞE")
                {
                    continue; // hazır yazılan İmza / Kaşe başlığını saymıyoruz
                }
                imzaYazi += " " + k.Text;
            }
            bool imzaResim = sayfa.GetImages().Any(r => ResimKutuda(r, imzaSol, sayfa.Width, onayUst, isveren.BoundingBox.Bottom));
            onay.IsverenImza = (imzaYazi.Trim() + (imzaResim ? " [RESİM]" : "")).Trim();

            // öğrenci ve danışman kutuları: ONAYI başlığının altı ile ÖNEMLİ NOT arası sol ve sağ yarı
            var solYazi = new System.Text.StringBuilder();
            var sagYazi = new System.Text.StringBuilder();
            foreach (var k in kelimeler)
            {
                double y = (k.BoundingBox.Top + k.BoundingBox.Bottom) / 2;
                double x = (k.BoundingBox.Left + k.BoundingBox.Right) / 2;
                if (y > onayAlt || y < onayTaban)
                {
                    continue;
                }
                (x < ortaX ? solYazi : sagYazi).Append(' ').Append(k.Text);
            }
            bool solResim = sayfa.GetImages().Any(r => ResimKutuda(r, 0, ortaX, onayTaban, onayAlt));
            bool sagResim = sayfa.GetImages().Any(r => ResimKutuda(r, ortaX, sayfa.Width, onayTaban, onayAlt));
            onay.Ogrenci = (OnayYazisiniTemizle(solYazi.ToString()) + (solResim ? " [RESİM]" : "")).Trim();
            onay.Danisman = (OnayYazisiniTemizle(sagYazi.ToString()) + (sagResim ? " [RESİM]" : "")).Trim();

            onay.Bulundu = true;
            return true;
        }

        // resmin ortası verilen kutunun içinde mi bakıyoruz
        private static bool ResimKutuda(UglyToad.PdfPig.Content.IPdfImage resim, double sol, double sag, double alt, double ust)
        {
            double x = (resim.Bounds.Left + resim.Bounds.Right) / 2;
            double y = (resim.Bounds.Top + resim.Bounds.Bottom) / 2;
            return x >= sol && x <= sag && y >= alt && y <= ust;
        }

        // onay kutusundaki hazır yazıları (Belge üzerindeki ... arz ederim, Adı: Soyadı: Tarih: İmza:) atıyoruz geriye elle yazılan kalır
        private static string OnayYazisiniTemizle(string yazi)
        {
            yazi = System.Text.RegularExpressions.Regex.Replace(yazi, @"Belge.*?arz\s*ederim", "", System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            yazi = System.Text.RegularExpressions.Regex.Replace(yazi, @"\b(Adı|Soyadı|Tarih|İmza)\b\s*:?", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return yazi.Trim();
        }
    }
}
