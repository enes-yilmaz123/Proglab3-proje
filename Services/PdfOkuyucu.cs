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
            "Telefon No", "Staj Bitiş Tarihi", "Fax No", "Staj Gün Sayısı", "E-Posta Adresi",
            "Hafta Sonu Çalışıyor mu? (E / H)", "Web Adresi", "Çalışan Sayısı", "Mühendis Sayısı",
            "Ücret Alıyor mu? (E / H)", "Adres Bilgisi",
            "İŞVEREN VEYA YETKİLİNİN", "Görev / Unvanı", "İmza / Kaşe", "E-Posta adresi",
            "ÖĞRENCİNİN ONAYI / STAJ DANIŞMANI ONAYI",
        };

        // ana sınıftaki Oku metodunu pdf e göre dolduruyoruz çok biçimlilik
        public override Dictionary<string, string> Oku(string dosyaYolu)
        {
            var alanlar = new Dictionary<string, string>(); // başlık ve değer çiftleri burada tutulur

            string metin;
            using (var pdf = PdfDocument.Open(dosyaYolu)) // pdf dosyasını açıyoruz using ile işi bitince kapanır
            {
                metin = string.Join(" ", pdf.GetPages().Select(sayfa => sayfa.Text)); // bütün sayfaların yazısını tek yazıda birleştiriyoruz
            }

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

            return alanlar;
        }
    }
}