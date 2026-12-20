using System.ComponentModel.DataAnnotations;

namespace StajYonetimSistemi.ViewModels
{
    // öğrencinin kendi bilgilerini girdiği formdaki alanları taşır
    public class OgrenciBilgiViewModel
    {
        [Required(ErrorMessage = "Uyruk zorunludur")]
        public string Uyruk { get; set; } = string.Empty;

        [Required(ErrorMessage = "Kimlik numarası zorunludur")]
        public string TcKimlikNo { get; set; } = string.Empty;

        [Required(ErrorMessage = "Doğum tarihi zorunludur")]
        public DateTime? DogumTarihi { get; set; }

        [Required(ErrorMessage = "Adres zorunludur")]
        public string Address { get; set; } = string.Empty;

        [Required(ErrorMessage = "Bölüm zorunludur")]
        public string Department { get; set; } = string.Empty;

        [Required(ErrorMessage = "Telefon zorunludur")]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "Öğretim yılı zorunludur")]
        public string OgretimYili { get; set; } = string.Empty;

        // int? yapıyoruz ki kutu boş bırakılırsa 0 sanılmasın, Required boşluğu yakalasın
        [Required(ErrorMessage = "Daha önce yapılan staj gün sayısı zorunludur (yapmadıysan 0 yaz)")]
        [Range(0, 300, ErrorMessage = "Staj gün sayısı 0 ile 300 arasında olmalı")]
        public int? OncekiStajGunu { get; set; }

        // bool? yapıyoruz ki "Seçiniz" bırakılırsa Hayır sanılmasın
        [Required(ErrorMessage = "Sağlık yardımı durumu zorunludur")]
        public bool? SaglikYardimi { get; set; }
    }
}