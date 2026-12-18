#if WINDOWS // bu dosya sadece Windows ta derlenir Mac ve Linux ta Windows OCR yok
using System.Runtime.InteropServices.WindowsRuntime; // AsBuffer için
using Windows.Graphics.Imaging;

namespace StajYonetimSistemi.Services
{
    // fotoğrafı OCR için hazırlar sayfayı bulur düzleştirir gölgeyi siler
    public static class ResimHazirlayici
    {
        // OCR in en iyi okuduğu boyut sayfanın uzun kenarı bu kadar piksel olsun
        private const int HedefUzunKenar = 1750;

        public static SoftwareBitmap Hazirla(SoftwareBitmap kaynak, bool duzlestir, bool esikle, int ceyrekDonus)
        {
            int en = kaynak.PixelWidth;
            int boy = kaynak.PixelHeight;
            var px = new byte[en * boy * 4]; // mavi yeşil kırmızı saydamlık
            kaynak.CopyToBuffer(px.AsBuffer());

            // gri tonlamaya çeviriyoruz
            var gri = new float[en * boy];
            for (int i = 0; i < gri.Length; i++)
            {
                gri[i] = 0.114f * px[i * 4] + 0.587f * px[i * 4 + 1] + 0.299f * px[i * 4 + 2];
            }

            // resim yan ya da ters çekilmişse çeyrek tur döndürüyoruz 0 dönmez 1 sağa 2 ters 3 sola
            for (int d = 0; d < ceyrekDonus; d++)
            {
                var dondu = new float[gri.Length];
                for (int y = 0; y < boy; y++)
                {
                    for (int x = 0; x < en; x++)
                    {
                        dondu[x * boy + (boy - 1 - y)] = gri[y * en + x]; // saat yönünde 90 derece
                    }
                }
                gri = dondu;
                (en, boy) = (boy, en);
            }

            // önce sayfanın dört köşesini buluyoruz
            var koseler = duzlestir
                ? SayfaKoseleriniBul(gri, en, boy)
                : new[] { (0.0, 0.0), ((double)en - 1, 0.0), ((double)en - 1, (double)boy - 1), (0.0, (double)boy - 1) };

            // köşelerden sayfanın gerçek en ve boyunu tahmin ediyoruz
            double ust = Mesafe(koseler[0], koseler[1]);
            double alt = Mesafe(koseler[3], koseler[2]);
            double sol = Mesafe(koseler[0], koseler[3]);
            double sag = Mesafe(koseler[1], koseler[2]);
            double sayfaEn = (ust + alt) / 2;
            double sayfaBoy = (sol + sag) / 2;
            double olcek = HedefUzunKenar / Math.Max(sayfaEn, sayfaBoy);
            int cikisEn = Math.Max(200, (int)(sayfaEn * olcek));
            int cikisBoy = Math.Max(200, (int)(sayfaBoy * olcek));

            // sayfayı düz dikdörtgen haline getiriyoruz perspektif düzeltme
            float[] duz = Duzlestir(gri, en, boy, koseler, cikisEn, cikisBoy);

            // sayfa hafif yana yatıksa döndürüp düzeltiyoruz
            duz = EgikligiDuzelt(duz, cikisEn, cikisBoy);

            // soluk baskıda en koyu ve en açık değerleri uç noktalara çekiyoruz
            // KontrastiAc(duz); // denemede fotoğraflarda sonucu kötüleştirdi kapalı

            // gölge ve ışık farkını siliyoruz her pikseli çevresindeki ortalamaya göre siyah ya da beyaz yapıyoruz
            var cikis = esikle ? YerelEsikle(duz, cikisEn, cikisBoy) : GriyiBgraYap(duz);

            KenarlariBeyazlat(cikis, cikisEn, cikisBoy); // resmin en dış kenarındaki siyah arka plan ve masa izlerini siliyoruz

            var sonuc = SoftwareBitmap.CreateCopyFromBuffer(cikis.AsBuffer(), BitmapPixelFormat.Bgra8, cikisEn, cikisBoy, BitmapAlphaMode.Premultiplied);

            return sonuc;
        }

