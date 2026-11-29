using System;
using System.Collections.Generic;
using System.Text;
using MyShop.DAL.Contracts.Repositories.Identity;
using MyShop.DAL.Entities.IdentityEntity;
using MyShop.DAL.Presistence.Data.DbInitializer;

namespace MyShop.DAL.Presistence.Repositories.Identity
{
    public class PasswordResetRepository:IPasswordResetRepository
    {
        private readonly ApplicationDbContext _context;

        public PasswordResetRepository(ApplicationDbContext context)
        {
            _context = context;
        }
        // Add new token
        public Task AddTokenAsync(PasswordResetTokens token)
        {
            _context.PasswordResetTokens.Add(token);
            return Task.CompletedTask;
        }

        public async Task InvalidateActiveTokensAsync(string userId)
        {
            var activeTokens = await _context.PasswordResetTokens
                .Where(x => x.UserId == userId && !x.IsUsed && x.ExpiresAt > DateTime.UtcNow)
                .ToListAsync();

            foreach (var token in activeTokens)
            {
                token.IsUsed = true;
            }
        }

        public Task<PasswordResetTokens?> GetLatestActiveOtpAsync(string userId, int maxAttempts)
        {
            return _context.PasswordResetTokens
                .Where(x => x.UserId == userId
                            && x.TokenType == "PasswordResetOtp"
                            && !x.IsUsed
                            && x.ExpiresAt > DateTime.UtcNow
                            && x.FailedAttempts < maxAttempts)
                .OrderByDescending(x => x.CreatedAt)
                .FirstOrDefaultAsync();
        }

        public Task<PasswordResetTokens?> GetMostRecentOtpAsync(string userId)
        {
            return _context.PasswordResetTokens
                .Where(x => x.UserId == userId && x.TokenType == "PasswordResetOtp")
                .OrderByDescending(x => x.CreatedAt)
                .FirstOrDefaultAsync();
        }

        public Task<int> CountOtpRequestsSinceAsync(string userId, DateTime since)
        {
            return _context.PasswordResetTokens
                .CountAsync(x => x.UserId == userId
                                 && x.TokenType == "PasswordResetOtp"
                                 && x.CreatedAt >= since);
        }

        public async Task<bool> IncrementOtpFailedAttemptsAsync(int tokenId, int maxAttempts)
        {
            var affectedRows = await _context.PasswordResetTokens
                .Where(x => x.Id == tokenId
                            && x.TokenType == "PasswordResetOtp"
                            && !x.IsUsed
                            && x.ExpiresAt > DateTime.UtcNow
                            && x.FailedAttempts < maxAttempts)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(x => x.FailedAttempts, x => x.FailedAttempts + 1)
                    .SetProperty(x => x.IsUsed, x => x.FailedAttempts + 1 >= maxAttempts));

            return affectedRows == 1;
        }

        public async Task<bool> ConsumeOtpAsync(int tokenId, string otpHash, int maxAttempts, DateTime now)
        {
            var affectedRows = await _context.PasswordResetTokens
                .Where(x => x.Id == tokenId
                            && x.TokenType == "PasswordResetOtp"
                            && x.TokenHash == otpHash
                            && !x.IsUsed
                            && x.ExpiresAt > now
                            && x.FailedAttempts < maxAttempts)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(x => x.IsUsed, true));

            return affectedRows == 1;
        }

        // Reset Token
        public async Task<PasswordResetTokens?> GetValidResetTokenAsync(string tokenHash)
        {
            return await _context.PasswordResetTokens
                .FirstOrDefaultAsync(x => x.TokenHash == tokenHash
                                          && x.TokenType == "PasswordReset"
                                          && !x.IsUsed
                                          && x.ExpiresAt > DateTime.UtcNow);
        }

        // Update Token (Used = true)
        public Task UpdateTokenAsync(PasswordResetTokens token)
        {
            _context.PasswordResetTokens.Update(token);
            return Task.CompletedTask;
        }
    }
}
