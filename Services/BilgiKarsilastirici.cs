using System.Globalization; // tr-TR kültürünü kullanmak için
using StajYonetimSistemi.Models; // Student sınıfını kullanmak için

namespace StajYonetimSistemi.Services
{
    // belgeden okunan bilgi ile kayıtlı öğrencinin bilgisini karşılaştırıp uyuşmayanları listeleyen sınıf
    public class BilgiKarsilastirici
    {
        // ocrIleOkundu true ise belge resimden okunmuştur OCR bazen bir iki harfi yanlış okur bu yüzden ad ve e-postada küçük farkı kabul ederiz
        public List<string> Karsilastir(Ek16Bilgi bilgi, Student ogrenci, bool ocrIleOkundu = false) // belgedeki bilgiyi ve kayıtlı öğrenciyi alıp uyuşmayanların listesini döndürür
        {
            var farklar = new List<string>(); // uyuşmayan alanları burada tutuyoruz liste boş kalırsa her şey uyuşuyor demek

            // ad soyad kayıtta ikiye bölünmüş olduğu için birleştirip karşılaştırıyoruz
            string kayitliAdSoyad = ogrenci.FirstName + " " + ogrenci.LastName;
            if (!AdSoyadAyniMi(bilgi.AdSoyad, kayitliAdSoyad, ocrIleOkundu)) // uyuşmuyorsa farklar listesine yazıyoruz
            {
                farklar.Add("Ad soyad uyuşmuyor: belgede \"" + bilgi.AdSoyad + "\", kayıtta \"" + kayitliAdSoyad + "\"");
            }

            // öğrenci numarasını karşılaştırıyoruz numarada küçük fark kabul etmiyoruz
            if (!AyniMi(bilgi.OgrenciNo, ogrenci.StudentNumber))
            {
                farklar.Add("Öğrenci numarası uyuşmuyor: belgede \"" + bilgi.OgrenciNo + "\", kayıtta \"" + ogrenci.StudentNumber + "\"");
            }

            // e-postayı karşılaştırıyoruz
            if (!EpostaAyniMi(bilgi.Eposta, ogrenci.Email, ocrIleOkundu))
            {
                farklar.Add("E-posta uyuşmuyor: belgede \"" + bilgi.Eposta + "\", kayıtta \"" + ogrenci.Email + "\"");
            }

            // buradan sonrası öğrencinin Bilgilerim sayfasında girdiği bilgilerle karşılaştırma
            // TC kimlik no boşsa öğrenci Bilgilerim sayfasını hiç doldurmamış demektir karşılaştıracak bilgi yok
            if (ogrenci.TcKimlikNo.Trim() == "")
            {
                farklar.Add("Uyarı: Bilgilerim sayfası doldurulmamış, TC kimlik no, telefon, adres, bölüm ve doğum tarihi karşılaştırılamadı. Önce Bilgilerim sayfasını doldur");
                return farklar;
            }

            // TC kimlik no rakamlardan oluşur bu yüzden boşlukları atıp birebir karşılaştırıyoruz
            if (!YaziAyniMi(bilgi.TcNo, ogrenci.TcKimlikNo, ocrIleOkundu, 1))
            {
                farklar.Add("T.C. kimlik no uyuşmuyor: belgede \"" + bilgi.TcNo + "\", kayıtta \"" + ogrenci.TcKimlikNo + "\"");
            }

            // uyruk T.C. TC ve Türkiye aynı şey sayılır
            if (UyrukKodu(bilgi.Uyruk) != UyrukKodu(ogrenci.Uyruk))
            {
                farklar.Add("Uyruk uyuşmuyor: belgede \"" + bilgi.Uyruk + "\", kayıtta \"" + ogrenci.Uyruk + "\"");
            }

            // telefon +90 555 111 22 33 ya da 05551112233 diye yazılsa da son 10 rakam aynıysa aynı numaradır
            if (SonOnRakam(bilgi.Telefon) != SonOnRakam(ogrenci.PhoneNumber))
            {
                farklar.Add("Telefon uyuşmuyor: belgede \"" + bilgi.Telefon + "\", kayıtta \"" + ogrenci.PhoneNumber + "\"");
            }

            // adreste Daire No ile D: gibi yazış farklarını yok sayıyoruz
            if (!YaziAyniMi(AdresSadelestir(bilgi.Adres), AdresSadelestir(ogrenci.Address), ocrIleOkundu, 3))
            {
                farklar.Add("Adres uyuşmuyor: belgede \"" + bilgi.Adres + "\", kayıtta \"" + ogrenci.Address + "\"");
            }

            if (!YaziAyniMi(bilgi.Bolum, ogrenci.Department, ocrIleOkundu, 2))
            {
                farklar.Add("Bölüm uyuşmuyor: belgede \"" + bilgi.Bolum + "\", kayıtta \"" + ogrenci.Department + "\"");
            }

            // doğum tarihi belgede yazı olarak geliyor tarihe çevirip günü karşılaştırıyoruz
            if (ogrenci.DogumTarihi != default)
            {
                string[] tarihBicimleri = { "dd/MM/yyyy", "d/M/yyyy", "dd.MM.yyyy", "d.M.yyyy", "dd-MM-yyyy", "yyyy-MM-dd" };
                if (!DateTime.TryParseExact(bilgi.DogumTarihi.Trim(), tarihBicimleri, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime belgedeki))
                {
                    farklar.Add("Uyarı: doğum tarihi belgeden okunamadı, karşılaştırılamadı");
                }
                else if (belgedeki.Date != ogrenci.DogumTarihi.Date)
                {
                    farklar.Add("Doğum tarihi uyuşmuyor: belgede \"" + belgedeki.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + "\", kayıtta \"" + ogrenci.DogumTarihi.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + "\"");
                }
            }

            // öğretim yılı: veri setinde sadece 2026 yazan öğrenciler olabilir bu durumda belgede o yılın geçmesi yeter
            if (ogrenci.Ek16TeslimYili.Trim() != "")
            {
                string kayitliYil = ogrenci.Ek16TeslimYili.Trim();
                bool ayni = kayitliYil.Length == 4 && kayitliYil.All(char.IsDigit)
                    ? bilgi.OgretimYili.Contains(kayitliYil)
                    : YaziAyniMi(bilgi.OgretimYili.Replace("-", "/"), kayitliYil.Replace("-", "/"), ocrIleOkundu, 1);
                if (!ayni)
                {
                    farklar.Add("Öğretim yılı uyuşmuyor: belgede \"" + bilgi.OgretimYili + "\", kayıtta \"" + ogrenci.Ek16TeslimYili + "\"");
                }
            }

            // daha önce yapılan staj günü
            if (!int.TryParse(bilgi.OncekiStajGunu.Trim(), out int belgedekiGun))
            {
                farklar.Add("Uyarı: daha önce yapılan staj gün sayısı belgeden okunamadı, karşılaştırılamadı");
            }
            else if (belgedekiGun != ogrenci.StajGunu)
            {
                farklar.Add("Daha önce yapılan staj günü uyuşmuyor: belgede " + belgedekiGun + ", kayıtta " + ogrenci.StajGunu);
            }

            // sağlık yardımı kayıtta Evet Hayır olarak tutuluyor belgede başka bir şey yazıyorsa karşılaştıramayız
            bool? belgedekiSaglik = SaglikDegeri(bilgi.SaglikYardimi);
            if (belgedekiSaglik == null)
            {
                farklar.Add("Uyarı: sağlık yardım statüsü belgedeki değerden (\"" + bilgi.SaglikYardimi + "\") Evet ya da Hayır olarak anlaşılamadı, karşılaştırılamadı");
            }
            else if (belgedekiSaglik != ogrenci.SaglikYaridimiVarMi)
            {
                farklar.Add("Sağlık yardımı uyuşmuyor: belgede \"" + bilgi.SaglikYardimi + "\", kayıtta \"" + (ogrenci.SaglikYaridimiVarMi ? "Evet" : "Hayır") + "\"");
            }

            return farklar; // içinde Uyarı ile başlamayan satır yoksa uyuşmazlık yok
        }

