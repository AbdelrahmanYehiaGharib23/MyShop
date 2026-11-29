using System;
using System.Collections.Generic;
using System.Text;
using MyShop.DAL.Entities.IdentityEntity;

namespace MyShop.DAL.Contracts.Repositories.Identity
{
    public interface IPasswordResetRepository
    {
        Task AddTokenAsync(PasswordResetTokens token);
        Task InvalidateActiveTokensAsync(string userId);
        Task<PasswordResetTokens?> GetLatestActiveOtpAsync(string userId, int maxAttempts);
        Task<PasswordResetTokens?> GetMostRecentOtpAsync(string userId);
        Task<int> CountOtpRequestsSinceAsync(string userId, DateTime since);
        Task<bool> IncrementOtpFailedAttemptsAsync(int tokenId, int maxAttempts);
        Task<bool> ConsumeOtpAsync(int tokenId, string otpHash, int maxAttempts, DateTime now);
        Task<PasswordResetTokens?> GetValidResetTokenAsync(string tokenHash);
        Task UpdateTokenAsync(PasswordResetTokens token);
    }
}
