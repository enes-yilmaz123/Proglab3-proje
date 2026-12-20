using System.Globalization;
using StajYonetimSistemi.Models;
using StajYonetimSistemi.Validation;

namespace StajYonetimSistemi.Services
{
    // formdan gelen bilgileri taşıyan sınıf
    public class AnalizGirdisi
    {
        public Student Ogrenci { get; set; } = null!; // belgeyi yükleyen öğrenci
        public DateTime Baslangic { get; set; } // formdaki staj başlangıcı
        public DateTime Bitis { get; set; } // formdaki staj bitişi
        public List<DayOfWeek> Gunler { get; set; } = new(); // seçilen haftalık günler
        public string? MuhendisSayisi { get; set; }
        public string? MuhendisBolumu { get; set; }
    }

    // analizin sonucunu taşıyan sınıf
    public class AnalizSonucu
    {
        public bool Okundu { get; set; } // belge otomatik okunabildi mi
        public bool HataVar { get; set; }
        public bool OcrKullanildi { get; set; }
        public DocumentStatus Durum { get; set; } // belgenin yeni durumu
        public List<string> Rapor { get; set; } = new(); // Alan: sonuç biçiminde satırlar
        public List<string> BosAlanlar { get; set; } = new(); // belgede boş kalan alanlar
    }

    // belgeyi okuyup bütün kuralları çalıştıran servis hem site (DocumentsController) hem de API (BelgeApiController) bunu kullanır
    public class BelgeAnalizServisi
    {
        private readonly Ek16Ayiklayici ayiklayici = new Ek16Ayiklayici(); // okunan sözlüğü düzenli bilgiye çevirir

        private readonly BilgiKarsilastirici karsilastirici = new BilgiKarsilastirici(); // belgedeki bilgiyle kayıtlı bilgiyi karşılaştırır

        private readonly StajGunHesaplayici gunHesaplayici; // seçilen günlerden resmi tatilleri çıkarıp staj gününü sayar

        public BelgeAnalizServisi(StajGunHesaplayici gunHesaplayici) // program.cs ten hazır gelir
        {
            this.gunHesaplayici = gunHesaplayici;
        }

