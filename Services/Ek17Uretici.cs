using System.Globalization; // büyük harfe Türkçe kurallarıyla çevirmek için
using System.Text.RegularExpressions; // öğretim yılından 2025-2026 yazısını ayıklamak için
using DocumentFormat.OpenXml; // temel türler için
using DocumentFormat.OpenXml.Packaging; // xlsx dosyasını oluşturmak için
using DocumentFormat.OpenXml.Spreadsheet; // sayfa, satır, hücre, stil gibi parçalar için

namespace StajYonetimSistemi.Services
{
    // tamamlanan başvuruların bilgilerinden MF-OGR-EK-17 Staj Başvuru Listesi Excel dosyasını üretir
    public class Ek17Uretici
    {
        // şablonda her zaman en az 17 satır var dolu olmayanlar boş kalır
        private const int EnAzSatir = 17;

        // hücre stillerinin sıra numaraları aşağıdaki Stiller metodundaki sırayla aynı
        private const uint StilNormal = 0;
        private const uint StilBuyukBaslik = 1; // üstteki üniversite bölüm başlığı
        private const uint StilKalinOrta = 2; // Öğrenci Bilgileri gibi grup başlıkları
        private const uint StilSutunBasligi = 3; // Adı Soyadı gibi sütun başlıkları
        private const uint StilVeri = 4; // ortalı kenarlıklı veri hücresi
        private const uint StilVeriSol = 5; // sola yaslı kenarlıklı veri hücresi
        private const uint StilNot = 6; // dipnot yazıları eğik
        private const uint StilEtiket = 7; // Tarih: gibi kalın etiketler