        // iki yazıyı Türkçe harfleri ve noktalamayı yok sayarak karşılaştırır OCR ile okunduysa en fazla tolerans kadar harf farkını kabul eder
        private bool YaziAyniMi(string a, string b, bool ocrIleOkundu, int tolerans)
        {
            string x = TrKaldir(a);
            string y = TrKaldir(b);
            if (x == y)
            {
                return true;
            }
            if (!ocrIleOkundu || x.Length < 5 || y.Length < 5)
            {
                return false;
            }
            return Uzaklik(x, y) <= tolerans;
        }

        // uyruğu T.C. TC TÜRKİYE gibi yazılışlardan bağımsız tek bir kodla verir diğer ülkeler büyük harf olarak kalır
        private string UyrukKodu(string uyruk)
        {
            string temiz = uyruk.Replace(".", "").Trim().ToUpper(new CultureInfo("tr-TR"));
            return temiz == "TÜRKİYE" ? "TC" : temiz;
        }

        // telefondaki rakamları alıp son 10 tanesini verir böylece +90 0 ve boşluk farkı önemsiz olur
        private string SonOnRakam(string telefon)
        {
            string rakamlar = new string(telefon.Where(char.IsDigit).ToArray());
            return rakamlar.Length > 10 ? rakamlar.Substring(rakamlar.Length - 10) : rakamlar;
        }

