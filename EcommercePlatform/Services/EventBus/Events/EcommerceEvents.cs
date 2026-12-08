namespace EcommercePlatform.Services.EventBus.Events
{
    public interface IIntegrationEvent
    {
        Guid EventId { get; }
        DateTime OccurredOn { get; }
        string EventType { get; }
    }

    public abstract class IntegrationEvent : IIntegrationEvent
    {
        public Guid EventId { get; } = Guid.NewGuid();
        public DateTime OccurredOn { get; } = DateTime.UtcNow;
        public virtual string EventType => GetType().Name;
    }

    public class OrderPlacedEvent : IntegrationEvent
    {
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public int UserId { get; set; }
        public string CustomerEmail { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public string PaymentMethod { get; set; } = "CreditCard";
        public bool SimulatePaymentFailure { get; set; } = false;
        public List<OrderItemDto> Items { get; set; } = new();
    }

    public class OrderItemDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
    }

    public class InventoryReservedEvent : IntegrationEvent
    {
        public int OrderId { get; set; }
        public bool IsSuccessful { get; set; }
        public string? Reason { get; set; }
    }

    public class PaymentCompletedEvent : IntegrationEvent
    {
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public string TransactionNumber { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public bool IsSuccessful { get; set; }
        public string? FailureReason { get; set; }
    }

    public class OrderConfirmedEvent : IntegrationEvent
    {
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public string TrackingNumber { get; set; } = string.Empty;
    }

    public class OrderCancelledEvent : IntegrationEvent
    {
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public int UserId { get; set; }
        public string Reason { get; set; } = string.Empty;
        public decimal RefundAmount { get; set; }
    }

    public class RefundProcessedEvent : IntegrationEvent
    {
        public int OrderId { get; set; }
        public string RefundReference { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public bool IsSuccessful { get; set; }
    }

    public class ShipmentDispatchedEvent : IntegrationEvent
    {
        public int OrderId { get; set; }
        public string TrackingNumber { get; set; } = string.Empty;
        public string Carrier { get; set; } = string.Empty;
        public DateTime EstimatedDelivery { get; set; }
    }
}