        private static readonly string[] Harfler = { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L" };

        // tamamlanan öğrencilerin bilgilerini alır xlsx dosyasını bayt dizisi olarak döndürür
        public byte[] Uret(List<Ek17Bilgi> liste)
        {
            using var akis = new MemoryStream(); // dosyayı diske değil belleğe yazıyoruz

            using (var belge = SpreadsheetDocument.Create(akis, SpreadsheetDocumentType.Workbook))
            {
                var kitapBolumu = belge.AddWorkbookPart();
                kitapBolumu.Workbook = new Workbook();

                var stilBolumu = kitapBolumu.AddNewPart<WorkbookStylesPart>();
                stilBolumu.Stylesheet = Stiller();
                stilBolumu.Stylesheet.Save();

                var sayfaBolumu = kitapBolumu.AddNewPart<WorksheetPart>();
                sayfaBolumu.Worksheet = SayfaOlustur(liste);
                sayfaBolumu.Worksheet.Save();

                kitapBolumu.Workbook.AppendChild(new Sheets(new Sheet
                {
                    Id = kitapBolumu.GetIdOfPart(sayfaBolumu),
                    SheetId = 1,
                    Name = "Ek-17"
                }));
                kitapBolumu.Workbook.Save();
            } // burada belge kapanır bayt dizisi ancak bundan sonra tamamdır

            return akis.ToArray();
        }

        // şablondaki tablo ve altındaki yazılar
        private Worksheet SayfaOlustur(List<Ek17Bilgi> liste)
        {
            var tr = new CultureInfo("tr-TR");
            var ilk = liste.Count > 0 ? liste[0] : new Ek17Bilgi();

            // üst başlık bölüm adından kurulur: KOCAELİ ÜNİVERSİTESİ YAZILIM MÜHENDİSLİĞİ BÖLÜMÜ
            string bolum = ilk.Bolum.Trim() == "" ? "............ MÜHENDİSLİĞİ" : ilk.Bolum.Trim().ToUpper(tr);
            string baslik = "KOCAELİ ÜNİVERSİTESİ " + bolum + " BÖLÜMÜ";

            // dönem yazısı öğretim yılından alınır 2025/2026 Bahar -> 2025-2026
            var yil = Regex.Match(ilk.OgretimYili, @"(\d{4})\s*[/-]\s*(\d{4})");
            string donem = yil.Success ? yil.Groups[1].Value + "-" + yil.Groups[2].Value : "......-......";
            string altBaslik = donem + " EĞİTİM ÖĞRETİM DÖNEMİ STAJ BAŞVURU LİSTESİ";

            var veri = new SheetData();
            var birlesenler = new MergeCells();

            // 1. satır: büyük başlık A-K birleşik sağ üstte form kodu
            veri.Append(SatirYap(1, 30, YuzOlustur(baslik, StilBuyukBaslik, 11), "MF-OGR-EK-17", StilKalinOrta));
            birlesenler.Append(new MergeCell { Reference = "A1:K1" });

            // 2. satır: dönem başlığı
            veri.Append(SatirYap(2, 24, YuzOlustur(altBaslik, StilKalinOrta, 11), "", StilKalinOrta));
            birlesenler.Append(new MergeCell { Reference = "A2:K2" });

            // 3. satır: grup başlıkları
            var grup = new Row { RowIndex = 3, Height = 22, CustomHeight = true };
            for (int i = 0; i < 12; i++)
            {
                string metin = i == 0 ? "Öğrenci Bilgileri" : (i == 6 ? "Staj Bilgileri" : (i == 11 ? "İşletme Bilgileri" : ""));
                grup.Append(Hucre(Harfler[i] + "3", metin, StilKalinOrta));
            }
            veri.Append(grup);
            birlesenler.Append(new MergeCell { Reference = "A3:F3" });
            birlesenler.Append(new MergeCell { Reference = "G3:K3" });

            // 4. satır: sütun başlıkları
            string[] basliklar =
            {
                "Sıra No", "Adı", "Soyadı", "* T.C. No\nUyruğu", "Doğum Tarihi", "**Sağlık Yardım Statüsü",
                "Staj Başlangıç Tarihi", "Staj Bitiş Tarihi", "Staj Yaptığı Gün Sayısı", "Devam Etmediği Günler",
                "***Yurtdışı Stajı mı? (E/H)", "İşletme Adı-Adresi"
            };
            var sutunSatiri = new Row { RowIndex = 4, Height = 54, CustomHeight = true };
            for (int i = 0; i < 12; i++)
            {
                sutunSatiri.Append(Hucre(Harfler[i] + "4", basliklar[i], StilSutunBasligi));
            }
            veri.Append(sutunSatiri);

            // 5. satırdan itibaren öğrenciler şablon gibi en az 17 satır çiziyoruz
            int satirSayisi = Math.Max(EnAzSatir, liste.Count);
            for (int i = 0; i < satirSayisi; i++)
            {
                uint no = (uint)(5 + i);
                bool dolu = i < liste.Count;
                var b = dolu ? liste[i] : new Ek17Bilgi();

                // 99 ile başlayan numara yabancı uyrukludur uyruk numaranın altına yazılır
                string kimlik = b.TcKimlikNo;
                if (b.TcKimlikNo.StartsWith("99") && b.Uyruk.Trim() != "")
                {
                    kimlik = b.TcKimlikNo + "\n" + b.Uyruk.Trim();
                }
                string isletme = (b.IsletmeAdi + (b.IsletmeAdresi == "" ? "" : "\n" + b.IsletmeAdresi)).Trim();

                string[] metinler =
                {
                    (i + 1).ToString(), b.Adi, b.Soyadi, kimlik, b.DogumTarihi, b.SaglikYardimi,
                    b.StajBaslangic, b.StajBitis, b.StajGunSayisi, b.DevamEtmedigiGunler, b.Yurtdisi, isletme
                };

                var satir = new Row { RowIndex = no, Height = dolu ? 48 : 20, CustomHeight = true };
                for (int s = 0; s < 12; s++)
                {
                    satir.Append(Hucre(Harfler[s] + no, metinler[s], s == 11 ? StilVeriSol : StilVeri));
                }
                veri.Append(satir);
            }

            // tablonun altındaki dipnotlar
            uint son = (uint)(4 + satirSayisi);
            veri.Append(TekHucreliSatir(son + 1, "A", "* 99 ile başlayan T.C. Numaraları Yabancı Uyruk olup, uyruk bilgisinin yazılması gerekmektedir.", StilNot));
            veri.Append(TekHucreliSatir(son + 2, "A", "**Ek-16 formunda öğrencinin işaretlediği rakam yazılacaktır. (25 Yaşından Gün Almış Erkek Öğrenciler 6 nolu Sağlık Statüsünü İşaretler)", StilNot));
            veri.Append(TekHucreliSatir(son + 3, "A", "*** E İse Öğrenci Kendi İmkanlarıyla SGK Yaptırır", StilNot));

            // en alttaki imza bölümü tarih otomatik dolar gerisini düzenleyen elle yazar
            var tarih = new Row { RowIndex = son + 5 };
            tarih.Append(Hucre("B" + (son + 5), "Tarih :", StilEtiket));
            tarih.Append(Hucre("C" + (son + 5), DateTime.Today.ToString("dd.MM.yyyy"), StilNormal));
            veri.Append(tarih);
            veri.Append(TekHucreliSatir(son + 6, "B", "Düzenleyenin", StilEtiket));
            veri.Append(TekHucreliSatir(son + 7, "B", "Adı-Soyadı:", StilEtiket));
            veri.Append(TekHucreliSatir(son + 8, "B", "Telefon :", StilEtiket));
            veri.Append(TekHucreliSatir(son + 9, "B", "İmza:", StilEtiket));

            // sütun genişlikleri
            double[] genislikler = { 6, 16, 16, 16, 13, 13, 13, 13, 13, 13, 13, 42 };
            var sutunlar = new Columns();
            for (int i = 0; i < 12; i++)
            {
                sutunlar.Append(new Column { Min = (uint)(i + 1), Max = (uint)(i + 1), Width = genislikler[i], CustomWidth = true });
            }

            // yazdırırken tek sayfaya sığsın yatay olsun diye
            var sayfaOzelligi = new SheetProperties(new PageSetupProperties { FitToPage = true });
            var kenarlar = new PageMargins { Left = 0.4, Right = 0.4, Top = 0.5, Bottom = 0.5, Header = 0.3, Footer = 0.3 };
            var sayfaAyari = new PageSetup { PaperSize = 9, Orientation = OrientationValues.Landscape, FitToWidth = 1, FitToHeight = 0 };

            // elemanların sırası xlsx kurallarında sabit: özellik, sütunlar, veri, birleşenler, kenarlar, sayfa ayarı
            return new Worksheet(sayfaOzelligi, sutunlar, veri, birlesenler, kenarlar, sayfaAyari);
        }

        // ilk hücreye metin yazılan A-K gibi bir aralığın her hücresini aynı stille üretir birleşen hücrelerde kenarlık görünsün diye gerekli
        private List<Cell> YuzOlustur(string metin, uint stil, int hucreSayisi)
        {
            var hucreler = new List<Cell>();
            for (int i = 0; i < hucreSayisi; i++)
            {
                hucreler.Add(new Cell { StyleIndex = stil });
            }
            hucreler[0].DataType = CellValues.InlineString;
            hucreler[0].InlineString = new InlineString(new Text(metin) { Space = SpaceProcessingModeValues.Preserve });
            return hucreler;
        }

        // birleşik başlık hücreleri ve sağdaki tek hücre ile bir satır kurar
        private Row SatirYap(uint no, double yukseklik, List<Cell> soldakiler, string sagMetin, uint sagStil)
        {
            var satir = new Row { RowIndex = no, Height = yukseklik, CustomHeight = true };
            for (int i = 0; i < soldakiler.Count; i++)
            {
                soldakiler[i].CellReference = Harfler[i] + no;
                satir.Append(soldakiler[i]);
            }
            satir.Append(Hucre(Harfler[soldakiler.Count] + no, sagMetin, sagStil));
            return satir;
        }

        private Row TekHucreliSatir(uint no, string sutun, string metin, uint stil)
        {
            var satir = new Row { RowIndex = no };
            satir.Append(Hucre(sutun + no, metin, stil));
            return satir;
        }

        // metin yazılı ya da boş bir hücre üretir yazıyı satır içi metin olarak tutuyoruz böylece ayrı bir metin tablosu gerekmez
        private Cell Hucre(string adres, string metin, uint stil)
        {
            var hucre = new Cell { CellReference = adres, StyleIndex = stil };
            if (metin != "")
            {
                hucre.DataType = CellValues.InlineString;
                hucre.InlineString = new InlineString(new Text(metin) { Space = SpaceProcessingModeValues.Preserve });
            }
            return hucre;
        }

        // yazı tipi kalınlık eğiklik boyut kenarlık hizalama stillerini tanımlar sıra numaraları yukarıdaki sabitlerle aynı olmalı
        private Stylesheet Stiller()
        {
            Font YaziTipi(double boyut, bool kalin, bool egik)
            {
                var font = new Font();
                if (kalin) { font.Append(new Bold()); }
                if (egik) { font.Append(new Italic()); }
                font.Append(new FontSize { Val = boyut });
                font.Append(new FontName { Val = "Calibri" });
                return font;
            }

            Border Kenarlik(bool var)
            {
                if (!var)
                {
                    return new Border(new LeftBorder(), new RightBorder(), new TopBorder(), new BottomBorder(), new DiagonalBorder());
                }
                return new Border(
                    new LeftBorder(new Color { Auto = true }) { Style = BorderStyleValues.Thin },
                    new RightBorder(new Color { Auto = true }) { Style = BorderStyleValues.Thin },
                    new TopBorder(new Color { Auto = true }) { Style = BorderStyleValues.Thin },
                    new BottomBorder(new Color { Auto = true }) { Style = BorderStyleValues.Thin },
                    new DiagonalBorder());
            }

            CellFormat Bicim(uint font, uint kenar, HorizontalAlignmentValues yatay)
            {
                return new CellFormat(new Alignment { Horizontal = yatay, Vertical = VerticalAlignmentValues.Center, WrapText = true })
                {
                    FontId = font, BorderId = kenar, FillId = 0, NumberFormatId = 0, FormatId = 0,
                    ApplyFont = true, ApplyBorder = true, ApplyAlignment = true
                };
            }

            var yaziTipleri = new Fonts(
                YaziTipi(10, false, false), // 0 normal
                YaziTipi(10, true, false),  // 1 kalın
                YaziTipi(14, true, false),  // 2 büyük başlık
                YaziTipi(9, true, false),   // 3 sütun başlığı
                YaziTipi(10, false, true)   // 4 eğik dipnot
            ) { Count = 5 };

            var dolgular = new Fills(
                new Fill(new PatternFill { PatternType = PatternValues.None }),
                new Fill(new PatternFill { PatternType = PatternValues.Gray125 })
            ) { Count = 2 };

            var kenarliklar = new Borders(Kenarlik(false), Kenarlik(true)) { Count = 2 };

            var temelBicim = new CellStyleFormats(new CellFormat()) { Count = 1 };

            var bicimler = new CellFormats(
                new CellFormat { FontId = 0, FillId = 0, BorderId = 0, NumberFormatId = 0, FormatId = 0 }, // 0 normal
                Bicim(2, 1, HorizontalAlignmentValues.Center), // 1 büyük başlık
                Bicim(1, 1, HorizontalAlignmentValues.Center), // 2 kalın ortalı kenarlıklı
                Bicim(3, 1, HorizontalAlignmentValues.Center), // 3 sütun başlığı
                Bicim(0, 1, HorizontalAlignmentValues.Center), // 4 veri
                Bicim(0, 1, HorizontalAlignmentValues.Left),   // 5 sola yaslı veri
                new CellFormat { FontId = 4, FillId = 0, BorderId = 0, NumberFormatId = 0, FormatId = 0, ApplyFont = true }, // 6 dipnot
                new CellFormat { FontId = 1, FillId = 0, BorderId = 0, NumberFormatId = 0, FormatId = 0, ApplyFont = true }  // 7 kalın etiket
            ) { Count = 8 };

            return new Stylesheet(yaziTipleri, dolgular, kenarliklar, temelBicim, bicimler);
        }
    }
}
