namespace StajYonetimSistemi.Validation;

// öğrenci ve danışman onay alanları boş olmalı bunu kontrol eder
public class BosOlmaliDogrulayici : Kural
// Kural sınıfından türer kalıtım
{
    public override Sonuc Dogrula(string deger)
    // Kural'daki abstract Dogrula'yı "boş olmalı" kuralıyla doldurur çok biçimlilik
    {
        if (string.IsNullOrWhiteSpace(deger)) // hiçbir şey yazılmamışsa kural sağlanır
        {
            return new Sonuc(true, "boş");
        }

        return new Sonuc(false, "boş olmalı ama doldurulmuş");
    }
}
