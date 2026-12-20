namespace StajYonetimSistemi.Services
{
    // Ek-17 belgesine yazılacak öğrenci bilgilerini düzenli şekilde tutan sınıf
    public class Ek17Bilgi
    {
        public string AdSoyad { get; set; } = "";
        public string Adi { get; set; } = ""; // Ek-17 listesinde ad ve soyad ayrı sütunlarda
        public string Soyadi { get; set; } = "";
        public string OgrenciNo { get; set; } = "";
        public string TcKimlikNo { get; set; } = "";
        public string Uyruk { get; set; } = "";
        public string DogumTarihi { get; set; } = "";
        public string Adres { get; set; } = "";
        public string Bolum { get; set; } = "";
        public string Telefon { get; set; } = "";
        public string Eposta { get; set; } = "";

        // aşağıdakiler öğrencinin yüklediği Ek-16 belgesinden gelir
        public string OgretimYili { get; set; } = "";
        public string SaglikYardimi { get; set; } = ""; // Ek-16 da işaretlenen rakam belge okunamazsa öğrenci kaydındaki Evet Hayır
        public string StajBaslangic { get; set; } = "";
        public string StajBitis { get; set; } = "";
        public string StajGunSayisi { get; set; } = "";
        public string DevamEtmedigiGunler { get; set; } = ""; // Ek-16 da yok Ek-17 de elle doldurulur
        public string Yurtdisi { get; set; } = ""; // E ya da H
        public string IsletmeAdi { get; set; } = "";
        public string IsletmeAdresi { get; set; } = "";
    }
}
