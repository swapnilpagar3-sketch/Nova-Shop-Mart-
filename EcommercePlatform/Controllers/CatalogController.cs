using System.Security.Claims;
using EcommercePlatform.Models;
using EcommercePlatform.Services.InventoryService;
using EcommercePlatform.Services.ProductService;
using EcommercePlatform.Services.ProductService.Models;
using EcommercePlatform.Services.ReviewService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommercePlatform.Controllers
{
    public class CatalogController : Controller
    {
        private readonly IProductService _productService;
        private readonly IInventoryService _inventoryService;
        private readonly IReviewService _reviewService;
        private readonly IWebHostEnvironment _env;

        public CatalogController(
            IProductService productService,
            IInventoryService inventoryService,
            IReviewService reviewService,
            IWebHostEnvironment env)
        {
            _productService = productService;
            _inventoryService = inventoryService;
            _reviewService = reviewService;
            _env = env;
        }

        public async Task<IActionResult> Index(int? categoryId = null, string? search = null, string? sort = null)
        {
            ViewBag.Categories = await _productService.GetCategoriesAsync();
            ViewBag.SelectedCategoryId = categoryId;
            ViewBag.SearchTerm = search;
            ViewBag.SortBy = sort;

            var products = await _productService.GetProductsAsync(categoryId, search, sort);
            return View(products);
        }

        [HttpGet]
        public async Task<IActionResult> Availability(int? categoryId = null, string? search = null, string? stockFilter = null)
        {
            var categories = await _productService.GetCategoriesAsync();
            var allProducts = await _productService.GetProductsAsync(categoryId, search, null);
            var inventoryList = await _inventoryService.GetAllInventoryAsync();
            var invMap = inventoryList.ToDictionary(i => i.ProductId, i => i);

            var rows = allProducts.Select(p =>
            {
                invMap.TryGetValue(p.Id, out var inv);
                return new ProductAvailabilityViewModel
                {
                    ProductId = p.Id,
                    ProductName = p.Name,
                    Brand = p.Brand,
                    CategoryId = p.CategoryId,
                    CategoryName = p.Category?.Name ?? "General",
                    ImageUrl = p.ImageUrl,
                    Price = p.Price,
                    AvailableStock = inv?.AvailableStock ?? 0,
                    ReservedStock = inv?.ReservedStock ?? 0,
                    LowStockThreshold = inv?.LowStockThreshold ?? 5,
                    LastRestockedAt = inv?.LastRestockedAt ?? p.CreatedAt
                };
            }).ToList();

            ViewBag.TotalCount = rows.Count;
            ViewBag.InStockCount = rows.Count(r => r.IsInStock && !r.IsLowStock);
            ViewBag.LowStockCount = rows.Count(r => r.IsLowStock);
            ViewBag.OutOfStockCount = rows.Count(r => !r.IsInStock);

            if (!string.IsNullOrWhiteSpace(stockFilter))
            {
                rows = stockFilter.ToLowerInvariant() switch
                {
                    "instock" => rows.Where(r => r.IsInStock).ToList(),
                    "low" => rows.Where(r => r.IsLowStock).ToList(),
                    "out" => rows.Where(r => !r.IsInStock).ToList(),
                    _ => rows
                };
            }

            ViewBag.Categories = categories;
            ViewBag.SelectedCategoryId = categoryId;
            ViewBag.SearchTerm = search;
            ViewBag.StockFilter = stockFilter;

            return View(rows);
        }

        [Authorize(Roles = "Seller,Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Restock(int productId, int addQuantity = 10)
        {
            if (addQuantity <= 0 || addQuantity > 10000)
            {
                TempData["ErrorMessage"] = "Please enter a valid quantity between 1 and 10,000.";
                return RedirectToAction(nameof(Availability));
            }

            await _inventoryService.RestockAsync(productId, addQuantity);
            TempData["SuccessMessage"] = $"Added {addQuantity} units to stock successfully!";
            return RedirectToAction(nameof(Availability));
        }

        public async Task<IActionResult> Details(int id)
        {
            var product = await _productService.GetProductByIdAsync(id);
            if (product == null) return NotFound();

            ViewBag.Inventory = await _inventoryService.GetInventoryAsync(id);
            ViewBag.Reviews = await _reviewService.GetReviewsByProductIdAsync(id);
            ViewBag.RelatedProducts = (await _productService.GetProductsAsync(product.CategoryId))
                .Where(p => p.Id != id)
                .Take(4)
                .ToList();

            return View(product);
        }

        [Authorize(Roles = "Seller,Admin")]
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            ViewBag.Categories = await _productService.GetCategoriesAsync();
            return View(new CreateProductViewModel
            {
                Brand = User.Identity?.Name ?? "NovaMart Seller"
            });
        }

        [Authorize(Roles = "Seller,Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateProductViewModel model)
        {
            ViewBag.Categories = await _productService.GetCategoriesAsync();

            int resolvedCategoryId = 0;
            bool creatingNewCat = model.CategoryId == -1 || !string.IsNullOrWhiteSpace(model.NewCategoryName);

            if (creatingNewCat)
            {
                if (string.IsNullOrWhiteSpace(model.NewCategoryName))
                {
                    ModelState.AddModelError("NewCategoryName", "Please enter a name for the new category.");
                }
            }
            else if (!model.CategoryId.HasValue || model.CategoryId.Value <= 0)
            {
                ModelState.AddModelError("CategoryId", "Please select an existing category or add a new one.");
            }
            else
            {
                resolvedCategoryId = model.CategoryId.Value;
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (creatingNewCat)
            {
                var cat = await _productService.GetOrCreateCategoryAsync(
                    model.NewCategoryName!,
                    model.NewCategoryIcon,
                    model.NewCategoryDescription);
                resolvedCategoryId = cat.Id;
                ViewBag.Categories = await _productService.GetCategoriesAsync();
            }

            string resolvedImageUrl = "/images/Novamart3.webp";

            if (model.ImageFile != null && model.ImageFile.Length > 0)
            {
                var ext = Path.GetExtension(model.ImageFile.FileName).ToLowerInvariant();
                var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
                if (!allowed.Contains(ext))
                {
                    ModelState.AddModelError("ImageFile", "Please upload a valid JPG, PNG, WebP, or GIF image.");
                    return View(model);
                }

                var webRoot = !string.IsNullOrEmpty(_env.WebRootPath)
                    ? _env.WebRootPath
                    : Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                var uploadsDir = Path.Combine(webRoot, "uploads", "products");
                if (!Directory.Exists(uploadsDir)) Directory.CreateDirectory(uploadsDir);

                var fileName = $"prod_{Guid.NewGuid():N}{ext}";
                var filePath = Path.Combine(uploadsDir, fileName);
                using var stream = new FileStream(filePath, FileMode.Create);
                await model.ImageFile.CopyToAsync(stream);
                resolvedImageUrl = $"/uploads/products/{fileName}";
            }
            else if (!string.IsNullOrWhiteSpace(model.ImageUrl))
            {
                resolvedImageUrl = model.ImageUrl.Trim();
            }

            var product = new Product
            {
                Name = model.Name.Trim(),
                Brand = model.Brand.Trim(),
                CategoryId = resolvedCategoryId,
                Price = model.Price,
                OriginalPrice = model.OriginalPrice,
                Description = model.Description.Trim(),
                ImageUrl = resolvedImageUrl,
                IsFeatured = model.IsFeatured,
                Rating = 5.0,
                ReviewCount = 0
            };

            var created = await _productService.CreateProductAsync(product, model.InitialStock);
            TempData["SuccessMessage"] = $"Product \"{created.Name}\" added to NovaMart catalog with {model.InitialStock} units in stock!";
            return RedirectToAction(nameof(Details), new { id = created.Id });
        }

        [Authorize(Roles = "Seller,Admin")]
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var product = await _productService.GetProductByIdAsync(id);
            if (product == null) return NotFound();

            var inventory = await _inventoryService.GetInventoryAsync(id);
            ViewBag.Categories = await _productService.GetCategoriesAsync();

            return View(new EditProductViewModel
            {
                Id = product.Id,
                Name = product.Name,
                Brand = product.Brand,
                CategoryId = product.CategoryId,
                Price = product.Price,
                OriginalPrice = product.OriginalPrice,
                Description = product.Description,
                ImageUrl = product.ImageUrl,
                CurrentImageUrl = product.ImageUrl,
                IsFeatured = product.IsFeatured,
                AvailableStock = inventory?.AvailableStock ?? 0
            });
        }

        [Authorize(Roles = "Seller,Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(EditProductViewModel model)
        {
            ViewBag.Categories = await _productService.GetCategoriesAsync();

            int resolvedCategoryId = 0;
            bool creatingNewCat = model.CategoryId == -1 || !string.IsNullOrWhiteSpace(model.NewCategoryName);

            if (creatingNewCat)
            {
                if (string.IsNullOrWhiteSpace(model.NewCategoryName))
                {
                    ModelState.AddModelError("NewCategoryName", "Please enter a name for the new category.");
                }
            }
            else if (!model.CategoryId.HasValue || model.CategoryId.Value <= 0)
            {
                ModelState.AddModelError("CategoryId", "Please select an existing category or add a new one.");
            }
            else
            {
                resolvedCategoryId = model.CategoryId.Value;
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var existing = await _productService.GetProductByIdAsync(model.Id);
            if (existing == null) return NotFound();

            if (creatingNewCat)
            {
                var cat = await _productService.GetOrCreateCategoryAsync(
                    model.NewCategoryName!,
                    model.NewCategoryIcon,
                    model.NewCategoryDescription);
                resolvedCategoryId = cat.Id;
            }

            string resolvedImageUrl = existing.ImageUrl;

            if (model.ImageFile != null && model.ImageFile.Length > 0)
            {
                var ext = Path.GetExtension(model.ImageFile.FileName).ToLowerInvariant();
                var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
                if (!allowed.Contains(ext))
                {
                    ModelState.AddModelError("ImageFile", "Please upload a valid JPG, PNG, WebP, or GIF image.");
                    return View(model);
                }

                var webRoot = !string.IsNullOrEmpty(_env.WebRootPath)
                    ? _env.WebRootPath
                    : Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                var uploadsDir = Path.Combine(webRoot, "uploads", "products");
                if (!Directory.Exists(uploadsDir)) Directory.CreateDirectory(uploadsDir);

                var fileName = $"prod_{Guid.NewGuid():N}{ext}";
                var filePath = Path.Combine(uploadsDir, fileName);
                using var stream = new FileStream(filePath, FileMode.Create);
                await model.ImageFile.CopyToAsync(stream);
                resolvedImageUrl = $"/uploads/products/{fileName}";
            }
            else if (!string.IsNullOrWhiteSpace(model.ImageUrl))
            {
                resolvedImageUrl = model.ImageUrl.Trim();
            }

            var updated = new Product
            {
                Id = model.Id,
                Name = model.Name.Trim(),
                Brand = model.Brand.Trim(),
                CategoryId = resolvedCategoryId,
                Price = model.Price,
                OriginalPrice = model.OriginalPrice,
                Description = model.Description.Trim(),
                ImageUrl = resolvedImageUrl,
                IsFeatured = model.IsFeatured
            };

            await _productService.UpdateProductAsync(updated, model.AvailableStock);
            TempData["SuccessMessage"] = $"Updated \"{updated.Name}\" product details & description successfully!";
            return RedirectToAction(nameof(Details), new { id = updated.Id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddReview(int productId, int rating, string title, string comment)
        {
            if (!User.Identity?.IsAuthenticated ?? true)
            {
                TempData["ErrorMessage"] = "Please sign in to write a review.";
                return RedirectToAction(nameof(Details), new { id = productId });
            }

            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var userName = User.Identity?.Name ?? "Verified Buyer";
            var avatar = User.FindFirst("AvatarUrl")?.Value;
            if (string.IsNullOrWhiteSpace(avatar)) avatar = "/images/avatars/customer.svg";

            await _reviewService.AddReviewAsync(productId, userId, userName, avatar, rating, title, comment);
            TempData["SuccessMessage"] = "Thank you! Your verified review has been published.";
            return RedirectToAction(nameof(Details), new { id = productId });
        }
    }
}
