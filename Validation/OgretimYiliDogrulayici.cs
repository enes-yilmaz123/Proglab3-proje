using System.Globalization;

namespace StajYonetimSistemi.Validation;

// öğretim yılı yazısını kontrol eder örnek 2025/2026 Bahar
public class OgretimYiliDogrulayici : Kural
// Kural sınıfından türer kalıtım
{
    public override Sonuc Dogrula(string deger)
    // Kural'daki abstract Dogrula'yı öğretim yılı kuralıyla doldurur çok biçimlilik
    {
        string[] parcalar = deger.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries); // boşluğa göre yıl kısmı ve dönem kısmı diye ayırıyoruz

        if (parcalar.Length != 2) // yıl ve dönem olmak üzere tam iki parça olmalı
        {
            return new Sonuc(false, "2025/2026 Bahar biçiminde olmalı");
        }

        string[] yillar = parcalar[0].Split('/', '-'); // yıl kısmını / ya da - işaretinden ayırıyoruz

        if (yillar.Length != 2 || !int.TryParse(yillar[0], out int ilkYil) || !int.TryParse(yillar[1], out int ikinciYil))
        // iki parça olmalı ve ikisi de sayı olmalı TryParse çeviremezse false verir
        {
            return new Sonuc(false, "yıllar 2025/2026 gibi sayı olmalı");
        }

        if (ikinciYil != ilkYil + 1) // yıllar ardışık olmalı
        {
            return new Sonuc(false, "yıllar ardışık olmalı örnek 2025/2026");
        }

        string donem = parcalar[1].ToLower(new CultureInfo("tr-TR")); // büyük küçük harf farkı olmasın diye küçültüyoruz Türkçe kültürüyle

        if (donem != "güz" && donem != "bahar") // yarıyıl bilgisi bunlardan biri olmalı
        {
            return new Sonuc(false, "yarıyıl Güz ya da Bahar olmalı");
        }

        return new Sonuc(true, "Gecerli");
    }
}