        private static double Mesafe((double X, double Y) a, (double X, double Y) b)
        {
            return Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        }

        // parlak (beyaz kağıt) bölgenin en büyük parçasını bulup dört köşesini döndürür sıra sol-üst sağ-üst sağ-alt sol-alt
        private static (double X, double Y)[] SayfaKoseleriniBul(float[] gri, int en, int boy)
        {
            // hız için küçültülmüş bir kopya üzerinde çalışıyoruz
            int adim = Math.Max(1, Math.Max(en, boy) / 500);
            int kw = en / adim, kh = boy / adim;
            var kucuk = new float[kw * kh];
            for (int y = 0; y < kh; y++)
            {
                for (int x = 0; x < kw; x++)
                {
                    kucuk[y * kw + x] = gri[(y * adim) * en + (x * adim)];
                }
            }

            float esik = OtsuEsigi(kucuk);
            var parlak = new bool[kw * kh];
            for (int i = 0; i < parlak.Length; i++)
            {
                parlak[i] = kucuk[i] > esik;
            }

            // bağlı parçaları buluyoruz en büyüğünü alıyoruz
            var etiket = new int[kw * kh];
            int enBuyukEtiket = 0, enBuyukBoyut = 0, simdikiEtiket = 0;
            var kuyruk = new Queue<int>();
            for (int i = 0; i < parlak.Length; i++)
            {
                if (!parlak[i] || etiket[i] != 0)
                {
                    continue;
                }
                simdikiEtiket++;
                int boyut = 0;
                etiket[i] = simdikiEtiket;
                kuyruk.Enqueue(i);
                while (kuyruk.Count > 0)
                {
                    int p = kuyruk.Dequeue();
                    boyut++;
                    int px = p % kw, py = p / kw;
                    if (px > 0 && parlak[p - 1] && etiket[p - 1] == 0) { etiket[p - 1] = simdikiEtiket; kuyruk.Enqueue(p - 1); }
                    if (px < kw - 1 && parlak[p + 1] && etiket[p + 1] == 0) { etiket[p + 1] = simdikiEtiket; kuyruk.Enqueue(p + 1); }
                    if (py > 0 && parlak[p - kw] && etiket[p - kw] == 0) { etiket[p - kw] = simdikiEtiket; kuyruk.Enqueue(p - kw); }
                    if (py < kh - 1 && parlak[p + kw] && etiket[p + kw] == 0) { etiket[p + kw] = simdikiEtiket; kuyruk.Enqueue(p + kw); }
                }
                if (boyut > enBuyukBoyut)
                {
                    enBuyukBoyut = boyut;
                    enBuyukEtiket = simdikiEtiket;
                }
            }

            // parça resmin dörtte birinden küçükse sayfa bulunamadı demektir tüm resmi alıyoruz
            if (enBuyukBoyut < kw * kh / 4)
            {
                return new[] { (0.0, 0.0), ((double)en - 1, 0.0), ((double)en - 1, (double)boy - 1), (0.0, (double)boy - 1) };
            }

            // dört köşe parçanın çapraz yönlerdeki en uç noktalarıdır
            double enKucukToplam = double.MaxValue, enBuyukToplam = double.MinValue, enKucukFark = double.MaxValue, enBuyukFark = double.MinValue;
            (double X, double Y) sa = (0, 0), sg = (0, 0), ga = (0, 0), gs = (0, 0);
            for (int i = 0; i < etiket.Length; i++)
            {
                if (etiket[i] != enBuyukEtiket)
                {
                    continue;
                }
                double x = (i % kw) * adim, y = (i / kw) * adim;
                if (x + y < enKucukToplam) { enKucukToplam = x + y; sa = (x, y); } // sol üst
                if (x + y > enBuyukToplam) { enBuyukToplam = x + y; ga = (x, y); } // sağ alt
                if (x - y > enBuyukFark) { enBuyukFark = x - y; sg = (x, y); } // sağ üst
                if (x - y < enKucukFark) { enKucukFark = x - y; gs = (x, y); } // sol alt
            }
            return new[] { sa, sg, ga, gs };
        }

