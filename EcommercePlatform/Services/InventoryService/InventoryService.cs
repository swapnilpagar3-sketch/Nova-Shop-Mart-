using EcommercePlatform.Data;
using EcommercePlatform.Services.InventoryService.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommercePlatform.Services.InventoryService
{
    public interface IInventoryService
    {
        Task<bool> CheckStockAsync(int productId, int quantity);
        Task<InventoryItem?> GetInventoryAsync(int productId);
        Task<(bool Success, string? ErrorMessage)> ReserveStockAsync(int orderId, List<(int ProductId, int Quantity)> items);
        Task<bool> CommitReservationAsync(List<(int ProductId, int Quantity)> items);
        Task<bool> ReleaseReservationAsync(List<(int ProductId, int Quantity)> items);
        Task<bool> RestockAsync(int productId, int quantity);
        Task<List<InventoryItem>> GetAllInventoryAsync();
    }

    public class InventoryService : IInventoryService
    {
        private readonly EcommerceDbContext _context;

        public InventoryService(EcommerceDbContext context)
        {
            _context = context;
        }

        public async Task<bool> CheckStockAsync(int productId, int quantity)
        {
            var item = await _context.InventoryItems.FirstOrDefaultAsync(i => i.ProductId == productId);
            return item != null && item.AvailableStock >= quantity;
        }

        public async Task<InventoryItem?> GetInventoryAsync(int productId)
        {
            return await _context.InventoryItems.FirstOrDefaultAsync(i => i.ProductId == productId);
        }

        public async Task<(bool Success, string? ErrorMessage)> ReserveStockAsync(int orderId, List<(int ProductId, int Quantity)> items)
        {
            foreach (var (productId, qty) in items)
            {
                var inv = await _context.InventoryItems.FirstOrDefaultAsync(i => i.ProductId == productId);
                if (inv == null || inv.AvailableStock < qty)
                {
                    return (false, $"Insufficient stock for Product ID #{productId}");
                }
            }

            // Reserve stock
            foreach (var (productId, qty) in items)
            {
                var inv = await _context.InventoryItems.FirstAsync(i => i.ProductId == productId);
                inv.AvailableStock -= qty;
                inv.ReservedStock += qty;
            }

            await _context.SaveChangesAsync();
            return (true, null);
        }

        public async Task<bool> CommitReservationAsync(List<(int ProductId, int Quantity)> items)
        {
            foreach (var (productId, qty) in items)
            {
                var inv = await _context.InventoryItems.FirstOrDefaultAsync(i => i.ProductId == productId);
                if (inv != null)
                {
                    inv.ReservedStock = Math.Max(0, inv.ReservedStock - qty);
                }
            }
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> ReleaseReservationAsync(List<(int ProductId, int Quantity)> items)
        {
            foreach (var (productId, qty) in items)
            {
                var inv = await _context.InventoryItems.FirstOrDefaultAsync(i => i.ProductId == productId);
                if (inv != null)
                {
                    inv.ReservedStock = Math.Max(0, inv.ReservedStock - qty);
                    inv.AvailableStock += qty; // Release back to available stock
                }
            }
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> RestockAsync(int productId, int quantity)
        {
            var inv = await _context.InventoryItems.FirstOrDefaultAsync(i => i.ProductId == productId);
            if (inv == null)
            {
                inv = new InventoryItem { ProductId = productId, AvailableStock = quantity };
                _context.InventoryItems.Add(inv);
            }
            else
            {
                inv.AvailableStock += quantity;
                inv.LastRestockedAt = DateTime.UtcNow;
            }
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<List<InventoryItem>> GetAllInventoryAsync()
        {
            return await _context.InventoryItems.ToListAsync();
        }
    }
}

