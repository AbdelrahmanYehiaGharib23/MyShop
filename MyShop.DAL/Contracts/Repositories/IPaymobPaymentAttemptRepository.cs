using MyShop.DAL.Entities;

namespace MyShop.DAL.Contracts.Repositories
{
    public interface IPaymobPaymentAttemptRepository
    {
        Task AddAsync(PaymobPaymentAttempt attempt);
        Task<PaymobPaymentAttempt?> GetByPaymobOrderIdAsync(long paymobOrderId);
    }
}
