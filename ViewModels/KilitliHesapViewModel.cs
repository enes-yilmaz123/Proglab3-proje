namespace StajYonetimSistemi.ViewModels
{
    // kilitlenen hesabın listede gösterilecek bilgilerini taşır
    public class KilitliHesapViewModel
    {
        public int Id { get; set; }
        public string Email { get; set; } = string.Empty;
        public int YanlisDenemeSayisi { get; set; }
    }
}