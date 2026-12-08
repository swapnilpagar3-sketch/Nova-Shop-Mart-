namespace EcommercePlatform.Services.OrderService.Models
{
    public class ReturnRequest
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public int UserId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public string? Comments { get; set; }
        public string ResolutionType { get; set; } = "Refund"; // Refund, Replacement
        public string Status { get; set; } = "Requested"; // Requested, Approved, PickupScheduled, PickedUp, Completed, Rejected
        public decimal RefundAmount { get; set; }
        public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ProcessedAt { get; set; }
        public string? AdminNotes { get; set; }
    }
}

