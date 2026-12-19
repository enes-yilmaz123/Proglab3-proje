namespace StajYonetimSistemi.Validation;

// belgedeki staj gün sayısının sistemin hesapladığı gün sayısıyla aynı olup olmadığını kontrol eder
public class StajGunSayisiDogrulayici : Kural
// Kural sınıfından türer kalıtım
{
    private readonly int hesaplananGun;
    // hesaplanan gün dışarıdan değiştirilemesin diye private readonly kapsülleme

    public StajGunSayisiDogrulayici(int hesaplananGun)
    // kurucu metot sistemin hesapladığı gün sayısını alıp saklar
    {
        this.hesaplananGun = hesaplananGun;
    }

    public override Sonuc Dogrula(string deger)
    // deger belgede yazan staj gün sayısı yazısı
    {
        if (!int.TryParse(deger.Trim(), out int belgedekiGun)) // sayıya çeviremezse hata
        {
            return new Sonuc(false, "belgedeki staj gün sayısı okunamadı sayı olmalı");
        }

        if (belgedekiGun != hesaplananGun)
        {
            return new Sonuc(false, "belgede " + belgedekiGun + " gün yazıyor ama seçilen günler ve tarihlere göre hesaplanan " + hesaplananGun + " gün");
        }

        return new Sonuc(true, "Gecerli");
    }
}
