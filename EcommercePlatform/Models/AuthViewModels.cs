using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace EcommercePlatform.Models
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Email is required")]
        [EmailAddress(ErrorMessage = "Invalid email address format")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public bool RememberMe { get; set; } = false;
        public string? ReturnUrl { get; set; }
    }

    public class RegisterViewModel
    {
        [Required(ErrorMessage = "Full Name is required")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Full name must be at least 2 characters")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email address is required")]
        [EmailAddress(ErrorMessage = "Please provide a valid email")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please select an account role")]
        public string Role { get; set; } = "Customer"; // Customer or Seller

        [Phone]
        [Display(Name = "Phone Number")]
        public string? PhoneNumber { get; set; }

        public string? Address { get; set; }
        public string? City { get; set; }
        public string? PostalCode { get; set; }

        [Required(ErrorMessage = "Password is required")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Password must be at least 6 characters")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please confirm your password")]
        [DataType(DataType.Password)]
        [Compare("Password", ErrorMessage = "Passwords do not match")]
        public string ConfirmPassword { get; set; } = string.Empty;

        // Custom Profile Photo upload at Sign Up
        [Display(Name = "Profile Photo")]
        public IFormFile? PhotoFile { get; set; }

        public string SelectedAvatar { get; set; } = "/images/avatars/customer.svg";
    }

    public class ForgotPasswordViewModel
    {
        [Required(ErrorMessage = "Email address is required")]
        [EmailAddress(ErrorMessage = "Please enter a valid email")]
        public string Email { get; set; } = string.Empty;
    }

    public class ResetPasswordViewModel
    {
        [Required]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Security code / token is required")]
        public string Token { get; set; } = string.Empty;

        [Required(ErrorMessage = "New password is required")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Password must be at least 6 characters")]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please confirm new password")]
        [DataType(DataType.Password)]
        [Compare("NewPassword", ErrorMessage = "Passwords do not match")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public class ProfileViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Full Name is required")]
        public string FullName { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public string? Address { get; set; }
        public string? City { get; set; }
        public string? PostalCode { get; set; }
        public string AvatarUrl { get; set; } = "/images/avatars/default.svg";
        public string Role { get; set; } = "Customer";
        public DateTime CreatedAt { get; set; }

        public IFormFile? NewPhotoFile { get; set; }
    }

    public class CreateProductViewModel
    {
        [Required(ErrorMessage = "Product name is required")]
        [StringLength(150, MinimumLength = 2)]
        [Display(Name = "Product Name")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Brand / Seller store name is required")]
        [StringLength(80)]
        [Display(Name = "Brand / Store Name")]
        public string Brand { get; set; } = string.Empty;

        [Display(Name = "Category")]
        public int? CategoryId { get; set; }

        [StringLength(80, MinimumLength = 2, ErrorMessage = "Category name must be at least 2 characters")]
        [Display(Name = "New Category Name")]
        public string? NewCategoryName { get; set; }

        [Display(Name = "New Category Icon")]
        public string NewCategoryIcon { get; set; } = "bi-tag";

        [StringLength(250)]
        [Display(Name = "New Category Description")]
        public string? NewCategoryDescription { get; set; }

        [Required(ErrorMessage = "Selling price is required")]
        [Range(1, 10000000, ErrorMessage = "Price must be at least ₹1")]
        [Display(Name = "Selling Price (₹)")]
        public decimal Price { get; set; }

        [Range(1, 10000000, ErrorMessage = "Original MRP must be positive")]
        [Display(Name = "Original MRP (₹) - Optional")]
        public decimal? OriginalPrice { get; set; }

        [Required(ErrorMessage = "Initial stock quantity is required")]
        [Range(1, 100000, ErrorMessage = "Stock must be between 1 and 100,000")]
        [Display(Name = "Initial Stock Quantity")]
        public int InitialStock { get; set; } = 25;

        [Required(ErrorMessage = "Description is required")]
        [StringLength(1000, MinimumLength = 10, ErrorMessage = "Please enter at least 10 characters")]
        public string Description { get; set; } = string.Empty;

        [Display(Name = "Product Image Upload")]
        public IFormFile? ImageFile { get; set; }

        [Display(Name = "Or Product Image URL")]
        public string? ImageUrl { get; set; }

        [Display(Name = "Feature as Bestseller on Homepage")]
        public bool IsFeatured { get; set; } = true;
    }

    public class EditProductViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Product name is required")]
        [StringLength(150, MinimumLength = 2)]
        [Display(Name = "Product Name")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Brand / Seller store name is required")]
        [StringLength(80)]
        [Display(Name = "Brand / Store Name")]
        public string Brand { get; set; } = string.Empty;

        [Display(Name = "Category")]
        public int? CategoryId { get; set; }

        [StringLength(80, MinimumLength = 2, ErrorMessage = "Category name must be at least 2 characters")]
        [Display(Name = "New Category Name")]
        public string? NewCategoryName { get; set; }

        [Display(Name = "New Category Icon")]
        public string NewCategoryIcon { get; set; } = "bi-tag";

        [StringLength(250)]
        [Display(Name = "New Category Description")]
        public string? NewCategoryDescription { get; set; }

        [Required(ErrorMessage = "Selling price is required")]
        [Range(1, 10000000, ErrorMessage = "Price must be at least ₹1")]
        [Display(Name = "Selling Price (₹)")]
        public decimal Price { get; set; }

        [Range(1, 10000000, ErrorMessage = "Original MRP must be positive")]
        [Display(Name = "Original MRP (₹) - Optional")]
        public decimal? OriginalPrice { get; set; }

        [Required(ErrorMessage = "Stock quantity is required")]
        [Range(0, 100000, ErrorMessage = "Stock must be between 0 and 100,000")]
        [Display(Name = "Available Stock Quantity")]
        public int AvailableStock { get; set; } = 0;

        [Required(ErrorMessage = "Description is required")]
        [StringLength(1000, MinimumLength = 10, ErrorMessage = "Please enter at least 10 characters")]
        [Display(Name = "Product Description")]
        public string Description { get; set; } = string.Empty;

        [Display(Name = "Upload New Product Image")]
        public IFormFile? ImageFile { get; set; }

        [Display(Name = "Product Image URL")]
        public string? ImageUrl { get; set; }

        public string CurrentImageUrl { get; set; } = "/images/Novamart3.webp";

        [Display(Name = "Feature as Bestseller on Homepage")]
        public bool IsFeatured { get; set; } = true;
    }

    public class ProductAvailabilityViewModel
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string Brand { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public string ImageUrl { get; set; } = "/images/Novamart3.webp";
        public decimal Price { get; set; }
        public int AvailableStock { get; set; }
        public int ReservedStock { get; set; }
        public int LowStockThreshold { get; set; } = 5;
        public DateTime LastRestockedAt { get; set; }
        public bool IsInStock => AvailableStock > 0;
        public bool IsLowStock => AvailableStock > 0 && AvailableStock <= LowStockThreshold;
    }

    public class ReturnOrderViewModel
    {
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }

        [Required(ErrorMessage = "Please select a return reason")]
        [Display(Name = "Reason for Return")]
        public string Reason { get; set; } = "Not satisfied with product quality";

        [StringLength(500)]
        [Display(Name = "Additional Comments")]
        public string? Comments { get; set; }

        [Required]
        [Display(Name = "Preferred Resolution")]
        public string ResolutionType { get; set; } = "Refund";
    }
}
