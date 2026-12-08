namespace EcommercePlatform.Services.PaymentService.Models
{
    public class PaymentTransaction
    {
        public int Id { get; set; }
        public string TransactionNumber { get; set; } = string.Empty;
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; } = "CreditCard"; // CreditCard, DebitCard, UPI, NetBanking, COD
        public string Status { get; set; } = "Pending"; // Pending, Success, Failed, Refunded
        public string? FailureReason { get; set; }
        public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
        public string? RefundReference { get; set; }
        public DateTime? RefundedAt { get; set; }
    }
}

