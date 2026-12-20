using System.Globalization;
using StajYonetimSistemi.Validation;

namespace StajYonetimSistemi.Services
{
    // öğrencinin seçtiği staj tarihlerini belgedeki tarihlerle karşılaştırır ve staj günü sayısını hesaplar
    public class StajGunKontrolu
    {
        private readonly StajGunHesaplayici hesaplayici; // gün sayan servis

        public StajGunKontrolu(StajGunHesaplayici hesaplayici)
        {
            this.hesaplayici = hesaplayici;
        }

        // sonuç geçerliyse Uyari alanında hesaplanan gün sayısı yazar
        public Sonuc Kontrol(Ek16Bilgi bilgi, DateTime baslangic, DateTime bitis, List<DayOfWeek> gunler)
        {
            if (bitis.Date < baslangic.Date)
            {
                return new Sonuc(false, "bitiş tarihi başlangıçtan önce olamaz");
            }

            // belgedeki tarihler gg/aa/yyyy biçiminde yazılı, çevirmeyi deniyoruz
            bool baslangicTamam = DateTime.TryParseExact(bilgi.StajBaslangic.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime belgeBaslangic);
            bool bitisTamam = DateTime.TryParseExact(bilgi.StajBitis.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime belgeBitis);
            if (!baslangicTamam || !bitisTamam)
            {
                return new Sonuc(false, "belgedeki staj tarihleri gg/aa/yyyy biçiminde değil");
            }

            // öğrencinin seçtiği tarihlerle belgedekiler aynı olmalı
            if (belgeBaslangic.Date != baslangic.Date || belgeBitis.Date != bitis.Date)
            {
                return new Sonuc(false, "belgedeki tarihler (" + bilgi.StajBaslangic + " - " + bilgi.StajBitis + ") seçilen tarihlerle uyuşmuyor");
            }

            int gunSayisi = hesaplayici.Hesapla(baslangic, bitis, gunler);
            return new Sonuc(true, "Gecerli", gunSayisi + " gün hesaplandı");
        }
    }
}