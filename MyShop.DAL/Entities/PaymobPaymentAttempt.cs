using System.ComponentModel.DataAnnotations;

namespace MyShop.DAL.Entities
{
    public class PaymobPaymentAttempt
    {
        public long Id { get; set; }

        public int OrderId { get; set; }

        [Required]
        [MaxLength(128)]
        public string PaymobIntentionId { get; set; } = string.Empty;

        public long PaymobOrderId { get; set; }

        [Required]
        [MaxLength(128)]
        public string MerchantOrderId { get; set; } = string.Empty;

        public long AmountCents { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public virtual Order Order { get; set; } = null!;
    }
}
