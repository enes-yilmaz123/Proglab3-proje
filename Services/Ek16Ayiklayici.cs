namespace StajYonetimSistemi.Services
{
    // okuyucudan gelen sözlüğü alıp Ek16Bilgi nesnesine çeviren sınıf
    public class Ek16Ayiklayici
    {
        public Ek16Bilgi Ayikla(Dictionary<string, string> alanlar) //içeriye sözlük alıp dışarıya Ek16Bilgi nesnesi veriyoruz
        {
            var bilgi = new Ek16Bilgi(); // boş formu açıyoruz

            bilgi.AdSoyad = DegerAl(alanlar, "ADI SOYADI");
            bilgi.OgrenciNo = DegerAl(alanlar, "ÖĞRENCİ NUMARASI");

            // tc kimlik ve uyruk aynı hücrede bulundugu için ayırıyoruz
            string[] kimlik = DegerAl(alanlar, "T.C. KİMLİK NO/ UYRUĞU").Split('/'); //trim ile boslukları atıp eger deger sayısı 1 den coksa 2. degeri alıyoruz degilse de bos bırakıyoruz
            bilgi.TcNo = kimlik[0].Trim();
            bilgi.Uyruk = kimlik.Length > 1 ? kimlik[1].Trim() : "";

            // telefon ve e-posta aynı hücrede oldugu icin bunlari da ayırıyoruz
            string[] iletisim = DegerAl(alanlar, "E-POSTA ADRESİ /TELEFON NO").Split('/');
            bilgi.Telefon = iletisim[0].Trim();
            bilgi.Eposta = iletisim.Length > 1 ? iletisim[1].Trim() : "";

            // öğretim yılı ve staj tarihleri doğrudan kendi hücrelerinde oldugu icin ayırmaya gerek yok
            bilgi.OgretimYili = DegerAl(alanlar, "ÖĞRETİM YILI");
            bilgi.StajBaslangic = DegerAl(alanlar, "Staj Başlama Tarihi");
            bilgi.StajBitis = DegerAl(alanlar, "Staj Bitiş Tarihi");
            bilgi.Adres = DegerAl(alanlar, "İKAMETGAH ADRESİ");
            // bu dört alan öğrencinin Bilgilerim sayfasında girdikleriyle karşılaştırılır
            bilgi.Bolum = DegerAl(alanlar, "BÖLÜMÜ");
            bilgi.DogumTarihi = DegerAl(alanlar, "DOĞUM TARİHİ");
            bilgi.OncekiStajGunu = DegerAl(alanlar, "DAHA ÖNCE YAPTIĞI STAJ GÜN SAYISI");
            bilgi.SaglikYardimi = SaglikTemizle(DegerAl(alanlar, "SAĞLIK YARDIM STATÜSÜ"));
            bilgi.StajGunSayisi = DegerAl(alanlar, "Staj Gün Sayısı");
            bilgi.MuhendisSayisi = DegerAl(alanlar, "Mühendis Sayısı");
            // staj yapılan yer bilgileri Ek-17 listesine işletme adı adresi olarak yazılır
            bilgi.IsletmeAdi = DegerAl(alanlar, "Adı");
            bilgi.IsletmeAdresi = DegerAl(alanlar, "Adres Bilgisi");
            bilgi.Yurtdisi = YurtdisiTemizle(DegerAl(alanlar, "Yurtdışı Stajımı? (E / H)"));

            // 6.4 onay alanları işveren bilgileri docx te ayrı hücrelerde pdf de başlıkların arasında geliyor
            bilgi.OnayOkunamadi = alanlar.ContainsKey("ONAY OKUNAMADI");
            bilgi.OgrenciOnay = DegerAl(alanlar, "ÖĞRENCİ ONAY DEĞERİ");
            bilgi.DanismanOnay = DegerAl(alanlar, "DANIŞMAN ONAY DEĞERİ");
            // pdf de ikisini ayıramadığımız için ortak değer geliyorsa öğrenci kısmına koyuyoruz
            if (bilgi.OgrenciOnay == "" && bilgi.DanismanOnay == "")
            {
                // pdf de onay kısmı Tarih: Adı Soyadı: İmza: İmza: diye geliyor bu hazır başlıkları atınca geriye yazılmış bir şey kalırsa doldurulmuş demek
                string onay = DegerAl(alanlar, "ÖĞRENCİNİN ONAYI / STAJ DANIŞMANI ONAYI");
                bilgi.OgrenciOnay = System.Text.RegularExpressions.Regex.Replace(onay, @"Tarih\s*:|Adı\s*Soyadı\s*:|İmza\s*:", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Trim();
            }
            // pdf de bu başlık ayrı gelmediği için işveren başlığının değerinden Adı Soyadı yazısını atarak buluyoruz
            string isverenAd = DegerAl(alanlar, "Adı Soyadı");
            if (isverenAd == "")
            {
                isverenAd = System.Text.RegularExpressions.Regex.Replace(DegerAl(alanlar, "İŞVEREN VEYA YETKİLİNİN"), @"^\s*Adı\s*Soyadı", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            }
            bilgi.IsverenAd = isverenAd.Trim();
            bilgi.IsverenGorev = DegerAl(alanlar, "Görev / Unvanı");
            bilgi.IsverenEposta = DegerAl(alanlar, "E-Posta adresi");
            bilgi.IsverenTelefon = DegerAl(alanlar, "Telefon No");

            // imza kaşe hücresinde hazır yazı olan (imzalı ve kaşeli) yazısını atıyoruz geriye bir şey kalırsa dolu sayılır
            string imza = DegerAl(alanlar, "İmza / Kaşe");
            imza = System.Text.RegularExpressions.Regex.Replace(imza, @"\(\s*imzalı\s*ve\s*kaşeli\s*\)", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            bilgi.IsverenImza = imza.Trim();

            return bilgi; // doldurulmuş formu geri veriyoruz
        }

        // sağlık hücresinde şablonun açıklama yazısı da gelir (1-Genel Sağlık sigortası ... 1-☐ 2-☐ ...) bize sadece işaretlenen rakam lazım
        // hiçbiri işaretli değilse boş döner (öğrenci kaydındaki Evet Hayır kullanılır) hücrede sadece Hayır ya da 6 gibi kısa değer varsa olduğu gibi bırakırız
        private string SaglikTemizle(string yazi)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(yazi, @"[1-6]\s*[-–]\s*[☐☒☑✔✓✅■xX]"))
            {
                return yazi.Trim(); // açıklama yazılı şablon değil olduğu gibi kalsın
            }
            var isaretli = System.Text.RegularExpressions.Regex.Match(yazi, @"([1-6])\s*[-–]\s*[☒☑✔✓✅■xX]");
            return isaretli.Success ? isaretli.Groups[1].Value : "";
        }

        // yurtdışı hücresinde "(E İse Öğrenci Kendi İmkanlarıyla SGK Yaptırır) H" gibi parantez içi açıklama da gelir parantezi atıp E ya da H yi bırakıyoruz
        private string YurtdisiTemizle(string yazi)
        {
            string temiz = System.Text.RegularExpressions.Regex.Replace(yazi, @"\([^)]*\)", "").Trim();
            return temiz == "" ? yazi.Trim() : temiz;
        }

        private string DegerAl(Dictionary<string, string> alanlar, string baslik)
        // sözlükte o başlık varsa değeri verir, yoksa boş yazı verir 
        {
            return alanlar.TryGetValue(baslik, out string? deger) ? deger : "";
        }
    }
}