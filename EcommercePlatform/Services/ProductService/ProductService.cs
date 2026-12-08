using EcommercePlatform.Data;
using EcommercePlatform.Services.InventoryService.Models;
using EcommercePlatform.Services.ProductService.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommercePlatform.Services.ProductService
{
    public interface IProductService
    {
        Task<List<Product>> GetFeaturedProductsAsync();
        Task<List<Product>> GetProductsAsync(int? categoryId = null, string? searchTerm = null, string? sortBy = null);
        Task<Product?> GetProductByIdAsync(int id);
        Task<List<Category>> GetCategoriesAsync();
        Task<Category?> GetCategoryBySlugAsync(string slug);
        Task<Category> GetOrCreateCategoryAsync(string name, string? icon = null, string? description = null);
        Task<bool> UpdateProductRatingAsync(int productId, double newRating, int reviewCount);
        Task<Product> CreateProductAsync(Product product, int initialStock);
        Task<bool> UpdateProductAsync(Product updated, int? availableStock = null);
    }

    public class ProductService : IProductService
    {
        private readonly EcommerceDbContext _context;

        public ProductService(EcommerceDbContext context)
        {
            _context = context;
        }

        public async Task<List<Product>> GetFeaturedProductsAsync()
        {
            return await _context.Products
                .Include(p => p.Category)
                .Where(p => p.IsFeatured)
                .OrderByDescending(p => p.Id)
                .Take(8)
                .ToListAsync();
        }

        public async Task<List<Product>> GetProductsAsync(int? categoryId = null, string? searchTerm = null, string? sortBy = null)
        {
            var query = _context.Products.Include(p => p.Category).AsQueryable();

            if (categoryId.HasValue && categoryId.Value > 0)
            {
                query = query.Where(p => p.CategoryId == categoryId.Value);
            }

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim().ToLower();
                query = query.Where(p => p.Name.ToLower().Contains(term) || p.Brand.ToLower().Contains(term) || p.Description.ToLower().Contains(term));
            }

            query = sortBy switch
            {
                "price_asc" => query.OrderBy(p => p.Price),
                "price_desc" => query.OrderByDescending(p => p.Price),
                "rating" => query.OrderByDescending(p => p.Rating),
                "newest" => query.OrderByDescending(p => p.CreatedAt),
                _ => query.OrderByDescending(p => p.IsFeatured).ThenByDescending(p => p.Id)
            };

            return await query.ToListAsync();
        }

        public async Task<Product?> GetProductByIdAsync(int id)
        {
            return await _context.Products
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.Id == id);
        }

        public async Task<List<Category>> GetCategoriesAsync()
        {
            return await _context.Categories
                .Include(c => c.Products)
                .ToListAsync();
        }

        public async Task<Category?> GetCategoryBySlugAsync(string slug)
        {
            return await _context.Categories
                .Include(c => c.Products)
                .FirstOrDefaultAsync(c => c.Slug.ToLower() == slug.ToLower());
        }

        public async Task<Category> GetOrCreateCategoryAsync(string name, string? icon = null, string? description = null)
        {
            var trimmedName = name.Trim();
            var existingByName = await _context.Categories
                .FirstOrDefaultAsync(c => c.Name.ToLower() == trimmedName.ToLower());
            if (existingByName != null)
            {
                return existingByName;
            }

            var rawSlug = new string(trimmedName.ToLowerInvariant()
                .Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')
                .ToArray())
                .Trim('-');
            while (rawSlug.Contains("--")) rawSlug = rawSlug.Replace("--", "-");
            if (string.IsNullOrEmpty(rawSlug)) rawSlug = $"category-{Guid.NewGuid():N}"[..16];

            var uniqueSlug = rawSlug;
            int suffix = 1;
            while (await _context.Categories.AnyAsync(c => c.Slug.ToLower() == uniqueSlug))
            {
                uniqueSlug = $"{rawSlug}-{suffix++}";
            }

            var category = new Category
            {
                Name = trimmedName,
                Slug = uniqueSlug,
                Icon = !string.IsNullOrWhiteSpace(icon) ? icon.Trim() : "bi-tag",
                Description = !string.IsNullOrWhiteSpace(description)
                    ? description.Trim()
                    : $"Explore {trimmedName} products on NovaMart"
            };

            _context.Categories.Add(category);
            await _context.SaveChangesAsync();
            return category;
        }

        public async Task<bool> UpdateProductRatingAsync(int productId, double newRating, int reviewCount)
        {
            var product = await _context.Products.FindAsync(productId);
            if (product == null) return false;
            product.Rating = newRating;
            product.ReviewCount = reviewCount;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<Product> CreateProductAsync(Product product, int initialStock)
        {
            product.CreatedAt = DateTime.UtcNow;
            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            _context.InventoryItems.Add(new InventoryItem
            {
                ProductId = product.Id,
                AvailableStock = Math.Max(1, initialStock),
                ReservedStock = 0,
                LowStockThreshold = 5,
                LastRestockedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            return product;
        }

        public async Task<bool> UpdateProductAsync(Product updated, int? availableStock = null)
        {
            var existing = await _context.Products.FindAsync(updated.Id);
            if (existing == null) return false;

            existing.Name = updated.Name;
            existing.Brand = updated.Brand;
            existing.CategoryId = updated.CategoryId;
            existing.Price = updated.Price;
            existing.OriginalPrice = updated.OriginalPrice;
            existing.Description = updated.Description;
            existing.ImageUrl = updated.ImageUrl;
            existing.IsFeatured = updated.IsFeatured;

            if (availableStock.HasValue)
            {
                var inv = await _context.InventoryItems.FirstOrDefaultAsync(i => i.ProductId == existing.Id);
                if (inv == null)
                {
                    _context.InventoryItems.Add(new InventoryItem
                    {
                        ProductId = existing.Id,
                        AvailableStock = Math.Max(0, availableStock.Value),
                        ReservedStock = 0,
                        LowStockThreshold = 5,
                        LastRestockedAt = DateTime.UtcNow
                    });
                }
                else
                {
                    inv.AvailableStock = Math.Max(0, availableStock.Value);
                    inv.LastRestockedAt = DateTime.UtcNow;
                }
            }

            await _context.SaveChangesAsync();
            return true;
        }
    }
}
