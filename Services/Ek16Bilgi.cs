namespace StajYonetimSistemi.Services
{
    // belgeden okunan bilgileri düzenli şekilde tutan sınıf
    public class Ek16Bilgi
    {
        public string AdSoyad { get; set; } = ""; // get ile degeri okuyup set ile degeri yazarız başlangıç degeri boş atıyoruz null uyarısı vermemesi icin
        public string TcNo { get; set; } = "";
        public string Uyruk { get; set; } = "";
        public string OgrenciNo { get; set; } = "";
        public string Telefon { get; set; } = "";
        public string Eposta { get; set; } = "";
        public string Adres { get; set; } = "";
        public string Bolum { get; set; } = ""; // belgedeki BÖLÜMÜ hücresi
        public string DogumTarihi { get; set; } = ""; // belgede 15/03/2003 gibi yazılır karşılaştırırken tarihe çeviriyoruz
        public string OncekiStajGunu { get; set; } = ""; // daha önce yaptığı staj gün sayısı
        public string SaglikYardimi { get; set; } = ""; // sağlık yardım statüsü belgede nasıl yazıldıysa öyle tutuyoruz
        public string OgretimYili { get; set; } = ""; 
        public string StajBaslangic { get; set; } = ""; 
        public string StajBitis { get; set; } = ""; 
        public string StajGunSayisi { get; set; } = "";
        public string MuhendisSayisi { get; set; } = "";
        public string IsletmeAdi { get; set; } = ""; // staj yapılan yerin adı Ek-17 de işletme adı olarak kullanılır
        public string IsletmeAdresi { get; set; } = ""; // staj yapılan yerin adresi
        public string Yurtdisi { get; set; } = ""; // Yurtdışı Stajımı? E ya da H
        public string OgrenciOnay { get; set; } = ""; 
        public string DanismanOnay { get; set; } = "";
        public string IsverenAd { get; set; } = "";
        public string IsverenGorev { get; set; } = "";
        public string IsverenEposta { get; set; } = "";
        public string IsverenTelefon { get; set; } = "";
        public string IsverenImza { get; set; } = ""; 
        public bool OnayOkunamadi { get; set; } = false; // pdf de onay kutuları bulunamadıysa true olur
    }
}