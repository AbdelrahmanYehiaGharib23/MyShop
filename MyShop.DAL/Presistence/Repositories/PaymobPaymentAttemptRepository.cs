using Microsoft.EntityFrameworkCore;
using MyShop.DAL.Contracts.Repositories;
using MyShop.DAL.Entities;
using MyShop.DAL.Presistence.Data.DbInitializer;

namespace MyShop.DAL.Presistence.Repositories
{
    public class PaymobPaymentAttemptRepository : IPaymobPaymentAttemptRepository
    {
        private readonly ApplicationDbContext _context;

        public PaymobPaymentAttemptRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public Task AddAsync(PaymobPaymentAttempt attempt)
        {
            _context.PaymobPaymentAttempts.Add(attempt);
            return Task.CompletedTask;
        }

        public Task<PaymobPaymentAttempt?> GetByPaymobOrderIdAsync(long paymobOrderId)
        {
            return _context.PaymobPaymentAttempts
                .Include(attempt => attempt.Order)
                .SingleOrDefaultAsync(attempt => attempt.PaymobOrderId == paymobOrderId);
        }
    }
}
