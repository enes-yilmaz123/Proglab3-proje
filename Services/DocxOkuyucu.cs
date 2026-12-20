using DocumentFormat.OpenXml.Packaging; // docx dosyasını açmak için
using DocumentFormat.OpenXml.Wordprocessing; // tablo, satır, hücre gibi parçalar için

namespace StajYonetimSistemi.Services
{
    // docx belgesindeki tabloları okuyup başlık ve değer sözlüğü olarak veren sınıf
    public class DocxOkuyucu : BelgeOkuyucu
    // BelgeOkuyucu dan türetiyoruz kalıtım
    {
        // ana sınıftaki Oku metodunu docx'e göre dolduruyoruz çok biçimlilik
        public override Dictionary<string, string> Oku(string dosyaYolu) // docx dosyasının yolunu alır belgedeki başlık ve değer çiftlerini sözlük olarak döndürür
        {
            var alanlar = new Dictionary<string, string>(); // başlık ve deger çiftlerini alanlar da tutuyoruz

            using (var belge = WordprocessingDocument.Open(dosyaYolu, false)) // docx dosyasını sadece okumak için açıyoruz false değişiklik yapma demek
            {
                var govde = belge.MainDocumentPart!.Document!.Body!; // belgenin ana içerigini burda tutuyoruz sondaki ! ler boş gelemez anlamına gelir

                foreach (var tablo in govde.Elements<Table>())  // belgedeki tabloları geziyoruz
                {
                    foreach (var satir in tablo.Elements<TableRow>()) // satırları sırasıyla geziyoruz
                    {
                        // hücrelerin yazılarını alıp baştaki ve sondaki boşlukları temizliyoruz trim ile
                        // hücrede resim varsa (imza ya da kaşe resmi) yazının sonuna [RESİM] ekliyoruz böylece dolu sayılır
                        var hucreler = satir.Elements<TableCell>().Select(h => (h.InnerText.Trim() + (h.Descendants<Drawing>().Any() ? " [RESİM]" : "")).Trim()).ToList();

                        // gerçek Ek-16 şablonunda öğrenci ve danışman onayı tek satırda iki hücre olarak durur
                        // sol hücre öğrenci sağ hücre danışman ikisinde de Tarih: ve İmza: yazar
                        if (hucreler.Count == 2 && hucreler[0].Contains("Tarih") && hucreler[1].Contains("Tarih"))
                        {
                            alanlar["ÖĞRENCİ ONAY DEĞERİ"] = OnayYazisiniTemizle(hucreler[0]);
                            alanlar["DANIŞMAN ONAY DEĞERİ"] = OnayYazisiniTemizle(hucreler[1]);
                        }

                        // İmza / Kaşe hücresi birleştirilmiş tek hücre ve başlığın yanında değer hücresi yok
                        // bu yüzden başlık değer çifti olarak okunamaz hücrenin içindeki yazıya ve resme doğrudan bakıyoruz
                        foreach (var hucre in satir.Elements<TableCell>())
                        {
                            string hucreYazisi = hucre.InnerText.Trim();
                            if (hucreYazisi.StartsWith("İmza") && hucreYazisi.Contains("Kaşe"))
                            {
                                string imza = System.Text.RegularExpressions.Regex.Replace(hucreYazisi, @"İmza\s*/\s*Kaşe", "").Trim();
                                alanlar["İmza / Kaşe"] = (imza + (hucre.Descendants<Drawing>().Any() ? " [RESİM]" : "")).Trim();
                            }
                        }

                        // hücreler başlık değer başlık değer sırasında olduğu için ikişer olarak tutuyoruz
                        for (int i = 0; i + 1 < hucreler.Count; i += 2)
                        {
                            // gerçek şablonda İKAMETGÂH yazıyor Â harfini A ya çeviriyoruz böylece kodun aradığı İKAMETGAH başlığıyla eşleşir
                            string baslik = hucreler[i].Replace('Â', 'A').Replace('â', 'a');
                            string deger = hucreler[i + 1];

                            // başlığı boş olan hücreleri atlıyoruz
                            if (baslik != "")
                            {
                                alanlar[baslik] = deger; // ve alanlar sözlüğüne atıyoruz
                            }
                        }
                    }
                }
            }

            return alanlar;
        }
    
        // onay hücresindeki hazır yazıları (Belge üzerindeki ... arz ederim, Adı: Soyadı: Tarih: İmza:) atıyoruz geriye elle yazılan kalır
        private static string OnayYazisiniTemizle(string yazi)
        {
            yazi = System.Text.RegularExpressions.Regex.Replace(yazi, @"Belge.*?arz\s*ederim", "", System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            yazi = System.Text.RegularExpressions.Regex.Replace(yazi, @"\b(Adı|Soyadı|Tarih|İmza)\b\s*:?", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return yazi.Trim();
        }
    }
}
