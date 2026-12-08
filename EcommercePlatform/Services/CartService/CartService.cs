using EcommercePlatform.Data;
using EcommercePlatform.Services.CartService.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommercePlatform.Services.CartService
{
    public class CartSummaryDto
    {
        public List<CartItem> Items { get; set; } = new();
        public decimal Subtotal => Items.Sum(i => i.TotalPrice);
        public int TotalQuantity => Items.Sum(i => i.Quantity);
        public decimal DiscountAmount { get; set; }
        public string? AppliedCoupon { get; set; }
        public decimal ShippingFee => Subtotal > 150 ? 0 : (Items.Any() ? 10.00m : 0);
        public decimal Total => Math.Max(0, Subtotal - DiscountAmount + ShippingFee);
    }

    public interface ICartService
    {
        Task<List<CartItem>> GetCartItemsAsync(int? userId, string sessionId);
        Task<bool> AddToCartAsync(int? userId, string sessionId, int productId, string name, string image, decimal price, int quantity = 1);
        Task<bool> UpdateQuantityAsync(int cartItemId, int quantity);
        Task<bool> RemoveItemAsync(int cartItemId);
        Task<bool> ClearCartAsync(int? userId, string sessionId);
        Task<CartSummaryDto> GetCartSummaryAsync(int? userId, string sessionId, decimal discountAmount = 0, string? couponCode = null);
        Task<int> GetCartCountAsync(int? userId, string sessionId);
    }

    public class CartService : ICartService
    {
        private readonly EcommerceDbContext _context;

        public CartService(EcommerceDbContext context)
        {
            _context = context;
        }

        public async Task<List<CartItem>> GetCartItemsAsync(int? userId, string sessionId)
        {
            if (userId.HasValue && userId.Value > 0)
            {
                return await _context.CartItems
                    .Where(c => c.UserId == userId.Value || c.SessionId == sessionId)
                    .ToListAsync();
            }
            return await _context.CartItems.Where(c => c.SessionId == sessionId).ToListAsync();
        }

        public async Task<bool> AddToCartAsync(int? userId, string sessionId, int productId, string name, string image, decimal price, int quantity = 1)
        {
            var item = await _context.CartItems.FirstOrDefaultAsync(c =>
                (userId.HasValue && c.UserId == userId.Value && c.ProductId == productId) ||
                (c.SessionId == sessionId && c.ProductId == productId));

            if (item != null)
            {
                item.Quantity += quantity;
                if (userId.HasValue) item.UserId = userId.Value;
            }
            else
            {
                _context.CartItems.Add(new CartItem
                {
                    UserId = userId,
                    SessionId = sessionId,
                    ProductId = productId,
                    ProductName = name,
                    ProductImage = image,
                    UnitPrice = price,
                    Quantity = quantity,
                    AddedAt = DateTime.UtcNow
                });
            }

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UpdateQuantityAsync(int cartItemId, int quantity)
        {
            var item = await _context.CartItems.FindAsync(cartItemId);
            if (item == null) return false;

            if (quantity <= 0)
            {
                _context.CartItems.Remove(item);
            }
            else
            {
                item.Quantity = quantity;
            }
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> RemoveItemAsync(int cartItemId)
        {
            var item = await _context.CartItems.FindAsync(cartItemId);
            if (item == null) return false;
            _context.CartItems.Remove(item);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> ClearCartAsync(int? userId, string sessionId)
        {
            var items = await GetCartItemsAsync(userId, sessionId);
            _context.CartItems.RemoveRange(items);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<CartSummaryDto> GetCartSummaryAsync(int? userId, string sessionId, decimal discountAmount = 0, string? couponCode = null)
        {
            var items = await GetCartItemsAsync(userId, sessionId);
            return new CartSummaryDto
            {
                Items = items,
                DiscountAmount = discountAmount,
                AppliedCoupon = couponCode
            };
        }

        public async Task<int> GetCartCountAsync(int? userId, string sessionId)
        {
            var items = await GetCartItemsAsync(userId, sessionId);
            return items.Sum(i => i.Quantity);
        }
    }
}

