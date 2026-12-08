namespace EcommercePlatform.Services.CartService.Models
{
    public class CartItem
    {
        public int Id { get; set; }
        public int? UserId { get; set; }
        public string SessionId { get; set; } = string.Empty;
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string ProductImage { get; set; } = string.Empty;
        public int Quantity { get; set; } = 1;
        public decimal UnitPrice { get; set; }
        public DateTime AddedAt { get; set; } = DateTime.UtcNow;

        public decimal TotalPrice => UnitPrice * Quantity;
    }
}

