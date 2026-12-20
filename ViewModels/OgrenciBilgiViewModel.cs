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
    }
}