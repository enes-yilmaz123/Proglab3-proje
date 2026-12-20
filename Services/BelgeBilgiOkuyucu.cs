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
                okuyucu = new OcrOkuyucu();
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
                catch (InvalidOperationException) when (uzanti == ".pdf")
                {
                    // pdf in içinde yazı yoksa taranmış resim olabilir OCR ile deniyoruz
                    alanlar = new OcrOkuyucu().Oku(dosyaYolu);
                }
                return ayiklayici.Ayikla(alanlar);
            }
            catch (Exception)
            {
                return null; // bozuk dosya Ek-17 üretimini durdurmasın
            }
        }
    }
}
