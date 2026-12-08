using EcommercePlatform.Data;
using EcommercePlatform.Services.ProductService;
using EcommercePlatform.Services.ReviewService.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommercePlatform.Services.ReviewService
{
    public interface IReviewService
    {
        Task<List<ProductReview>> GetReviewsByProductIdAsync(int productId);
        Task<ProductReview> AddReviewAsync(int productId, int userId, string userName, string userAvatar, int rating, string title, string comment);
    }

    public class ReviewService : IReviewService
    {
        private readonly EcommerceDbContext _context;
        private readonly IProductService _productService;

        public ReviewService(EcommerceDbContext context, IProductService productService)
        {
            _context = context;
            _productService = productService;
        }

        public async Task<List<ProductReview>> GetReviewsByProductIdAsync(int productId)
        {
            return await _context.ProductReviews
                .Where(r => r.ProductId == productId)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();
        }

        public async Task<ProductReview> AddReviewAsync(int productId, int userId, string userName, string userAvatar, int rating, string title, string comment)
        {
            var review = new ProductReview
            {
                ProductId = productId,
                UserId = userId,
                UserName = userName,
                UserAvatar = userAvatar,
                Rating = Math.Clamp(rating, 1, 5),
                Title = title.Trim(),
                Comment = comment.Trim(),
                IsVerifiedPurchase = true,
                CreatedAt = DateTime.UtcNow
            };

            _context.ProductReviews.Add(review);
            await _context.SaveChangesAsync();

            // Recompute product rating
            var allReviews = await _context.ProductReviews.Where(r => r.ProductId == productId).ToListAsync();
            var avgRating = allReviews.Any() ? Math.Round(allReviews.Average(r => r.Rating), 1) : 5.0;
            await _productService.UpdateProductRatingAsync(productId, avgRating, allReviews.Count);

            return review;
        }
    }
}