        // verilen dosyayı okur kuralları çalıştırır sonucu döner
        public AnalizSonucu Analiz(string dosyaYolu, AnalizGirdisi girdi)
        {
            var ogrenci = girdi.Ogrenci;
            DateTime formBaslangic = girdi.Baslangic;
            DateTime formBitis = girdi.Bitis;
            var secilenGunler = girdi.Gunler;
            string? muhendisSayisi = girdi.MuhendisSayisi;
            string? muhendisBolumu = girdi.MuhendisBolumu;

            string uzanti = Path.GetExtension(dosyaYolu).ToLowerInvariant(); // kaydedilen belge docx ise okuyup kurallara veriyoruz
            var rapor = new List<string>(); // ekranda göstereceğimiz satırlar
            var bosAlanlar = new List<string>(); // belgede boş kalan alanlar
            DocumentStatus durum; // kontrol sonucuna göre belgenin durumu

            bool okundu = false; // belge başarıyla okunabildi mi
            bool hataVar = false; // kontrollerden en az biri hata verdi mi
            bool ocrKullanildi = false; // belge resimden OCR ile mi okundu OCR hata yapabilir

            if (uzanti == ".docx" || uzanti == ".pdf" || uzanti == ".jpg" || uzanti == ".jpeg" || uzanti == ".png")
            {
                try
                {
                    // türü BelgeOkuyucu ama içinde dosyaya göre Docx Pdf ya da Ocr okuyucu var çok biçimlilik sağlıyor
                    BelgeOkuyucu okuyucu = uzanti == ".docx" ? new DocxOkuyucu() : (uzanti == ".pdf" ? new PdfOkuyucu() : new OcrOkuyucu());
                    bool resimMi = uzanti != ".docx" && uzanti != ".pdf";
                    // resim el yazısıyla doldurulmuş olabilir önce HTR (yapay zeka ile okuma) denenir anahtar yoksa ya da hata verirse Windows OCR a döneriz
                    if (resimMi && HtrOkuyucu.Kullanilabilir)
                    {
                        okuyucu = new HtrOkuyucu();
                        Console.WriteLine("HTR deneniyor");
                    }
                    else if (resimMi)
                    {
                        Console.WriteLine("HTR kapalı: GEMINI_API_KEY bu pencerede ayarlı değil, OCR kullanılıyor");
                    }
                    ocrKullanildi = okuyucu is OcrOkuyucu || okuyucu is HtrOkuyucu;
                    Dictionary<string, string> alanlar;
                    try
                    {
                        try
                        {
                            alanlar = okuyucu.Oku(dosyaYolu);
                        }
                        catch (Exception hata) when (okuyucu is HtrOkuyucu)
                        {
                            Console.WriteLine("HTR başarısız oldu, OCR a dönülüyor: " + hata.GetType().Name + ": " + hata.Message); // nedeni sunucu penceresinde görmek için
                            okuyucu = new OcrOkuyucu(); // HTR çalışmadı (internet yok, anahtar hatalı vb.) eski yönteme dön
                            alanlar = okuyucu.Oku(dosyaYolu);
                        }
                    }
                    catch (InvalidOperationException) when (uzanti == ".pdf")
                    {
                        // pdf in içinde yazı yoksa taranmış resim olabilir OCR ile deniyoruz
                        okuyucu = new OcrOkuyucu();
                        ocrKullanildi = true;
                        alanlar = okuyucu.Oku(dosyaYolu);
                    }
                    var bilgi = ayiklayici.Ayikla(alanlar);

                    // belgede boş kalmış temel alanları ayrıca listeliyoruz API bunları boşAlanlar olarak döner
                    var temelAlanlar = new Dictionary<string, string>
                    {
                        { "Ad soyad", bilgi.AdSoyad }, { "T.C. kimlik no", bilgi.TcNo }, { "Uyruk", bilgi.Uyruk }, { "Öğrenci numarası", bilgi.OgrenciNo },
                        { "Telefon", bilgi.Telefon }, { "E-posta", bilgi.Eposta }, { "Adres", bilgi.Adres }, { "Öğretim yılı", bilgi.OgretimYili },
                        { "Staj başlama tarihi", bilgi.StajBaslangic }, { "Staj bitiş tarihi", bilgi.StajBitis },
                        { "Staj gün sayısı", bilgi.StajGunSayisi }, { "Mühendis sayısı", bilgi.MuhendisSayisi },
                    };
                    bosAlanlar.AddRange(temelAlanlar.Where(a => string.IsNullOrWhiteSpace(a.Value)).Select(a => a.Key));

                    string uyruk = bilgi.Uyruk.Replace(".", "").Trim().ToUpper(new CultureInfo("tr-TR")); // uyruğu karşılaştırmaya için noktaları at boşlukları sil büyük harfe çevir 

                    if (uyruk == "")
                    {
                        rapor.Add("Kimlik: uyruk belgeden okunamadı, kontrol yapılamadı"); // uyruğu okuyamadıysak hangi kuralın çalışacağını bilemeyiz
                        hataVar = true;
                    }
                    else
                    {
                        Kural kimlikKurali;
                        if (uyruk == "TC" || uyruk == "TÜRKİYE")
                        {
                            kimlikKurali = new TcKimlikDogrulayici();
                        }
                        else
                        {
                            kimlikKurali = new YabanciKimlikDogrulayici(); // ülke adı yazan herkes yabancı sayılır
                        }

                        var kimlikSonuc = kimlikKurali.Dogrula(bilgi.TcNo);
                        rapor.Add("Kimlik: " + (kimlikSonuc.Gecerli ? "geçerli" : kimlikSonuc.Mesaj));
                        if (!kimlikSonuc.Gecerli) 
                        { 
                            hataVar = true; 
                        }
                }

                    var telefonSonuc = new TelefonDogrulayici().Dogrula(bilgi.Telefon);
                    rapor.Add("Telefon: " + (telefonSonuc.Gecerli ? "geçerli" : telefonSonuc.Mesaj));
                    if (!telefonSonuc.Gecerli) 
                    { 
                        hataVar = true; 
                    }

                    var epostaSonuc = new EpostaDogrulayici().Dogrula(bilgi.Eposta);
                    rapor.Add("E-posta: " + (epostaSonuc.Gecerli ? "geçerli" : epostaSonuc.Mesaj));
                    if (!epostaSonuc.Gecerli) 
                    { 
                        hataVar = true; 
                    }
                    var ogretimSonuc = new OgretimYiliDogrulayici().Dogrula(bilgi.OgretimYili);
                    rapor.Add("Öğretim yılı: " + (ogretimSonuc.Gecerli ? "geçerli" : ogretimSonuc.Mesaj));
                    if (!ogretimSonuc.Gecerli)
                    {
                        hataVar = true;
                    }
                    var teslimSonuc = new TeslimTarihiDogrulayici(DateTime.Today).Dogrula(bilgi.StajBaslangic);
                    // DateTime.Today bugünün tarihi teslim günü sayıyoruz
                    rapor.Add("Teslim tarihi: " + (teslimSonuc.Gecerli ? "geçerli" : teslimSonuc.Mesaj + " (" + teslimSonuc.Uyari + ")"));
                    if (!teslimSonuc.Gecerli)
                    {
                        hataVar = true;
                    }
                    // formda girilen staj tarihleri belgedekiyle aynı olmalı
                    bool belgeBasOk = DateTime.TryParseExact(bilgi.StajBaslangic.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime belgeBas);
                    bool belgeBitOk = DateTime.TryParseExact(bilgi.StajBitis.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime belgeBit);
                    if (!belgeBasOk || !belgeBitOk)
                    {
                        rapor.Add("Staj tarihleri: belgedeki başlama ya da bitiş tarihi okunamadı, karşılaştırılamadı");
                        hataVar = true;
                    }
                    else if (belgeBas.Date != formBaslangic.Date || belgeBit.Date != formBitis.Date)
                    {
                        rapor.Add("Staj tarihleri: formda " + formBaslangic.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + " - " + formBitis.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                            + " yazıyor ama belgede " + belgeBas.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + " - " + belgeBit.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + " yazıyor");
                        hataVar = true;
                    }
                    else
                    {
                        rapor.Add("Staj tarihleri: formla belge uyuşuyor, geçerli");
                    }

                    // staj gün sayısı: form tarihleri ve seçilen günlerden resmi tatiller çıkarılarak hesaplanır belgedeki gün sayısıyla karşılaştırılır
                    int hesaplananGun = gunHesaplayici.Hesapla(formBaslangic, formBitis, secilenGunler);
                    var gunSonuc = new StajGunSayisiDogrulayici(hesaplananGun).Dogrula(bilgi.StajGunSayisi);
                    rapor.Add("Staj gün sayısı: " + (gunSonuc.Gecerli ? hesaplananGun + " gün, geçerli" : gunSonuc.Mesaj));
                    if (!gunSonuc.Gecerli)
                    {
                        hataVar = true;
                    }
                    if (!StajGunHesaplayici.DiniTatilYillari.Contains(formBaslangic.Year) || !StajGunHesaplayici.DiniTatilYillari.Contains(formBitis.Year))
                    {
                        // dini bayramlar sadece listedeki yıllar için tanımlı başka yıl için hesap eksik olabilir
                        rapor.Add("Uyarı: dini bayram tarihleri sadece " + string.Join(" ve ", StajGunHesaplayici.DiniTatilYillari) + " için tanımlı, staj gün sayısı eksik hesaplanmış olabilir");
                    }

                    // mühendis sayısı formdan gelir 1 den küçükse hata 1-4 arası uyarı mezun olunan bölüm de yazılmalı
                    var muhendisSonuc = new MuhendisSayisiDogrulayici().Dogrula((muhendisSayisi ?? "").Trim());
                    if (!muhendisSonuc.Gecerli)
                    {
                        rapor.Add("Mühendis sayısı: " + muhendisSonuc.Mesaj);
                        hataVar = true;
                    }
                    else
                    {
                        rapor.Add("Mühendis sayısı: geçerli");
                        if (muhendisSonuc.Uyari != null)
                        {
                            // 5 in altında bölüm sorulur boşsa ayrıca uyarırız
                            bool bolumBos = string.IsNullOrWhiteSpace(muhendisBolumu);
                            rapor.Add("Uyarı: mühendis sayısı 5'in altında, " + (bolumBos ? "mühendisin mezun olduğu bölüm boş bırakılmış, bölüm belirtilmeli" : "mühendisin mezun olduğu bölüm: " + muhendisBolumu!.Trim()));
                        }
                        // formdaki sayı belgedekiyle farklıysa belgede de aynı sayı yazmalı
                        if (int.TryParse(bilgi.MuhendisSayisi.Trim(), out int belgedekiMuhendis) && int.TryParse((muhendisSayisi ?? "").Trim(), out int formdakiMuhendis) && belgedekiMuhendis != formdakiMuhendis)
                        {
                            rapor.Add("Mühendis sayısı: formda " + formdakiMuhendis + " belgede " + belgedekiMuhendis + " yazıyor");
                            hataVar = true;
                        }
                    }

                    var adresSonuc = new AdresDogrulayici().Dogrula(bilgi.Adres);
                    rapor.Add("Adres: " + (adresSonuc.Gecerli ? "geçerli" : adresSonuc.Mesaj));
                    if (!adresSonuc.Gecerli)
                    {
                        hataVar = true;
                    }
                    // 6.4 onay alanları resimden okumada imza kaşe tanınmadığı için sadece pdf ve docx te kontrol ediyoruz
                    if (ocrKullanildi || bilgi.OnayOkunamadi)
                    {
                        rapor.Add("Onay alanları: otomatik okunamadı (resim ya da farklı düzen), imza ve kaşe elle kontrol edilmeli");
                    }
                    else
                    {
                        var bosKural = new BosOlmaliDogrulayici(); // öğrenci ve danışman kısmı boş olmalı
                        var doluKural = new DoluOlmaliDogrulayici(); // işveren kısmı dolu olmalı

                        var ogrenciOnay = bosKural.Dogrula(bilgi.OgrenciOnay);
                        rapor.Add("Öğrenci onay alanı: " + (ogrenciOnay.Gecerli ? "boş (doğru)" : ogrenciOnay.Mesaj));
                        var danismanOnay = bosKural.Dogrula(bilgi.DanismanOnay);
                        rapor.Add("Danışman onay alanı: " + (danismanOnay.Gecerli ? "boş (doğru)" : danismanOnay.Mesaj));
                        if (!ogrenciOnay.Gecerli || !danismanOnay.Gecerli)
                        {
                            hataVar = true;
                        }

                        // işveren kısmındaki her alanı sırayla kontrol ediyoruz eksik olanların adını yazıyoruz
                        var isverenAlanlari = new Dictionary<string, string>
                        {
                            { "ad soyad", bilgi.IsverenAd },
                            { "görev/unvan", bilgi.IsverenGorev },
                            { "e-posta", bilgi.IsverenEposta },
                            { "telefon", bilgi.IsverenTelefon },
                            { "imza/kaşe", bilgi.IsverenImza },
                        };
                        var eksikler = isverenAlanlari.Where(a => !doluKural.Dogrula(a.Value).Gecerli).Select(a => a.Key).ToList();
                        if (eksikler.Count == 0)
                        {
                            rapor.Add("İşveren alanları: tamamen dolu");
                        }
                        else
                        {
                            rapor.Add("İşveren alanları: eksik (" + string.Join(", ", eksikler) + ")");
                            bosAlanlar.AddRange(eksikler.Select(e => "İşveren " + e));
                            hataVar = true;
                        }
                    }
                    // belgedeki bilgiyi kayıtlı öğrencinin bilgisiyle karşılaştırıyoruz
                    var farklar = karsilastirici.Karsilastir(bilgi, ogrenci, ocrKullanildi);
                    // Uyarı ile başlayan satırlar karşılaştırılamayan alanlardır gerçek uyuşmazlık sayılmaz belgeyi hatalı yapmaz
                    bool gercekFarkVar = farklar.Any(f => !f.StartsWith("Uyarı"));
                    if (farklar.Count == 0)
                    {
                        rapor.Add("Kayıt karşılaştırması: geçerli"); // hiç fark yoksa bunu yazıyoruz
                    }
                    else
                    {
                        foreach (var fark in farklar) // her farkı rapora ekliyoruz
                        {
                            rapor.Add(fark);
                        }
                        if (gercekFarkVar)
                        {
                            hataVar = true; // uyuşmazlık varsa belge hatalı sayılır
                        }
                    }
                    okundu = true;
                }
                catch (InvalidOperationException ex)
                {
                    // bizim yazdığımız anlaşılır hata mesajı varsa (resim küçük OCR dili yok gibi) kullanıcıya gösteriyoruz
                    rapor.Add("Belge okunamadı: " + ex.Message);
                }
                catch (Exception)
                {
                    // bozuk ya da beklenmeyen bir docx gelirse site çökmesin
                    rapor.Add("Belge okunamadı, dosya bozuk olabilir");
                }
            }
            else
            {
                rapor.Add("Bu formatta otomatik okuma henüz desteklenmiyor");
            }
            // OCR ile okunan belgede hata çıktıysa bu OCR in yanlış okumasından olabilir bu yüzden otomatik reddetmiyoruz yetkili baksın
            if (okundu && hataVar && ocrKullanildi)
            {
                rapor.Add("Belge resimden okundu, okuma hatası olabilir yetkili elle kontrol edecek");
                okundu = false;
            }
            // kontrol sonucuna göre belgenin durumunu belirliyoruz
            if (!okundu)
            {
                durum = DocumentStatus.Inceleniyor; // otomatik okunamadı elle bakılmalı
            }
            else if (hataVar)
            {
                durum = DocumentStatus.HataliEksik;
            }
            else
            {
                durum = DocumentStatus.Onaylandi;
            }
            return new AnalizSonucu
            {
                Okundu = okundu,
                HataVar = hataVar,
                OcrKullanildi = ocrKullanildi,
                Durum = durum,
                Rapor = rapor,
                BosAlanlar = bosAlanlar
            };
        }

        // rapor satırının türü: uyari, gecerli, bilgi ya da hata site tarafındaki _KontrolRaporu.cshtml ile aynı kural
        public static string SatirTuru(string satir)
        {
            if (satir.StartsWith("Uyarı")) { return "uyari"; }
            if (satir.EndsWith("geçerli") || satir.EndsWith("(doğru)") || satir.EndsWith("tamamen dolu")) { return "gecerli"; }
            if (satir.Contains("okunamadı") || satir.Contains("desteklenmiyor") || satir.Contains("elle kontrol")) { return "bilgi"; }
            return "hata";
        }
    }
}
