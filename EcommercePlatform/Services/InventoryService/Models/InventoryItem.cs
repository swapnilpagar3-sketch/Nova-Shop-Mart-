namespace EcommercePlatform.Services.InventoryService.Models
{
    public class InventoryItem
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public int AvailableStock { get; set; }
        public int ReservedStock { get; set; }
        public int LowStockThreshold { get; set; } = 5;
        public DateTime LastRestockedAt { get; set; } = DateTime.UtcNow;

        public bool IsInStock => AvailableStock > 0;
        public bool IsLowStock => AvailableStock <= LowStockThreshold && AvailableStock > 0;
    }
}

