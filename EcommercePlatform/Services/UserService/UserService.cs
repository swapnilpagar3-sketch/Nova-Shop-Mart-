using EcommercePlatform.Data;
using EcommercePlatform.Services.UserService.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace EcommercePlatform.Services.UserService
{
    public interface IUserService
    {
        Task<User?> AuthenticateAsync(string email, string password);
        Task<(bool Success, string Message, User? User)> RegisterAsync(User user, string password, IFormFile? photoFile);
        Task<User?> GetUserByIdAsync(int id);
        Task<User?> GetUserByEmailAsync(string email);
        Task<bool> UpdateProfileAsync(int id, string fullName, string? phone, string? address, string? city, string? postalCode, IFormFile? photoFile);
        Task<(bool Success, string Token)> GeneratePasswordResetTokenAsync(string email);
        Task<(bool Success, string Message)> ResetPasswordAsync(string email, string token, string newPassword);
        Task<List<User>> GetAllUsersAsync();
        Task<(bool Success, string Message)> UpdateUserRoleAsync(int userId, string newRole);
    }

    public class UserService : IUserService
    {
        private readonly EcommerceDbContext _context;
        private readonly IWebHostEnvironment _env;

        public UserService(EcommerceDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        public async Task<User?> AuthenticateAsync(string email, string password)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email.Trim().ToLower());
            if (user == null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            {
                return null;
            }
            return user;
        }

        public async Task<(bool Success, string Message, User? User)> RegisterAsync(User user, string password, IFormFile? photoFile)
        {
            if (await _context.Users.AnyAsync(u => u.Email.ToLower() == user.Email.Trim().ToLower()))
            {
                return (false, "An account with this email address already exists.", null);
            }

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password);
            user.CreatedAt = DateTime.UtcNow;

            // Handle custom uploaded photo
            if (photoFile != null && photoFile.Length > 0)
            {
                var ext = Path.GetExtension(photoFile.FileName).ToLowerInvariant();
                var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
                if (allowed.Contains(ext))
                {
                    var webRoot = !string.IsNullOrEmpty(_env.WebRootPath)
                        ? _env.WebRootPath
                        : Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                    var uploadsDir = Path.Combine(webRoot, "uploads", "avatars");
                    if (!Directory.Exists(uploadsDir)) Directory.CreateDirectory(uploadsDir);
                    var fileName = $"avatar_{Guid.NewGuid():N}{ext}";
                    var filePath = Path.Combine(uploadsDir, fileName);
                    using var stream = new FileStream(filePath, FileMode.Create);
                    await photoFile.CopyToAsync(stream);
                    user.AvatarUrl = $"/uploads/avatars/{fileName}";
                }
            }

            _context.Users.Add(user);
            await _context.SaveChangesAsync();
            return (true, "Account created successfully!", user);
        }

        public async Task<User?> GetUserByIdAsync(int id)
        {
            return await _context.Users.FindAsync(id);
        }

        public async Task<User?> GetUserByEmailAsync(string email)
        {
            return await _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email.Trim().ToLower());
        }

        public async Task<bool> UpdateProfileAsync(int id, string fullName, string? phone, string? address, string? city, string? postalCode, IFormFile? photoFile)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return false;

            user.FullName = fullName.Trim();
            user.PhoneNumber = phone?.Trim();
            user.Address = address?.Trim();
            user.City = city?.Trim();
            user.PostalCode = postalCode?.Trim();

            if (photoFile != null && photoFile.Length > 0)
            {
                var ext = Path.GetExtension(photoFile.FileName).ToLowerInvariant();
                var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
                if (allowed.Contains(ext))
                {
                    var webRoot = !string.IsNullOrEmpty(_env.WebRootPath)
                        ? _env.WebRootPath
                        : Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                    var uploadsDir = Path.Combine(webRoot, "uploads", "avatars");
                    if (!Directory.Exists(uploadsDir)) Directory.CreateDirectory(uploadsDir);
                    var fileName = $"avatar_{Guid.NewGuid():N}{ext}";
                    var filePath = Path.Combine(uploadsDir, fileName);
                    using var stream = new FileStream(filePath, FileMode.Create);
                    await photoFile.CopyToAsync(stream);
                    user.AvatarUrl = $"/uploads/avatars/{fileName}";
                }
            }

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<(bool Success, string Token)> GeneratePasswordResetTokenAsync(string email)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email.Trim().ToLower());
            if (user == null) return (false, string.Empty);

            var token = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
            user.ResetToken = token;
            user.ResetTokenExpiry = DateTime.UtcNow.AddMinutes(30);
            await _context.SaveChangesAsync();
            return (true, token);
        }

        public async Task<(bool Success, string Message)> ResetPasswordAsync(string email, string token, string newPassword)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email.Trim().ToLower());
            if (user == null || user.ResetToken != token.Trim() || user.ResetTokenExpiry < DateTime.UtcNow)
            {
                return (false, "Invalid or expired reset token.");
            }

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            user.ResetToken = null;
            user.ResetTokenExpiry = null;
            await _context.SaveChangesAsync();
            return (true, "Password has been successfully updated.");
        }

        public async Task<List<User>> GetAllUsersAsync()
        {
            return await _context.Users.OrderByDescending(u => u.CreatedAt).ToListAsync();
        }

        public async Task<(bool Success, string Message)> UpdateUserRoleAsync(int userId, string newRole)
        {
            var allowedRoles = new[] { "Customer", "Seller", "DeliveryAgent", "Admin" };
            if (!allowedRoles.Contains(newRole))
            {
                return (false, "Invalid role specified.");
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return (false, "User not found.");

            user.Role = newRole;
            await _context.SaveChangesAsync();
            return (true, $"Updated {user.FullName}'s role to {newRole}.");
        }
    }
}

