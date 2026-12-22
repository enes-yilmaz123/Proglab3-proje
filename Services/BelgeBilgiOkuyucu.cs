namespace StajYonetimSistemi.Services
{
    // kaydedilmiş bir Ek-16 dosyasını yeniden okuyup Ek16Bilgi olarak veren sınıf Ek-17 üretirken staj bilgilerini almak için kullanılır
    public class BelgeBilgiOkuyucu
    {
        private readonly Ek16Ayiklayici ayiklayici = new Ek16Ayiklayici(); // okunan sözlüğü Ek16Bilgi ye çevirir

        // okunamazsa ya da dosya yoksa null döner Ek-17 yine de üretilir sadece staj alanları boş kalır
        public Ek16Bilgi? Oku(string dosyaYolu)
        {
            if (!File.Exists(dosyaYolu))
            {
                return null;
            }

            string uzanti = Path.GetExtension(dosyaYolu).ToLowerInvariant();
            BelgeOkuyucu okuyucu; // türü ana sınıf ama içinde dosyaya göre Docx Pdf ya da Ocr okuyucu var
            if (uzanti == ".docx")
            {
                okuyucu = new DocxOkuyucu();
            }
            else if (uzanti == ".pdf")
            {
                okuyucu = new PdfOkuyucu();
            }
            else if (uzanti == ".jpg" || uzanti == ".jpeg" || uzanti == ".png")
            {
                // yüklerken de olduğu gibi resimde önce HTR denenir (el yazısı için) anahtar yoksa OCR kullanılır
                okuyucu = HtrOkuyucu.Kullanilabilir ? new HtrOkuyucu() : new OcrOkuyucu();
                Console.WriteLine(okuyucu is HtrOkuyucu ? "Tamamlandı: belge HTR ile okunuyor" : "Tamamlandı: HTR kapalı (GEMINI_API_KEY bu pencerede yok), OCR kullanılıyor");
            }
            else
            {
                return null; // .doc gibi okunamayan biçim
            }

            try
            {
                Dictionary<string, string> alanlar;
                try
                {
                    alanlar = okuyucu.Oku(dosyaYolu);
                }
                catch (Exception hata) when (okuyucu is HtrOkuyucu)
                {
                    Console.WriteLine("Tamamlandı: HTR başarısız oldu, OCR a dönülüyor: " + hata.Message);
                    alanlar = new OcrOkuyucu().Oku(dosyaYolu); // HTR çalışmadıysa (internet yok, anahtar hatalı) OCR a dönüyoruz
                }
                catch (InvalidOperationException) when (uzanti == ".pdf")
                {
                    // pdf in içinde yazı yoksa taranmış resim olabilir OCR ile deniyoruz
                    alanlar = new OcrOkuyucu().Oku(dosyaYolu);
                }
                var sonuc = ayiklayici.Ayikla(alanlar);
                Console.WriteLine("Tamamlandı: belgeden okunan ad=[" + sonuc.AdSoyad + "] tc=[" + sonuc.TcNo + "] dogum=[" + sonuc.DogumTarihi + "]");
                return sonuc;
            }
            catch (Exception hata)
            {
                Console.WriteLine("Tamamlandı: belge okunamadı, Bilgilerim'deki bilgiler kullanılacak: " + hata.GetType().Name + ": " + hata.Message);
                return null; // bozuk dosya Ek-17 üretimini durdurmasın
            }
        }
    }
}
