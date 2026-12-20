namespace StajYonetimSistemi.Services
{
    // iki tarih arasında seçilen haftalık günlere denk gelen ve resmi tatile denk gelmeyen staj günlerini sayar
    public class StajGunHesaplayici
    {
        // her yıl aynı tarihe denk gelen resmi tatiller (ay, gün)
        private static readonly (int Ay, int Gun)[] SabitTatiller =
        {
            (1, 1),   // yılbaşı
            (4, 23),  // ulusal egemenlik ve çocuk bayramı
            (5, 1),   // emek ve dayanışma günü
            (5, 19),  // gençlik ve spor bayramı
            (7, 15),  // demokrasi ve milli birlik günü
            (8, 30),  // zafer bayramı
            (10, 29)  // cumhuriyet bayramı
        };

        // tarihi her yıl değişen dini bayramlar, yıl eklendikçe buraya yazılır
        private static readonly DateTime[] DiniTatiller =
        {
            new DateTime(2026, 3, 20), new DateTime(2026, 3, 21), new DateTime(2026, 3, 22), // ramazan bayramı 2026
            new DateTime(2026, 5, 27), new DateTime(2026, 5, 28), new DateTime(2026, 5, 29), new DateTime(2026, 5, 30), // kurban bayramı 2026
            new DateTime(2027, 3, 9), new DateTime(2027, 3, 10), new DateTime(2027, 3, 11), // ramazan bayramı 2027 (Diyanet takvimi, arife 8 Mart)
            new DateTime(2027, 5, 16), new DateTime(2027, 5, 17), new DateTime(2027, 5, 18), new DateTime(2027, 5, 19) // kurban bayramı 2027 (arife 15 Mayıs)
        };

        // dini bayramların tanımlı olduğu yıllar buna göre uyarı veriyoruz yeni yıl eklenince buraya da eklenmeli
        public static readonly int[] DiniTatilYillari = { 2026, 2027 };

        // başlangıç ve bitiş dahil, seçilen günlerden tatil olmayanların sayısını döndürür
        public int Hesapla(DateTime baslangic, DateTime bitis, List<DayOfWeek> calisilanGunler)
        {
            int sayac = 0;

            // başlangıçtan bitişe kadar her günü tek tek gezip kuralları kontrol ediyoruz
            for (DateTime gun = baslangic.Date; gun <= bitis.Date; gun = gun.AddDays(1))
            {
                if (calisilanGunler.Contains(gun.DayOfWeek) && !ResmiTatilMi(gun))
                {
                    sayac++;
                }
            }

            return sayac;
        }

        // verilen günün resmi tatil olup olmadığını söyler
        public bool ResmiTatilMi(DateTime gun)
        {
            bool sabitMi = SabitTatiller.Any(t => t.Ay == gun.Month && t.Gun == gun.Day);
            bool diniMi = DiniTatiller.Contains(gun.Date);
            return sabitMi || diniMi;
        }
    }
}