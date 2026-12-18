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

            return farklar; // boş liste geliyorsa uyuşmazlık yok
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
