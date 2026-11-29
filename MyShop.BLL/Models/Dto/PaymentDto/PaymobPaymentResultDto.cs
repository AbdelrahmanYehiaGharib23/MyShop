namespace MyShop.BLL.Models.Dto.PaymentDto
{
    public class PaymobPaymentResultDto
    {
        public string IntentionId { get; set; } = string.Empty;

        public long PaymobOrderId { get; set; }

        public string MerchantOrderId { get; set; } = string.Empty;

        public long AmountCents { get; set; }

        public string ClientSecret { get; set; } = string.Empty;

        public string CheckoutUrl { get; set; } = string.Empty;
    }
}
