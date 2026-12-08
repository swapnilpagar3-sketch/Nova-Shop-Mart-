using EcommercePlatform.Services.CartService.Models;
using EcommercePlatform.Services.DiscountService.Models;
using EcommercePlatform.Services.InventoryService.Models;
using EcommercePlatform.Services.NotificationService.Models;
using EcommercePlatform.Services.OrderService.Models;
using EcommercePlatform.Services.PaymentService.Models;
using EcommercePlatform.Services.ProductService.Models;
using EcommercePlatform.Services.ReviewService.Models;
using EcommercePlatform.Services.ShippingService.Models;
using EcommercePlatform.Services.UserService.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommercePlatform.Data
{
    public class EcommerceDbContext : DbContext
    {
        public EcommerceDbContext(DbContextOptions<EcommerceDbContext> options) : base(options)
        {
        }

        // 1. User Service
        public DbSet<User> Users { get; set; }

        // 2. Product Service
        public DbSet<Category> Categories { get; set; }
        public DbSet<Product> Products { get; set; }

        // 3. Inventory Service
        public DbSet<InventoryItem> InventoryItems { get; set; }

        // 4. Cart Service
        public DbSet<CartItem> CartItems { get; set; }

        // 5. Order Service
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<ReturnRequest> ReturnRequests { get; set; }

        // 6. Payment Service
        public DbSet<PaymentTransaction> PaymentTransactions { get; set; }

        // 7. Discount Service
        public DbSet<Coupon> Coupons { get; set; }

        // 8. Shipping Service
        public DbSet<Shipment> Shipments { get; set; }
        public DbSet<ShipmentMilestone> ShipmentMilestones { get; set; }

        // 9. Review Service
        public DbSet<ProductReview> ProductReviews { get; set; }

        // 10. Notification Service
        public DbSet<NotificationMessage> Notifications { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<Category>()
                .HasIndex(c => c.Slug)
                .IsUnique();

            modelBuilder.Entity<Order>()
                .HasIndex(o => o.OrderNumber)
                .IsUnique();

            modelBuilder.Entity<Coupon>()
                .HasIndex(c => c.Code)
                .IsUnique();
        }
    }
}

