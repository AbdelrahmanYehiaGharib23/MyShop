using System.ComponentModel.DataAnnotations;

namespace MyShop.PL.ViewModels.Identity
{
    public class ConfirmEmailVM
    {
        [Required]
        public string UserId { get; set; } = string.Empty;

        [Required]
        public string Token { get; set; } = string.Empty;
    }
}
