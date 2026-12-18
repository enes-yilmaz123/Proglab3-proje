using System.Globalization;

namespace StajYonetimSistemi.Validation;

// adresin Mahalle, Cadde/Sokak, Bina No, Daire No, İlçe/İl sırasıyla ve eksiksiz yazılıp yazılmadığını kontrol eder
public class AdresDogrulayici : Kural
// Kural sınıfından türer kalıtım
{
    // her parçanın adı ve adreste aranacak yazıları sırayla duruyor
    private static readonly (string Ad, string[] Anahtarlar)[] Parcalar =
    {
        ("Mahalle", new[] { "mah" }),
        ("Cadde/Sokak", new[] { "cad", "sok", "sk.", "bulvar", "blv" }),
        ("Bina No", new[] { "no:", "no.", "no " }),
        ("Daire No", new[] { "d:", "d.", "daire" }),
    };

    public override Sonuc Dogrula(string deger)
    // Kural'daki abstract Dogrula'yı adres kuralıyla doldurur çok biçimlilik
    {
        string adres = deger.Trim().ToLower(new CultureInfo("tr-TR")); // büyük küçük harf farkı olmasın diye küçültüyoruz

        if (adres == "") // adres hiç yazılmamışsa
        {
            return new Sonuc(false, "adres boş olamaz");
        }

        int konum = 0; // aramaya nereden başlayacağımızı tutar her parça bir öncekinden sonra gelmeli

        foreach (var (ad, anahtarlar) in Parcalar) // parçaları sırasıyla geziyoruz
        {
            int enYakin = -1; // bu parçanın adreste bulunduğu yer
            string bulunan = "";

            foreach (string anahtar in anahtarlar) // parçanın olası yazılışlarından hangisi konumdan sonra en önce geçiyor
            {
                int yer = adres.IndexOf(anahtar, konum, StringComparison.Ordinal);
                if (yer >= 0 && (enYakin == -1 || yer < enYakin))
                {
                    enYakin = yer;
                    bulunan = anahtar;
                }
            }

            if (enYakin == -1) // hiçbiri bulunamadıysa ya eksik ya da sırası yanlış
            {
                return new Sonuc(false, ad + " eksik ya da sırası yanlış (sıra: Mahalle, Cadde/Sokak, Bina No, Daire No, İlçe/İl). Daire No'yu kısaltmadan 'Daire No: 3' biçiminde yazın");
            }

            konum = enYakin + bulunan.Length; // bir sonraki parçayı bu yazıdan sonra arayacağız
        }

        // son parça ilçe/il daire numarasından sonra gelir ve / ile ayrılır
        string kalan = adres.Substring(konum).Trim();
        int bolme = kalan.LastIndexOf('/'); // son / işaretinin yeri yoksa -1

        string ilce = bolme > 0 ? kalan.Substring(0, bolme).TrimStart("0123456789 ".ToCharArray()) : ""; // başta kalan daire numarasını atıyoruz
        string il = bolme >= 0 ? kalan.Substring(bolme + 1).Trim() : "";

        if (ilce == "" || il == "")
        {
            return new Sonuc(false, "İlçe/İl eksik, İzmit/Kocaeli biçiminde olmalı");
        }

        return new Sonuc(true, "Gecerli");
    }
}