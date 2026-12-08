using System.Security.Claims;
using EcommercePlatform.Models;
using EcommercePlatform.Services.UserService;
using EcommercePlatform.Services.UserService.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommercePlatform.Controllers
{
    public class AccountController : Controller
    {
        private readonly IUserService _userService;

        public AccountController(IUserService userService)
        {
            _userService = userService;
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Index", "Home");
            }
            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userService.AuthenticateAsync(model.Email, model.Password);
            if (user == null)
            {
                ModelState.AddModelError(string.Empty, "Invalid email address or password.");
                TempData["ErrorMessage"] = "Invalid email or password. Please try again.";
                return View(model);
            }

            await SignInUserAsync(user, model.RememberMe);
            TempData["SuccessMessage"] = $"Welcome back, {user.FullName}!";

            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return Redirect(model.ReturnUrl);
            }
            if (string.Equals(user.Role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return RedirectToAction("Index", "Admin");
            }
            if (string.Equals(user.Role, "DeliveryAgent", StringComparison.OrdinalIgnoreCase))
            {
                return RedirectToAction("Index", "Delivery");
            }
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult Register()
        {
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Index", "Home");
            }
            return View(new RegisterViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var allowedRole = model.Role?.Trim() switch
            {
                "Seller" => "Seller",
                "DeliveryAgent" => "DeliveryAgent",
                _ => "Customer"
            };

            var defaultAvatar = allowedRole == "Seller"
                ? "/images/avatars/admin.svg"
                : "/images/avatars/customer.svg";

            var user = new User
            {
                FullName = model.FullName.Trim(),
                Email = model.Email.Trim().ToLower(),
                PhoneNumber = model.PhoneNumber?.Trim(),
                Address = model.Address?.Trim(),
                City = model.City?.Trim(),
                PostalCode = model.PostalCode?.Trim(),
                AvatarUrl = !string.IsNullOrEmpty(model.SelectedAvatar) ? model.SelectedAvatar : defaultAvatar,
                Role = allowedRole
            };

            var result = await _userService.RegisterAsync(user, model.Password, model.PhotoFile);
            if (!result.Success)
            {
                ModelState.AddModelError("Email", result.Message);
                TempData["ErrorMessage"] = result.Message;
                return View(model);
            }

            // Automatically sign in newly registered user
            await SignInUserAsync(result.User!, false);
            TempData["SuccessMessage"] = $"Your NovaMart {allowedRole} account has been created successfully! Welcome aboard.";
            if (allowedRole == "DeliveryAgent")
            {
                return RedirectToAction("Index", "Delivery");
            }
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View(new ForgotPasswordViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var result = await _userService.GeneratePasswordResetTokenAsync(model.Email);
            if (!result.Success)
            {
                // For security reasons, show standard message
                TempData["InfoMessage"] = "If an account matches that email, reset instructions have been generated.";
                return View();
            }

            TempData["SuccessMessage"] = $"Password reset code generated: {result.Token}";
            return RedirectToAction(nameof(ResetPassword), new { email = model.Email, token = result.Token });
        }

        [HttpGet]
        public IActionResult ResetPassword(string? email = null, string? token = null)
        {
            return View(new ResetPasswordViewModel
            {
                Email = email ?? string.Empty,
                Token = token ?? string.Empty
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var result = await _userService.ResetPasswordAsync(model.Email, model.Token, model.NewPassword);
            if (!result.Success)
            {
                ModelState.AddModelError(string.Empty, result.Message);
                TempData["ErrorMessage"] = result.Message;
                return View(model);
            }

            TempData["SuccessMessage"] = "Password updated successfully! You can now sign in with your new password.";
            return RedirectToAction(nameof(Login));
        }

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out var userId)) return RedirectToAction(nameof(Login));

            var user = await _userService.GetUserByIdAsync(userId);
            if (user == null) return NotFound();

            return View(new ProfileViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                Address = user.Address,
                City = user.City,
                PostalCode = user.PostalCode,
                AvatarUrl = user.AvatarUrl,
                Role = user.Role,
                CreatedAt = user.CreatedAt
            });
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(ProfileViewModel model)
        {
            var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(userIdStr, out var userId)) return RedirectToAction(nameof(Login));

            var success = await _userService.UpdateProfileAsync(userId, model.FullName, model.PhoneNumber, model.Address, model.City, model.PostalCode, model.NewPhotoFile);
            if (!success)
            {
                TempData["ErrorMessage"] = "Could not update profile.";
                return View(model);
            }

            // Refresh cookie
            var user = await _userService.GetUserByIdAsync(userId);
            if (user != null) await SignInUserAsync(user, true);

            TempData["SuccessMessage"] = "Profile and photo updated successfully!";
            return RedirectToAction(nameof(Profile));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            TempData["InfoMessage"] = "You have been logged out.";
            return RedirectToAction("Index", "Home");
        }

        private async Task SignInUserAsync(User user, bool isPersistent)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role),
                new Claim("AvatarUrl", user.AvatarUrl ?? "/images/avatars/default.svg")
            };

            var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var authProperties = new AuthenticationProperties
            {
                IsPersistent = isPersistent,
                ExpiresUtc = isPersistent ? DateTimeOffset.UtcNow.AddDays(14) : DateTimeOffset.UtcNow.AddHours(8)
            };

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(claimsIdentity),
                authProperties);
        }
    }
}