        // adresteki Daire No Daire D: ve Mahallesi gibi uzun yazılışları kısa hale getirir
        private string AdresSadelestir(string adres)
        {
            string a = adres.ToLower(new CultureInfo("tr-TR"));
            a = System.Text.RegularExpressions.Regex.Replace(a, @"\bdaire\s*no\b|\bdaire\b", "d");
            a = System.Text.RegularExpressions.Regex.Replace(a, @"\bmahallesi\b|\bmahalle\b", "mah");
            a = System.Text.RegularExpressions.Regex.Replace(a, @"\bsokağı\b|\bsokak\b", "sok");
            a = System.Text.RegularExpressions.Regex.Replace(a, @"\bcaddesi\b|\bcadde\b", "cad");
            return a;
        }

        // belgedeki sağlık yardımı yazısını Evet ise true Hayır ise false yapar anlaşılmıyorsa null verir
        private bool? SaglikDegeri(string deger)
        {
            string d = deger.Trim().ToLower(new CultureInfo("tr-TR"));
            if (d == "evet" || d == "e" || d == "var") { return true; }
            if (d == "hayır" || d == "h" || d == "yok") { return false; }
            return null;
        }

        // iki yazıyı baştaki sondaki boşluğa ve büyük küçük harfe bakmadan karşılaştırır numara için kullanıyoruz
        private bool AyniMi(string a, string b)
        {
            return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase); // OrdinalIgnoreCase büyük küçük harf farkını yok sayar
        }

        // e-postada birebir aynı olmalı ama OCR ile okunduysa boşlukları atıp en fazla 2 harf farkı kabul ederiz
        private bool EpostaAyniMi(string belgedeki, string kayitli, bool ocrIleOkundu)
        {
            if (AyniMi(belgedeki, kayitli))
            {
                return true;
            }
            if (!ocrIleOkundu || belgedeki.Trim() == "")
            {
                return false; // okunamayan e-posta uyuşuyor sayılmaz
            }
            string a = belgedeki.Replace(" ", "").ToLowerInvariant();
            string b = kayitli.Replace(" ", "").ToLowerInvariant();
            return Uzaklik(a, b) <= 2;
        }

        // ad soyadı kelimelere bölüp sıralayarak karşılaştırır kelimelerin sırası fark etmez üç isimli öğrenciler için de çalışır
        private bool AdSoyadAyniMi(string belgedeki, string kayitli, bool ocrIleOkundu)
        {
            var tr = new CultureInfo("tr-TR"); // i ve İ harflerini doğru çevirsin diye türkçe kültürü kullanıyoruz
            var a = belgedeki.Trim().ToUpper(tr).Split(' ', StringSplitOptions.RemoveEmptyEntries).OrderBy(x => x); // büyük harfe çevirip kelimelere bölüyoruz ve sıralıyoruz
            var b = kayitli.Trim().ToUpper(tr).Split(' ', StringSplitOptions.RemoveEmptyEntries).OrderBy(x => x);
            if (a.SequenceEqual(b)) // iki sıralı liste birebir aynı mı diye bakar
            {
                return true;
            }
            if (!ocrIleOkundu)
            {
                return false;
            }

            // OCR ile okunduysa Türkçe karakter ve küçük harf hatalarını yok sayıp en fazla 2 harf farkı kabul ederiz
            string x1 = TrKaldir(string.Concat(a)); // kelimeleri sıralı halde yapıştırıyoruz
            string y1 = TrKaldir(string.Concat(b));
            if (x1.Length < 5 || y1.Length < 5)
            {
                return false; // çok kısa yazıda küçük fark bile büyük fark demektir
            }
            return Uzaklik(x1, y1) <= 2;
        }

        // Türkçe harfleri ve noktalı i yi sade harflere çevirir OCR in i ile ı yı karıştırması sorun olmasın
        private string TrKaldir(string metin)
        {
            return new string(metin.ToUpper(new CultureInfo("tr-TR")).Select(c => c switch
            {
                'Ç' => 'C', 'Ğ' => 'G', 'İ' => 'I', 'Ö' => 'O', 'Ş' => 'S', 'Ü' => 'U', _ => c
            }).Where(char.IsLetterOrDigit).ToArray());
        }

        // iki yazının kaç harf değişince birbirine dönüştüğünü bulur
        private int Uzaklik(string a, string b)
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
