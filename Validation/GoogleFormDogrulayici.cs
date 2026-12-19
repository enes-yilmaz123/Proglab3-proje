namespace StajYonetimSistemi.Validation;

// Google Form bağlantısının biçimini kontrol eder
public class GoogleFormDogrulayici : Kural
// Kural sınıfından türer kalıtım
{
    public override Sonuc Dogrula(string deger)
    // Kural'daki abstract Dogrulayı override ile Google Form kuralıyla doldurur
    {
        if (string.IsNullOrWhiteSpace(deger)) // hiç yazılmamışsa ya da sadece boşluksa
        {
            return new Sonuc(false, "zorunlu alan, boş bırakılamaz");
        }

        // yazının geçerli bir adres olup olmadığına bakar
        if (!Uri.TryCreate(deger.Trim(), UriKind.Absolute, out Uri? adres))
        {
            return new Sonuc(false, "geçerli bir bağlantı değil");
        }

        if (adres.Scheme != Uri.UriSchemeHttps) // güvenli olmayan http kabul edilmez
        {
            return new Sonuc(false, "https ile başlamalı");
        }

        // asıl Google Form adresi ya da kısa bağlantı (forms.gle) olmalı
        bool formAdresi = adres.Host == "docs.google.com" && adres.AbsolutePath.StartsWith("/forms/");
        bool kisaAdres = adres.Host == "forms.gle";
        if (!formAdresi && !kisaAdres)
        {
            return new Sonuc(false, "bir Google Form bağlantısı olmalı");
        }

        return new Sonuc(true, "Gecerli");
    }
}