namespace EcommercePlatform.Services.DiscountService.Models
{
    public class Coupon
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string DiscountType { get; set; } = "Percentage"; // Percentage, Fixed
        public decimal Value { get; set; } // e.g. 20 for 20%, 50 for $50
        public decimal MinOrderAmount { get; set; } = 0;
        public decimal? MaxDiscountAmount { get; set; }
        public DateTime ExpiryDate { get; set; } = DateTime.UtcNow.AddDays(90);
        public bool IsActive { get; set; } = true;

        public bool IsValidFor(decimal orderSubtotal)
        {
            return IsActive && DateTime.UtcNow <= ExpiryDate && orderSubtotal >= MinOrderAmount;
        }

        public decimal CalculateDiscount(decimal orderSubtotal)
        {
            if (!IsValidFor(orderSubtotal)) return 0;
            decimal discount = DiscountType == "Percentage"
                ? (orderSubtotal * Value / 100m)
                : Value;
            if (MaxDiscountAmount.HasValue && discount > MaxDiscountAmount.Value)
            {
                discount = MaxDiscountAmount.Value;
            }
            return Math.Min(discount, orderSubtotal);
        }
    }
}

