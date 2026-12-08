namespace EcommercePlatform.Services.NotificationService.Models
{
    public class NotificationMessage
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string Type { get; set; } = "Order"; // Order, Payment, Shipping, Refund, System
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? ActionUrl { get; set; }
        public bool IsRead { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}

