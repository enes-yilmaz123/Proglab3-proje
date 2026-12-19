namespace StajYonetimSistemi.Validation;

// işveren alanları tamamen dolu olmalı bunu kontrol eder
public class DoluOlmaliDogrulayici : Kural
// Kural sınıfından türer kalıtım
{
    public override Sonuc Dogrula(string deger)
    // Kural'daki abstract Dogrula'yı "dolu olmalı" kuralıyla doldurur çok biçimlilik
    {
        if (string.IsNullOrWhiteSpace(deger)) // hiç yazılmamışsa eksik
        {
            return new Sonuc(false, "boş bırakılamaz");
        }

        return new Sonuc(true, "dolu");
    }
}
