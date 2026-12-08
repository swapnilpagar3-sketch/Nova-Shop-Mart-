using EcommercePlatform.Services.DiscountService.Models;
using EcommercePlatform.Services.InventoryService.Models;
using EcommercePlatform.Services.NotificationService.Models;
using EcommercePlatform.Services.ProductService.Models;
using EcommercePlatform.Services.ReviewService.Models;
using EcommercePlatform.Services.UserService.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommercePlatform.Data
{
    public static class DbInitializer
    {
        public static async Task InitializeAsync(EcommerceDbContext context)
        {
            await context.Database.EnsureCreatedAsync();

            // Ensure ReturnRequests table exists on pre-existing SQLite or SQL Server databases
            if (context.Database.IsSqlServer())
            {
                await context.Database.ExecuteSqlRawAsync(@"
                    IF OBJECT_ID(N'[dbo].[ReturnRequests]', N'U') IS NULL
                    BEGIN
                        CREATE TABLE [dbo].[ReturnRequests] (
                            [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                            [OrderId] INT NOT NULL,
                            [OrderNumber] NVARCHAR(MAX) NOT NULL,
                            [UserId] INT NOT NULL,
                            [CustomerName] NVARCHAR(MAX) NOT NULL,
                            [Reason] NVARCHAR(MAX) NOT NULL,
                            [Comments] NVARCHAR(MAX) NULL,
                            [ResolutionType] NVARCHAR(MAX) NOT NULL,
                            [Status] NVARCHAR(MAX) NOT NULL,
                            [RefundAmount] DECIMAL(18,2) NOT NULL,
                            [RequestedAt] DATETIME2 NOT NULL,
                            [ProcessedAt] DATETIME2 NULL,
                            [AdminNotes] NVARCHAR(MAX) NULL
                        );
                    END");
            }
            else
            {
                await context.Database.ExecuteSqlRawAsync(@"
                    CREATE TABLE IF NOT EXISTS ""ReturnRequests"" (
                        ""Id"" INTEGER NOT NULL CONSTRAINT ""PK_ReturnRequests"" PRIMARY KEY AUTOINCREMENT,
                        ""OrderId"" INTEGER NOT NULL,
                        ""OrderNumber"" TEXT NOT NULL,
                        ""UserId"" INTEGER NOT NULL,
                        ""CustomerName"" TEXT NOT NULL,
                        ""Reason"" TEXT NOT NULL,
                        ""Comments"" TEXT NULL,
                        ""ResolutionType"" TEXT NOT NULL,
                        ""Status"" TEXT NOT NULL,
                        ""RefundAmount"" TEXT NOT NULL,
                        ""RequestedAt"" TEXT NOT NULL,
                        ""ProcessedAt"" TEXT NULL,
                        ""AdminNotes"" TEXT NULL
                    );");
            }

            if (!context.Users.Any(u => u.Role == "Seller"))
            {
                context.Users.Add(new User
                {
                    FullName = "Priya Sharma",
                    Email = "seller@novamart.com",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Seller@123"),
                    PhoneNumber = "+91 98765 43210",
                    Address = "Shop 14, Linking Road, Bandra West",
                    City = "Mumbai",
                    PostalCode = "400050",
                    Role = "Seller",
                    AvatarUrl = "/images/avatars/female.svg",
                    CreatedAt = DateTime.UtcNow
                });
                await context.SaveChangesAsync();
            }

            if (!context.Users.Any(u => u.Role == "DeliveryAgent"))
            {
                context.Users.Add(new User
                {
                    FullName = "Vikram Patel",
                    Email = "delivery@novamart.com",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword("Delivery@123"),
                    PhoneNumber = "+91 98201 55443",
                    Address = "Logistics Hub 3, Andheri East",
                    City = "Mumbai",
                    PostalCode = "400069",
                    Role = "DeliveryAgent",
                    AvatarUrl = "/images/avatars/customer.svg",
                    CreatedAt = DateTime.UtcNow
                });
                await context.SaveChangesAsync();
            }

            if (context.Users.Any(u => u.Email == "admin@novamart.com")) return; // Database already seeded

            // 1. Seed Users
            var adminUser = new User
            {
                FullName = "Nova Admin",
                Email = "admin@novamart.com",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Admin@123"),
                PhoneNumber = "+1 (555) 019-2834",
                Address = "100 Market Street",
                City = "San Francisco",
                PostalCode = "94105",
                Role = "Admin",
                AvatarUrl = "/images/avatars/admin.svg",
                CreatedAt = DateTime.UtcNow
            };

            var customerUser = new User
            {
                FullName = "John Doe",
                Email = "john@example.com",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword("Customer@123"),
                PhoneNumber = "+1 (555) 782-9381",
                Address = "452 Maple Avenue, Apt 4B",
                City = "New York",
                PostalCode = "10001",
                Role = "Customer",
                AvatarUrl = "/images/avatars/customer.svg",
                CreatedAt = DateTime.UtcNow
            };

            context.Users.AddRange(adminUser, customerUser);
            await context.SaveChangesAsync();

            // 2. Seed Categories
            var catElectronics = new Category { Name = "Electronics & Gadgets", Slug = "electronics", Icon = "bi-laptop", Description = "Laptops, audio, smart wearables, and premium accessories" };
            var catFashion = new Category { Name = "Fashion & Apparel", Slug = "fashion", Icon = "bi-bag", Description = "Trendy clothing, footwear, and stylish designer accessories" };
            var catHome = new Category { Name = "Home & Living", Slug = "home-living", Icon = "bi-house-heart", Description = "Modern furniture, smart kitchenware, and luxury decor" };
            var catFitness = new Category { Name = "Sports & Fitness", Slug = "sports-fitness", Icon = "bi-activity", Description = "Workout gear, activewear, smart fitness trackers, and equipment" };

            context.Categories.AddRange(catElectronics, catFashion, catHome, catFitness);
            await context.SaveChangesAsync();

            // 3. Seed Products
            var products = new List<Product>
            {
                new Product
                {
                    Name = "SonicPro Wireless ANC Headphones",
                    Description = "Active noise cancelling with 40h battery life, studio-grade sound, and memory foam comfort earcups.",
                    Price = 149.99m,
                    OriginalPrice = 199.99m,
                    CategoryId = catElectronics.Id,
                    Brand = "Acoustix",
                    ImageUrl = "https://images.unsplash.com/photo-1505740420928-5e560c06d30e?w=600&auto=format&fit=crop&q=80",
                    Rating = 4.8,
                    ReviewCount = 28,
                    IsFeatured = true
                },
                new Product
                {
                    Name = "UltraBook Air 15 Pro",
                    Description = "Ultra-slim 15.6 inch 4K OLED display, 16GB RAM, 512GB NVMe SSD, all-day battery life for creators and coders.",
                    Price = 1099.00m,
                    OriginalPrice = 1299.00m,
                    CategoryId = catElectronics.Id,
                    Brand = "NovaTech",
                    ImageUrl = "https://images.unsplash.com/photo-1496181133206-80ce9b88a853?w=600&auto=format&fit=crop&q=80",
                    Rating = 4.9,
                    ReviewCount = 42,
                    IsFeatured = true
                },
                new Product
                {
                    Name = "ChronoPulse Smart Fitness Watch",
                    Description = "Continuous heart rate, SpO2 sensor, GPS run tracking, 5ATM water resistance, and AMOLED touchscreen.",
                    Price = 89.95m,
                    OriginalPrice = 119.99m,
                    CategoryId = catElectronics.Id,
                    Brand = "PulseFit",
                    ImageUrl = "https://images.unsplash.com/photo-1523275335684-37898b6baf30?w=600&auto=format&fit=crop&q=80",
                    Rating = 4.6,
                    ReviewCount = 19,
                    IsFeatured = true
                },
                new Product
                {
                    Name = "Classic Tailored Wool Overcoat",
                    Description = "Timeless Italian wool-blend craftsmanship, wind-resistant lining, and deep pockets.",
                    Price = 189.00m,
                    OriginalPrice = 249.00m,
                    CategoryId = catFashion.Id,
                    Brand = "Sartorial",
                    ImageUrl = "https://images.unsplash.com/photo-1539533018447-63fcce667883?w=600&auto=format&fit=crop&q=80",
                    Rating = 4.7,
                    ReviewCount = 14,
                    IsFeatured = true
                },
                new Product
                {
                    Name = "Urban Commuter Waterproof Backpack",
                    Description = "Padded 16 inch laptop compartment, anti-theft hidden pockets, USB charging pass-through, and ballistic nylon.",
                    Price = 64.99m,
                    OriginalPrice = 79.99m,
                    CategoryId = catFashion.Id,
                    Brand = "NomadGear",
                    ImageUrl = "https://images.unsplash.com/photo-1553062407-98eeb64c6a62?w=600&auto=format&fit=crop&q=80",
                    Rating = 4.7,
                    ReviewCount = 33,
                    IsFeatured = false
                },
                new Product
                {
                    Name = "Barista Master Espresso Machine",
                    Description = "15-bar Italian pressure pump, integrated milk steam wand, and precision temperature PID control.",
                    Price = 299.99m,
                    OriginalPrice = 379.99m,
                    CategoryId = catHome.Id,
                    Brand = "BrewArt",
                    ImageUrl = "https://images.unsplash.com/photo-1517668808822-9ebb02f2a0e6?w=600&auto=format&fit=crop&q=80",
                    Rating = 4.9,
                    ReviewCount = 56,
                    IsFeatured = true
                },
                new Product
                {
                    Name = "Ergonomic Mesh Executive Chair",
                    Description = "Dynamic lumbar support, 4D adjustable armrests, breathable Korean mesh, and heavy-duty steel base.",
                    Price = 219.00m,
                    OriginalPrice = 279.00m,
                    CategoryId = catHome.Id,
                    Brand = "ErgoComfort",
                    ImageUrl = "https://images.unsplash.com/photo-1580481077195-c2f826354e60?w=600&auto=format&fit=crop&q=80",
                    Rating = 4.6,
                    ReviewCount = 22,
                    IsFeatured = false
                },
                new Product
                {
                    Name = "Smart Pro Adjustable Dumbbells Set",
                    Description = "Rapid 5 to 52.5 lbs weight selector mechanism in an all-in-one compact space-saving rack.",
                    Price = 289.00m,
                    OriginalPrice = 349.00m,
                    CategoryId = catFitness.Id,
                    Brand = "TitanGrip",
                    ImageUrl = "https://images.unsplash.com/photo-1584735935682-2f2b69dff9d2?w=600&auto=format&fit=crop&q=80",
                    Rating = 4.8,
                    ReviewCount = 47,
                    IsFeatured = true
                }
            };

            context.Products.AddRange(products);
            await context.SaveChangesAsync();

            // 4. Seed Inventory for each product (Inventory Service)
            foreach (var p in products)
            {
                context.InventoryItems.Add(new InventoryItem
                {
                    ProductId = p.Id,
                    AvailableStock = p.Id == 1 ? 25 : (p.Id == 2 ? 12 : 30),
                    ReservedStock = 0,
                    LowStockThreshold = 5,
                    LastRestockedAt = DateTime.UtcNow
                });
            }
            await context.SaveChangesAsync();

            // 5. Seed Coupons (Discount Service)
            context.Coupons.AddRange(
                new Coupon
                {
                    Code = "SAVE20",
                    Description = "20% off on all items above ₹100",
                    DiscountType = "Percentage",
                    Value = 20,
                    MinOrderAmount = 100,
                    MaxDiscountAmount = 50,
                    ExpiryDate = DateTime.UtcNow.AddMonths(3),
                    IsActive = true
                },
                new Coupon
                {
                    Code = "WELCOME50",
                    Description = "Flat ₹50 off for new members on orders above ₹200",
                    DiscountType = "Fixed",
                    Value = 50,
                    MinOrderAmount = 200,
                    ExpiryDate = DateTime.UtcNow.AddMonths(6),
                    IsActive = true
                },
                new Coupon
                {
                    Code = "FESTIVE10",
                    Description = "10% festive discount across entire catalog",
                    DiscountType = "Percentage",
                    Value = 10,
                    MinOrderAmount = 50,
                    ExpiryDate = DateTime.UtcNow.AddMonths(1),
                    IsActive = true
                }
            );
            await context.SaveChangesAsync();

            // 6. Seed Reviews (Review Service)
            var p1 = products[0];
            context.ProductReviews.AddRange(
                new ProductReview
                {
                    ProductId = p1.Id,
                    UserId = customerUser.Id,
                    UserName = customerUser.FullName,
                    UserAvatar = customerUser.AvatarUrl,
                    Rating = 5,
                    Title = "Crisp acoustics and unbeatable noise cancelling!",
                    Comment = "I use these during daily commute and coding sessions. The sound quality is top-notch and battery lasts for days.",
                    IsVerifiedPurchase = true,
                    CreatedAt = DateTime.UtcNow.AddDays(-5)
                },
                new ProductReview
                {
                    ProductId = p1.Id,
                    UserId = adminUser.Id,
                    UserName = "Sarah M.",
                    UserAvatar = "/images/avatars/female.svg",
                    Rating = 5,
                    Title = "Worth every penny",
                    Comment = "Extremely comfortable memory foam ear cushions. The microphone picks up clear audio on Zoom calls as well.",
                    IsVerifiedPurchase = true,
                    CreatedAt = DateTime.UtcNow.AddDays(-12)
                }
            );
            await context.SaveChangesAsync();

            // 7. Seed Initial Notifications
            context.Notifications.Add(new NotificationMessage
            {
                UserId = customerUser.Id,
                Type = "System",
                Title = "Welcome to NovaMart!",
                Message = "Use coupon code WELCOME50 on your first order over ₹200 to save ₹50.",
                ActionUrl = "/Catalog",
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
        }
    }
}

