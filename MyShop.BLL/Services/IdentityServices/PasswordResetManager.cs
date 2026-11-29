using System;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using MyShop.DAL.Contracts.UnitOfWork;
using MyShop.DAL.Entities.IdentityEntity;

namespace MyShop.BLL.Services.IdentityServices
{
    public class PasswordResetManager:IPasswordResetManager
    {
        private const int MaxOtpAttempts = 5;
        private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(10);
        private static readonly TimeSpan OtpResendCooldown = TimeSpan.FromMinutes(1);
        private const string OtpTokenType = "PasswordResetOtp";
        private const string ResetTokenType = "PasswordReset";

        private readonly IUnitOfWork _unitOfWork;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEmailSender _emailSender;

        public PasswordResetManager(IUnitOfWork unitOfWork, UserManager<ApplicationUser> userManager, IEmailSender emailSender)
        {
            _unitOfWork = unitOfWork;
            _userManager = userManager;
            _emailSender = emailSender;
        }

        // Send OTP
        public async Task SendOtpAsync(string email)
        {
            var user = await _userManager.FindByEmailAsync(email.Trim());
            if (user == null || !user.EmailConfirmed) return;

            var now = DateTime.UtcNow;
            var mostRecentOtp = await _unitOfWork.PasswordResetRepository.GetMostRecentOtpAsync(user.Id);
            if (mostRecentOtp is not null && mostRecentOtp.CreatedAt > now - OtpResendCooldown)
                throw new OtpRateLimitException("Please wait before requesting another code.");

            var recentRequests = await _unitOfWork.PasswordResetRepository.CountOtpRequestsSinceAsync(
                user.Id,
                now.AddHours(-1));
            if (recentRequests >= 3)
                throw new OtpRateLimitException("The request limit has been reached. Please try again later.");

            var otp = GenerateOtp();
            var otpHash = Hash(otp);

            await _unitOfWork.PasswordResetRepository.InvalidateActiveTokensAsync(user.Id);

            var tokenEntity = new PasswordResetTokens
            {
                UserId = user.Id,
                TokenHash = otpHash,
                TokenType = OtpTokenType,
                FailedAttempts = 0,
                ExpiresAt = now.Add(OtpLifetime),
                IsUsed = false
            };

            await _unitOfWork.PasswordResetRepository.AddTokenAsync(tokenEntity);
            await _unitOfWork.CompleteAsync();

            await _emailSender.SendEmailAsync(
                email,
                "OTP Code",
                $"<p>Your OTP is <strong>{otp}</strong>. It expires in 10 minutes.</p>");
        }


        public async Task<string> VerifyOtpAsync(string email, string otp)
        {
            var user = await _userManager.FindByEmailAsync(email.Trim());
            if (user == null || !user.EmailConfirmed)
                throw new InvalidOperationException("Invalid or expired OTP.");

            var otpHash = Hash(otp);
            var tokenEntity = await _unitOfWork.PasswordResetRepository.GetLatestActiveOtpAsync(user.Id, MaxOtpAttempts);
            if (tokenEntity is null)
                throw new InvalidOperationException("Invalid or expired OTP.");

            if (!FixedTimeHashEquals(tokenEntity.TokenHash, otpHash))
            {
                await _unitOfWork.PasswordResetRepository.IncrementOtpFailedAttemptsAsync(tokenEntity.Id, MaxOtpAttempts);
                throw new InvalidOperationException("Invalid or expired OTP.");
            }

            var consumed = await _unitOfWork.PasswordResetRepository.ConsumeOtpAsync(
                tokenEntity.Id,
                otpHash,
                MaxOtpAttempts,
                DateTime.UtcNow);
            if (!consumed)
                throw new InvalidOperationException("Invalid or expired OTP.");


            var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetTokenHash = Hash(resetToken);

            await _unitOfWork.PasswordResetRepository.AddTokenAsync(new PasswordResetTokens
            {
                UserId = user.Id,
                TokenHash = resetTokenHash,
                TokenType = ResetTokenType,
                ExpiresAt = DateTime.UtcNow.AddMinutes(15),
                IsUsed = false
            });
            await _unitOfWork.CompleteAsync();

            return resetToken;
        }

        //Change Password
        public async Task ResetPasswordAsync(string token, string newPassword)
        {
            var tokenHash = Hash(token);
            var tokenEntity = await _unitOfWork.PasswordResetRepository.GetValidResetTokenAsync(tokenHash);
            if (tokenEntity == null || tokenEntity.IsUsed) throw new Exception("Invalid or expired token");

            var user = await _userManager.FindByIdAsync(tokenEntity.UserId);
            if (user == null) throw new Exception("Invalid token");

            var result = await _userManager.ResetPasswordAsync(user, token, newPassword);
            if (!result.Succeeded) throw new Exception("Failed to reset password");

            tokenEntity.IsUsed = true;
            await _unitOfWork.PasswordResetRepository.UpdateTokenAsync(tokenEntity);
            await _unitOfWork.CompleteAsync();
        }

        private static string GenerateOtp()
        {
            return RandomNumberGenerator.GetInt32(100000, 1_000_000).ToString("D6");
        }

        private static string Hash(string input)
        {
            return Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(input)));
        }

        private static bool FixedTimeHashEquals(string storedHash, string submittedHash)
        {
            try
            {
                return CryptographicOperations.FixedTimeEquals(
                    Convert.FromBase64String(storedHash),
                    Convert.FromBase64String(submittedHash));
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }

    public sealed class OtpRateLimitException : Exception
    {
        public OtpRateLimitException(string message) : base(message) { }
    }
}
