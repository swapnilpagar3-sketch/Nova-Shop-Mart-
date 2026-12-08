using EcommercePlatform.Data;
using EcommercePlatform.Services.DiscountService.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommercePlatform.Services.DiscountService
{
    public interface IDiscountService
    {
        Task<(bool IsValid, string Message, decimal DiscountAmount, Coupon? Coupon)> ValidateAndApplyCouponAsync(string code, decimal subtotal);
        Task<List<Coupon>> GetActiveCouponsAsync();
    }

    public class DiscountService : IDiscountService
    {
        private readonly EcommerceDbContext _context;

        public DiscountService(EcommerceDbContext context)
        {
            _context = context;
        }

        public async Task<(bool IsValid, string Message, decimal DiscountAmount, Coupon? Coupon)> ValidateAndApplyCouponAsync(string code, decimal subtotal)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return (false, "Please enter a valid promo code.", 0, null);
            }

            var coupon = await _context.Coupons
                .FirstOrDefaultAsync(c => c.Code.ToUpper() == code.Trim().ToUpper() && c.IsActive);

            if (coupon == null)
            {
                return (false, "Invalid coupon code.", 0, null);
            }

            if (DateTime.UtcNow > coupon.ExpiryDate)
            {
                return (false, "This coupon has expired.", 0, null);
            }

            if (subtotal < coupon.MinOrderAmount)
            {
                return (false, $"Minimum order amount of ${coupon.MinOrderAmount:F2} required for this coupon.", 0, null);
            }

            var discount = coupon.CalculateDiscount(subtotal);
            return (true, $"Coupon {coupon.Code} applied successfully! You saved ${discount:F2}.", discount, coupon);
        }

        public async Task<List<Coupon>> GetActiveCouponsAsync()
        {
            return await _context.Coupons
                .Where(c => c.IsActive && c.ExpiryDate >= DateTime.UtcNow)
                .ToListAsync();
        }
    }
}