        // Otsu yöntemi ile koyu ve açık bölgeyi ayıran eşik değerini bulur
        private static float OtsuEsigi(float[] gri)
        {
            var histogram = new int[256];
            foreach (var g in gri)
            {
                histogram[Math.Clamp((int)g, 0, 255)]++;
            }
            long toplam = gri.Length;
            double toplamDeger = 0;
            for (int i = 0; i < 256; i++) toplamDeger += i * (double)histogram[i];
            double solToplam = 0, enIyi = -1;
            long solSayi = 0;
            int enIyiEsik = 128;
            for (int t = 0; t < 256; t++)
            {
                solSayi += histogram[t];
                if (solSayi == 0) continue;
                long sagSayi = toplam - solSayi;
                if (sagSayi == 0) break;
                solToplam += t * (double)histogram[t];
                double solOrt = solToplam / solSayi;
                double sagOrt = (toplamDeger - solToplam) / sagSayi;
                double varyans = (double)solSayi * sagSayi * (solOrt - sagOrt) * (solOrt - sagOrt);
                if (varyans > enIyi)
                {
                    enIyi = varyans;
                    enIyiEsik = t;
                }
            }
            return enIyiEsik;
        }

        // dört köşeyi düz bir dikdörtgene çeviren perspektif dönüşümü uygular
        private static float[] Duzlestir(float[] gri, int en, int boy, (double X, double Y)[] k, int cw, int ch)
        {
            // hedef dikdörtgenin köşeleri (u,v) kaynak köşeleri (x,y) 8 bilinmeyenli denklem
            double[,] a = new double[8, 9];
            var hedef = new (double U, double V)[] { (0, 0), (cw - 1, 0), (cw - 1, ch - 1), (0, ch - 1) };
            for (int i = 0; i < 4; i++)
            {
                double u = hedef[i].U, v = hedef[i].V, x = k[i].X, y = k[i].Y;
                a[2 * i, 0] = u; a[2 * i, 1] = v; a[2 * i, 2] = 1; a[2 * i, 3] = 0; a[2 * i, 4] = 0; a[2 * i, 5] = 0; a[2 * i, 6] = -u * x; a[2 * i, 7] = -v * x; a[2 * i, 8] = x;
                a[2 * i + 1, 0] = 0; a[2 * i + 1, 1] = 0; a[2 * i + 1, 2] = 0; a[2 * i + 1, 3] = u; a[2 * i + 1, 4] = v; a[2 * i + 1, 5] = 1; a[2 * i + 1, 6] = -u * y; a[2 * i + 1, 7] = -v * y; a[2 * i + 1, 8] = y;
            }
            var h = Coz(a);

            var cikis = new float[cw * ch];
            for (int v = 0; v < ch; v++)
            {
                for (int u = 0; u < cw; u++)
                {
                    double w = h[6] * u + h[7] * v + 1;
                    double x = (h[0] * u + h[1] * v + h[2]) / w;
                    double y = (h[3] * u + h[4] * v + h[5]) / w;
                    cikis[v * cw + u] = Ornekle(gri, en, boy, x, y);
                }
            }
            return cikis;
        }

        // gauss yok etme ile 8 bilinmeyenli denklemi çözer
        private static double[] Coz(double[,] a)
        {
            for (int s = 0; s < 8; s++)
            {
                int pivot = s;
                for (int r = s + 1; r < 8; r++)
                {
                    if (Math.Abs(a[r, s]) > Math.Abs(a[pivot, s])) pivot = r;
                }
                for (int c = 0; c < 9; c++)
                {
                    (a[s, c], a[pivot, c]) = (a[pivot, c], a[s, c]);
                }
                for (int r = 0; r < 8; r++)
                {
                    if (r == s) continue;
                    double oran = a[r, s] / a[s, s];
                    for (int c = s; c < 9; c++) a[r, c] -= oran * a[s, c];
                }
            }
            var sonuc = new double[8];
            for (int i = 0; i < 8; i++) sonuc[i] = a[i, 8] / a[i, i];
            return sonuc;
        }

