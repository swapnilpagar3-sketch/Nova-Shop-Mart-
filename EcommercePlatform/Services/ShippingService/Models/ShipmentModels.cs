namespace EcommercePlatform.Services.ShippingService.Models
{
    public class Shipment
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public string TrackingNumber { get; set; } = string.Empty;
        public string Carrier { get; set; } = "Express Logistics"; // FedEx, BlueDart, Delhivery, DHL
        public string Status { get; set; } = "Created"; // Created, Packed, Dispatched, InTransit, OutForDelivery, Delivered
        public string DestinationAddress { get; set; } = string.Empty;
        public string DestinationCity { get; set; } = string.Empty;
        public string CurrentLocation { get; set; } = "Fulfillment Hub";
        public DateTime EstimatedDelivery { get; set; } = DateTime.UtcNow.AddDays(3);
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        public List<ShipmentMilestone> Milestones { get; set; } = new();
    }

    public class ShipmentMilestone
    {
        public int Id { get; set; }
        public int ShipmentId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Location { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public bool IsCompleted { get; set; } = true;
    }
}

