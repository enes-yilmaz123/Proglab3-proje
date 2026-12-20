using System.Globalization;

namespace StajYonetimSistemi.Validation;

// belgenin staj başlangıcından en az 30 gün önce teslim edilip edilmediğini kontrol eder
public class TeslimTarihiDogrulayici : Kural
// Kural sınıfından türer kalıtım
{
    private readonly DateTime teslimTarihi;
    // teslim tarihi dışarıdan değiştirilemesin diye private readonly kapsülleme

    private const int MinGun = 30; // staj başlangıcından en az kaç gün önce teslim edilmeli

    public TeslimTarihiDogrulayici(DateTime teslimTarihi)
    // kurucu metot teslim tarihini alıp saklar Dogrula içinde kullanılır
    {
        this.teslimTarihi = teslimTarihi.Date; // saat kısmını atıyoruz sadece gün lazım
    }

    public override Sonuc Dogrula(string deger)
    // deger staj başlama tarihi yazısı örnek 01/07/2026
    {
        if (!DateTime.TryParseExact(deger.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime baslangic))
        // gün/ay/yıl biçiminde çevirmeye çalışıyoruz çeviremezse false döner
        {
            return new Sonuc(false, "staj başlama tarihi okunamadı gg/aa/yyyy biçiminde olmalı");
        }

        int kalanGun = (baslangic - teslimTarihi).Days; // başlangıca kaç gün var

        if (kalanGun < MinGun) // 30 günden azsa ya da tarih geçmişse uygun değil
        {
            DateTime enGecTeslim = baslangic.AddDays(-MinGun); // bu başlangıç için en geç teslim günü
            DateTime enErkenBaslangic = teslimTarihi.AddDays(MinGun); // bugün teslim edersek staj en erken bu günde başlayabilir

            return new Sonuc(false, "staj başlangıcından en az 30 gün önce teslim edilmeli",
                "önerilen teslim tarihi en geç " + enGecTeslim.ToString("d MMMM yyyy", new CultureInfo("tr-TR")) +
                " ya da staj en erken " + enErkenBaslangic.ToString("d MMMM yyyy", new CultureInfo("tr-TR")) + " tarihinde başlamalı");
            // üçüncü parametre Sonuc taki Uyari alanına gider
        }

        return new Sonuc(true, "Gecerli");
    }
}