        // iki doğrusal ara değerleme ile ondalıklı konumdaki parlaklığı verir
        private static float Ornekle(float[] gri, int en, int boy, double x, double y)
        {
            if (x < 0) x = 0;
            if (y < 0) y = 0;
            if (x > en - 1.001) x = en - 1.001;
            if (y > boy - 1.001) y = boy - 1.001;
            int x0 = (int)x, y0 = (int)y;
            double fx = x - x0, fy = y - y0;
            float a = gri[y0 * en + x0], b = gri[y0 * en + x0 + 1];
            float c = gri[(y0 + 1) * en + x0], d = gri[(y0 + 1) * en + x0 + 1];
            return (float)(a * (1 - fx) * (1 - fy) + b * fx * (1 - fy) + c * (1 - fx) * fy + d * fx * fy);
        }

        // tablo çizgileri ve yazı satırları yataysa satır başına düşen koyu piksel sayısı çok oynak olur
        // en oynak olduğu açıyı bulup resmi o kadar döndürüyoruz
        private static float[] EgikligiDuzelt(float[] gri, int en, int boy)
        {
            // hız için üç kat küçültüp koyu pikselleri işaretliyoruz
            int k = 3;
            int kw = en / k, kh = boy / k;
            var koyu = new bool[kw * kh];
            double ortalama = 0;
            for (int i = 0; i < gri.Length; i += 7) ortalama += gri[i];
            ortalama /= (gri.Length + 6) / 7;
            for (int y = 0; y < kh; y++)
                for (int x = 0; x < kw; x++)
                    koyu[y * kw + x] = gri[(y * k) * en + (x * k)] < ortalama * 0.7;

            double enIyiAci = 0, enIyiPuan = -1;
            for (double aci = -10; aci <= 10.001; aci += 0.5)
            {
                double egim = Math.Tan(aci * Math.PI / 180);
                var satirlar = new int[kh * 3];
                for (int y = 0; y < kh; y++)
                {
                    for (int x = 0; x < kw; x++)
                    {
                        if (!koyu[y * kw + x]) continue;
                        int yy = (int)Math.Round(y + (x - kw / 2) * egim) + kh;
                        if (yy >= 0 && yy < satirlar.Length) satirlar[yy]++;
                    }
                }
                double puan = 0;
                foreach (int c in satirlar) puan += (double)c * c;
                if (puan > enIyiPuan) { enIyiPuan = puan; enIyiAci = aci; }
            }

            if (Math.Abs(enIyiAci) < 1.0)
            {
                return gri; // zaten düz
            }

            // resmi merkez etrafında bulunan açının tersi kadar döndürüyoruz boş kalan yerler beyaz
            double rad = enIyiAci * Math.PI / 180;
            double cos = Math.Cos(rad), sin = Math.Sin(rad);
            double cx = en / 2.0, cy = boy / 2.0;
            var cikis = new float[gri.Length];
            for (int y = 0; y < boy; y++)
            {
                for (int x = 0; x < en; x++)
                {
                    // hedefteki noktanın kaynaktaki yeri
                    double sx = cx + (x - cx) * cos - (y - cy) * sin;
                    double sy = cy + (x - cx) * sin + (y - cy) * cos;
                    cikis[y * en + x] = (sx < 0 || sy < 0 || sx > en - 1.001 || sy > boy - 1.001) ? 255f : Ornekle(gri, en, boy, sx, sy);
                }
            }
            return cikis;
        }

