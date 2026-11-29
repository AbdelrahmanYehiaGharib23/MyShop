using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MyShop.BLL.Models.Dto.IdentityDto;
using MyShop.BLL.Services.IdentityServices;
using MyShop.DAL.Entities.IdentityEntity;
using MyShop.PL.ViewModels.Identity;

namespace MyShop.PL.Controllers.IdentityController
{
    public class AccountController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IPasswordResetManager _passwordResetManager;
        private readonly ILogger<AccountController> _logger;
        private readonly IConfiguration _configuration;
        private readonly IEmailSender _emailSender;

        public AccountController(
            SignInManager<ApplicationUser> signInManager,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IPasswordResetManager passwordResetManager,
            ILogger<AccountController> logger,
             IConfiguration configuration,
             IEmailSender emailSender)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _roleManager = roleManager;
            _passwordResetManager = passwordResetManager;
            _logger = logger;
            _configuration = configuration;
            _emailSender = emailSender;
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToLocal(returnUrl, User.IsInRole("Admin"));

            ViewData["ReturnUrl"] = returnUrl;
            return View(new LoginVM());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginVM model, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.FindByEmailAsync(model.Email.Trim());
            if (user is null)
            {
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
                return View(model);
            }

            var result = await _signInManager.PasswordSignInAsync(user, model.Password, model.RememberMe, lockoutOnFailure: true);

            if (result.Succeeded)
                return RedirectToLocal(returnUrl, await _userManager.IsInRoleAsync(user, "Admin"));

            if (result.IsLockedOut)
                ModelState.AddModelError(string.Empty, "This account is temporarily locked. Please try again later.");
            else
                ModelState.AddModelError(string.Empty, "Invalid email or password.");

            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToLocal(returnUrl, User.IsInRole("Admin"));

