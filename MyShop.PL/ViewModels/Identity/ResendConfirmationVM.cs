using System.ComponentModel.DataAnnotations;

namespace MyShop.PL.ViewModels.Identity
{
    public class ResendConfirmationVM
    {
        [Required]
        [EmailAddress]
        [MaxLength(256)]
        public string Email { get; set; } = string.Empty;
    }
}