        // parlaklığın yüzde 2 ile yüzde 98 aralığını 0 ile 255 e yayar soluk ya da silik resimler koyulaşır
        private static void KontrastiAc(float[] gri)
        {
            var histogram = new int[256];
            foreach (var g in gri) histogram[Math.Clamp((int)g, 0, 255)]++;
            int alt = 0, ust = 255, toplam = 0;
            int hedef = gri.Length / 50;
            for (int i = 0; i < 256; i++) { toplam += histogram[i]; if (toplam >= hedef) { alt = i; break; } }
            toplam = 0;
            for (int i = 255; i >= 0; i--) { toplam += histogram[i]; if (toplam >= hedef) { ust = i; break; } }
            if (ust - alt < 30)
            {
                return; // zaten çok düz bir resim bozmayalım
            }
            for (int i = 0; i < gri.Length; i++)
            {
                gri[i] = Math.Clamp((gri[i] - alt) * 255f / (ust - alt), 0f, 255f);
            }
        }

        // resmin dış kenarına yakın yüzde birlik şeridi beyaza boyar
        private static void KenarlariBeyazlat(byte[] bgra, int en, int boy)
        {
            int pay = Math.Max(2, Math.Min(en, boy) / 100);
            for (int y = 0; y < boy; y++)
            {
                for (int x = 0; x < en; x++)
                {
                    if (x < pay || y < pay || x >= en - pay || y >= boy - pay)
                    {
                        int i = (y * en + x) * 4;
                        bgra[i] = bgra[i + 1] = bgra[i + 2] = 255;
                    }
                }
            }
        }

        // eşikleme yapmadan gri tonlu resmi OCR in anlayacağı biçime çevirir
        private static byte[] GriyiBgraYap(float[] gri)
        {
            var cikis = new byte[gri.Length * 4];
            for (int i = 0; i < gri.Length; i++)
            {
                byte deger = (byte)Math.Clamp((int)gri[i], 0, 255);
                cikis[i * 4] = cikis[i * 4 + 1] = cikis[i * 4 + 2] = deger;
                cikis[i * 4 + 3] = 255;
            }
            return cikis;
        }

        // her pikseli çevresindeki bölgenin ortalamasıyla kıyaslar ortalamadan belirgin koyuysa siyah değilse beyaz
        private static byte[] YerelEsikle(float[] gri, int en, int boy)
        {
            // toplam tablosu ile her pikselin çevresindeki ortalamayı hızlı buluyoruz
            var toplam = new double[(en + 1) * (boy + 1)];
            for (int y = 0; y < boy; y++)
            {
                double satirToplam = 0;
                for (int x = 0; x < en; x++)
                {
                    satirToplam += gri[y * en + x];
                    toplam[(y + 1) * (en + 1) + (x + 1)] = toplam[y * (en + 1) + (x + 1)] + satirToplam;
                }
            }

            int yaricap = Math.Max(15, en / 40); // pencere yarıçapı
            var cikis = new byte[en * boy * 4];
            for (int y = 0; y < boy; y++)
            {
                int y1 = Math.Max(0, y - yaricap), y2 = Math.Min(boy, y + yaricap + 1);
                for (int x = 0; x < en; x++)
                {
                    int x1 = Math.Max(0, x - yaricap), x2 = Math.Min(en, x + yaricap + 1);
                    double alan = (double)(x2 - x1) * (y2 - y1);
                    double s = toplam[y2 * (en + 1) + x2] - toplam[y1 * (en + 1) + x2] - toplam[y2 * (en + 1) + x1] + toplam[y1 * (en + 1) + x1];
                    double ortalama = s / alan;
                    // ortalamanın yüzde 15 altındaysa mürekkep sayıyoruz
                    byte deger = gri[y * en + x] < ortalama * 0.85 ? (byte)0 : (byte)255;
                    int i = (y * en + x) * 4;
                    cikis[i] = cikis[i + 1] = cikis[i + 2] = deger;
                    cikis[i + 3] = 255;
                }
            }
            return cikis;
        }
    }
}
#endif