            ViewData["ReturnUrl"] = returnUrl;
            return View(new RegisterVM());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("registration")]
        public async Task<IActionResult> Register(RegisterVM model, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (!ModelState.IsValid)
                return View(model);

            var user = new ApplicationUser
            {
                FirstName = model.FirstName.Trim(),
                LastName = model.LastName.Trim(),
                UserName = model.UserName.Trim(),
                Email = model.Email.Trim()
            };

            var result = await _userManager.CreateAsync(user, model.Password);

            if (result.Succeeded)
            {
                if (!await EnsureRoleAsync("Customer") || !await EnsureRoleAsync("Admin"))
                {
                    await _userManager.DeleteAsync(user);
                    ModelState.AddModelError(string.Empty, "Unable to complete registration right now. Please try again later.");
                    return View(model);
                }

                var roleResult = await _userManager.AddToRoleAsync(user, "Customer");
                if (!roleResult.Succeeded)
                {
                    _logger.LogError("Failed to assign Customer role to newly registered user {UserId}: {Errors}",
                        user.Id, string.Join(", ", roleResult.Errors.Select(error => error.Code)));
                    await _userManager.DeleteAsync(user);
                    ModelState.AddModelError(string.Empty, "Unable to complete registration right now. Please try again later.");
                    return View(model);
                }

                try
                {
                    await SendEmailConfirmationAsync(user);
                    TempData["RegistrationPendingMessage"] = "A confirmation link has been sent to your email address.";
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to send email confirmation to newly registered user {UserId}.", user.Id);
                    TempData["RegistrationPendingMessage"] = "Your account was created, but the confirmation email could not be sent. Please try again from the resend page.";
                }

                return RedirectToAction(nameof(RegistrationPending));
            }

            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);

            return View(model);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult RegistrationPending() => View();

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> ConfirmEmail(string? userId, string? token)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
                return BadRequest("Invalid email confirmation link.");

            var user = await _userManager.FindByIdAsync(userId);
            if (user is null)
                return BadRequest("Invalid email confirmation link.");

            if (user.EmailConfirmed)
            {
                TempData["success"] = "Your email is already confirmed. You can sign in.";
                return RedirectToAction(nameof(Login));
            }

            return View(new ConfirmEmailVM { UserId = userId, Token = token });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmEmail(ConfirmEmailVM model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.FindByIdAsync(model.UserId);
            if (user is null)
                return BadRequest("Invalid email confirmation link.");

            var result = user.EmailConfirmed
                ? IdentityResult.Success
                : await _userManager.ConfirmEmailAsync(user, model.Token);

            if (!result.Succeeded)
            {
                ModelState.AddModelError(string.Empty, "This confirmation link is invalid or expired. Request a new link and try again.");
                return View(model);
            }

            await TryBootstrapAdminAsync(user);
            TempData["success"] = "Your email is confirmed. You can now sign in.";
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ResendConfirmation(string? email = null)
            => View(new ResendConfirmationVM { Email = email ?? string.Empty });

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("confirmation-resend")]
        public async Task<IActionResult> ResendConfirmation(ResendConfirmationVM model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.FindByEmailAsync(model.Email.Trim());
            if (user is not null && !user.EmailConfirmed)
            {
                try
                {
                    await SendEmailConfirmationAsync(user);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to resend email confirmation to user {UserId}.", user.Id);
                }
            }

            ViewBag.Message = "If an unconfirmed account exists for that email, a confirmation link has been sent.";
            ModelState.Clear();
            model.Email = string.Empty;
            return View(model);
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Profile()
        {
            ViewBag.PageTitle = "Security";
            ViewBag.CardTitle = "My Profile";

            var user = await _userManager.GetUserAsync(User);
            if (user is null)
                return Challenge();

            var model = new ProfileRequestViewModel
            {
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber
            };

            return View(model);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(ProfileRequestViewModel model)
        {
            ViewBag.PageTitle = "Security";
            ViewBag.CardTitle = "My Profile";

            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.GetUserAsync(User);
            if (user is null)
                return Challenge();

            user.FirstName = model.FirstName.Trim();
            user.LastName = model.LastName?.Trim();
            user.PhoneNumber = model.PhoneNumber?.Trim();

            var result = await _userManager.UpdateAsync(user);
            if (result.Succeeded)
            {
                TempData["success"] = "Profile updated successfully.";
                return RedirectToAction(nameof(Profile));
            }

            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);

            return View(model);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }

        private async Task<bool> EnsureRoleAsync(string roleName)
        {
            if (await _roleManager.RoleExistsAsync(roleName))
                return true;

            var result = await _roleManager.CreateAsync(new IdentityRole(roleName));
            return result.Succeeded || await _roleManager.RoleExistsAsync(roleName);
        }

        private async Task SendEmailConfirmationAsync(ApplicationUser user)
        {
            var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            var publicBaseUrl = _configuration["App:PublicBaseUrl"];
            var publicUri = Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var configuredUri)
                ? configuredUri
                : null;
            var confirmationUrl = Url.Action(
                nameof(ConfirmEmail),
                "Account",
                new { userId = user.Id, token },
                publicUri?.Scheme ?? Request.Scheme,
                publicUri?.Authority);

            if (string.IsNullOrWhiteSpace(confirmationUrl))
                throw new InvalidOperationException("Could not create the email confirmation link.");

            var safeName = System.Net.WebUtility.HtmlEncode(user.FirstName);
            var safeUrl = System.Net.WebUtility.HtmlEncode(confirmationUrl);
            await _emailSender.SendEmailAsync(
                user.Email!,
                "Confirm your MyShop email",
                $"<h2>Hello {safeName},</h2><p>Confirm your email address to activate your MyShop account.</p><p><a href=\"{safeUrl}\">Confirm email</a></p>");
        }

        private async Task TryBootstrapAdminAsync(ApplicationUser user)
        {
            var bootstrapEmail = _configuration["AdminBootstrap:Email"]?.Trim();
            if (string.IsNullOrWhiteSpace(bootstrapEmail)
                || !string.Equals(user.Email, bootstrapEmail, StringComparison.OrdinalIgnoreCase))
                return;

            if (!await EnsureRoleAsync("Admin"))
            {
                _logger.LogError("Could not ensure the Admin role while bootstrapping user {UserId}.", user.Id);
                return;
            }

            if ((await _userManager.GetUsersInRoleAsync("Admin")).Count > 0)
                return;

            var result = await _userManager.AddToRoleAsync(user, "Admin");
            if (!result.Succeeded && !await _userManager.IsInRoleAsync(user, "Admin"))
            {
                _logger.LogError("Could not bootstrap Admin role for user {UserId}: {Errors}",
                    user.Id, string.Join(", ", result.Errors.Select(error => error.Code)));
            }
        }

        private IActionResult RedirectToLocal(string? returnUrl, bool isAdmin)
        {
            if (!string.IsNullOrWhiteSpace(returnUrl)
                && Url.IsLocalUrl(returnUrl)
                && (isAdmin || !IsAdminReturnUrl(returnUrl)))
            {
                return LocalRedirect(returnUrl);
            }

            if (isAdmin)
                return RedirectToAction("Index", "Product");

            return RedirectToAction("Index", "Store");
        }

        private static bool IsAdminReturnUrl(string returnUrl)
        {
            var path = returnUrl.Split('?', '#')[0];

            return path.StartsWith("/Product", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("/Category", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("/User", StringComparison.OrdinalIgnoreCase)
                || path.StartsWith("/Roles", StringComparison.OrdinalIgnoreCase);
        }
        #region Forget Password
        private bool IsMailSettingsConfigured()
        {
            return !string.IsNullOrWhiteSpace(_configuration["MailSettings:Host"])
                && !string.IsNullOrWhiteSpace(_configuration["MailSettings:Email"])
                && !string.IsNullOrWhiteSpace(_configuration["MailSettings:Password"]);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult ForgotPassword() => View();

        // Step 2: Send OTP to email
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("otp-send")]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordDto dto)
        {
            if (!ModelState.IsValid)
                return View(dto);

            if (!IsMailSettingsConfigured())
            {
                _logger.LogWarning("ForgotPassword blocked because SMTP settings are not configured.");
                ModelState.AddModelError(string.Empty, "Email service is not configured. Please configure SMTP settings before sending OTP.");
                return View(dto);
            }

            try
            {
                await _passwordResetManager.SendOtpAsync(dto.Email);
                ViewBag.Message = "OTP sent to your email.";
                return View("VerifyOtp", new VerifyOtpDto { Email = dto.Email });
            }
            catch (OtpRateLimitException ex)
            {
                _logger.LogInformation(ex, "Password reset OTP resend cooldown was applied.");
                return View("VerifyOtp", new VerifyOtpDto { Email = dto.Email });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning(ex, "ForgotPassword failed because email settings are not configured.");
                ModelState.AddModelError(string.Empty, "Email service is not configured. Please configure SMTP settings before sending OTP.");
                return View(dto);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ForgotPassword failed to send OTP to {Email}", dto.Email);
                ModelState.AddModelError(string.Empty, "Unable to send OTP right now. Please try again later.");
                return View(dto);
            }
        }

        // Step 3: Verify OTP
        [HttpGet]
        [AllowAnonymous]
        public IActionResult VerifyOtp() => View();

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("otp-verify")]
        public async Task<IActionResult> VerifyOtp(VerifyOtpDto dto)
        {
            if (!ModelState.IsValid)
                return View(dto);

            try
            {
                var token = await _passwordResetManager.VerifyOtpAsync(dto.Email, dto.Otp);

                return RedirectToAction("ResetPassword", new { token });

            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(dto);
            }
        }

        // Step 4: Reset Password
        [HttpGet]
        public IActionResult ResetPassword(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
                return BadRequest("Invalid reset token");

            return View(new ResetPasswordDto
            {
                Token = token
            });
        }



        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordDto dto)
        {
            if (!ModelState.IsValid)
                return View(dto);

            try
            {
                if (string.IsNullOrWhiteSpace(dto.Token))
                {
                    ModelState.AddModelError("", "Invalid or expired reset token.");
                    return View(dto);
                }

                await _passwordResetManager.ResetPasswordAsync(dto.Token, dto.NewPassword);
                return RedirectToAction("Login");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(dto);
            }
        } 
        #endregion

    }
}
