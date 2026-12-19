using DocumentFormat.OpenXml.Packaging; // docx dosyasını oluşturmak için
using DocumentFormat.OpenXml.Wordprocessing; // paragraf, tablo, satır gibi parçalar için
using DocumentFormat.OpenXml; // WordprocessingDocumentType gibi temel türler için

namespace StajYonetimSistemi.Services
{
    // tamamlanan bir başvurunun bilgilerinden Ek-17 Word belgesi üretir
    public class Ek17Uretici
    {
        // öğrenci bilgilerini alır docx dosyasını bayt dizisi olarak döndürür
        public byte[] Uret(Ek17Bilgi bilgi)
        {
            using var akis = new MemoryStream(); // dosyayı diske değil belleğe yazıyoruz

            using (var belge = WordprocessingDocument.Create(akis, WordprocessingDocumentType.Document))
            {
                var anaBolum = belge.AddMainDocumentPart(); // belgenin ana içeriği
                anaBolum.Document = new Document(new Body());
                var govde = anaBolum.Document.Body!;

                govde.Append(Baslik("EK-17"));

                // iki sütunlu, kenarlıklı tablo: soldaki alan adı sağdaki değer
                var tablo = new Table(
                    new TableProperties(
                        new TableBorders(
                            new TopBorder { Val = BorderValues.Single, Size = 4 },
                            new BottomBorder { Val = BorderValues.Single, Size = 4 },
                            new LeftBorder { Val = BorderValues.Single, Size = 4 },
                            new RightBorder { Val = BorderValues.Single, Size = 4 },
                            new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4 },
                            new InsideVerticalBorder { Val = BorderValues.Single, Size = 4 })));

                tablo.Append(Satir("Ad Soyad", bilgi.AdSoyad));
                tablo.Append(Satir("Öğrenci No", bilgi.OgrenciNo));
                tablo.Append(Satir("TC Kimlik No", bilgi.TcKimlikNo));
                tablo.Append(Satir("Uyruk", bilgi.Uyruk));
                tablo.Append(Satir("Doğum Tarihi", bilgi.DogumTarihi));
                tablo.Append(Satir("Adres", bilgi.Adres));
                tablo.Append(Satir("Bölüm", bilgi.Bolum));
                tablo.Append(Satir("Telefon", bilgi.Telefon));
                tablo.Append(Satir("E-posta", bilgi.Eposta));

                govde.Append(tablo);
                anaBolum.Document.Save(); // içeriği dosyaya yazar
            } // burada belge kapanır, bayt dizisi ancak bundan sonra tamamdır

            return akis.ToArray();
        }

        // ortalanmış kalın başlık paragrafı oluşturur
        private Paragraph Baslik(string metin)
        {
            return new Paragraph(
                new ParagraphProperties(new Justification { Val = JustificationValues.Center }),
                new Run(new RunProperties(new Bold(), new FontSize { Val = "32" }), new Text(metin)));
        }

        // tabloya alan adı kalın, değer normal olan bir satır oluşturur
        private TableRow Satir(string alan, string deger)
        {
            return new TableRow(
                new TableCell(new Paragraph(new Run(new RunProperties(new Bold()), new Text(alan)))),
                new TableCell(new Paragraph(new Run(new Text(deger)))));
        }
    }
}