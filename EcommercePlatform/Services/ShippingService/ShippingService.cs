using EcommercePlatform.Data;
using EcommercePlatform.Services.NotificationService;
using EcommercePlatform.Services.ShippingService.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommercePlatform.Services.ShippingService
{
    public interface IShippingService
    {
        Task<Shipment> CreateShipmentAsync(int orderId, string orderNumber, string address, string city, DateTime? estimatedDelivery = null);
        Task<Shipment?> GetShipmentByOrderIdAsync(int orderId);
        Task<Shipment?> GetShipmentByTrackingNumberAsync(string trackingNumber);
        Task<bool> AdvanceShipmentMilestoneAsync(int shipmentId);
        Task<(bool Success, string Message)> UpdateDeliveryScheduleAndStatusAsync(int shipmentId, string newStatus, DateTime scheduledDate, string? location = null, string? note = null);
        Task<int> SyncDueDeliveriesAsync();
        Task RecordReturnMilestoneAsync(int orderId, string status, string title, string location);
        Task<List<Shipment>> GetAllShipmentsAsync();
    }

    public class ShippingService : IShippingService
    {
        private readonly EcommerceDbContext _context;
        private readonly INotificationService _notificationService;

        public ShippingService(EcommerceDbContext context, INotificationService notificationService)
        {
            _context = context;
            _notificationService = notificationService;
        }

        public async Task<Shipment> CreateShipmentAsync(int orderId, string orderNumber, string address, string city, DateTime? estimatedDelivery = null)
        {
            var tracking = $"TRK-NV-{DateTime.UtcNow:yyyyMMdd}-{new Random().Next(100000, 999999)}";
            var carrier = new[] { "BlueDart Express", "Delhivery Surface", "NovaMart Express", "DTDC Courier" }[new Random().Next(0, 4)];
            var deliveryDate = (estimatedDelivery ?? DateTime.Now.AddDays(3)).Date;

            var shipment = new Shipment
            {
                OrderId = orderId,
                OrderNumber = orderNumber,
                TrackingNumber = tracking,
                Carrier = carrier,
                Status = "Packed",
                DestinationAddress = address,
                DestinationCity = city,
                CurrentLocation = "Central Fulfillment Hub",
                EstimatedDelivery = deliveryDate,
                UpdatedAt = DateTime.UtcNow
            };

            shipment.Milestones.Add(new ShipmentMilestone
            {
                Title = "Order Confirmed & Scheduled",
                Location = $"Scheduled Delivery: {deliveryDate:dd MMM yyyy}",
                Timestamp = DateTime.UtcNow,
                IsCompleted = true
            });

            shipment.Milestones.Add(new ShipmentMilestone
            {
                Title = "Package Packed & Quality Checked",
                Location = "Mumbai Fulfillment Hub",
                Timestamp = DateTime.UtcNow.AddMinutes(5),
                IsCompleted = true
            });

            _context.Shipments.Add(shipment);
            await _context.SaveChangesAsync();
            return shipment;
        }

        public async Task<Shipment?> GetShipmentByOrderIdAsync(int orderId)
        {
            return await _context.Shipments
                .Include(s => s.Milestones)
                .FirstOrDefaultAsync(s => s.OrderId == orderId);
        }

        public async Task<Shipment?> GetShipmentByTrackingNumberAsync(string trackingNumber)
        {
            return await _context.Shipments
                .Include(s => s.Milestones)
                .FirstOrDefaultAsync(s => s.TrackingNumber == trackingNumber);
        }

        public async Task<bool> AdvanceShipmentMilestoneAsync(int shipmentId)
        {
            var shipment = await _context.Shipments.Include(s => s.Milestones).FirstOrDefaultAsync(s => s.Id == shipmentId);
            if (shipment == null) return false;

            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == shipment.OrderId);

            if (shipment.Status == "Created" || shipment.Status == "Packed")
            {
                shipment.Status = "Dispatched";
                shipment.CurrentLocation = "In Transit - Outbound Sorting Hub";
                shipment.Milestones.Add(new ShipmentMilestone { Title = "Dispatched from Warehouse Hub", Location = shipment.CurrentLocation, Timestamp = DateTime.UtcNow, IsCompleted = true });
                if (order != null) order.Status = "Shipped";
            }
            else if (shipment.Status == "Dispatched")
            {
                shipment.Status = "InTransit";
                shipment.CurrentLocation = $"{shipment.DestinationCity} Regional Distribution Centre";
                shipment.Milestones.Add(new ShipmentMilestone { Title = "Arrived at Regional Distribution Hub", Location = shipment.CurrentLocation, Timestamp = DateTime.UtcNow, IsCompleted = true });
                if (order != null) order.Status = "Shipped";
            }
            else if (shipment.Status == "InTransit")
            {
                shipment.Status = "OutForDelivery";
                shipment.CurrentLocation = $"{shipment.DestinationCity} Local Delivery Hub";
                shipment.Milestones.Add(new ShipmentMilestone { Title = "Out for Delivery with Delivery Agent", Location = shipment.CurrentLocation, Timestamp = DateTime.UtcNow, IsCompleted = true });
                if (order != null) order.Status = "OutForDelivery";
            }
            else if (shipment.Status == "OutForDelivery")
            {
                shipment.Status = "Delivered";
                shipment.CurrentLocation = shipment.DestinationAddress;
                shipment.EstimatedDelivery = DateTime.Now.Date;
                shipment.Milestones.Add(new ShipmentMilestone { Title = "Delivered to Customer Doorstep", Location = shipment.DestinationAddress, Timestamp = DateTime.UtcNow, IsCompleted = true });
                if (order != null)
                {
                    order.Status = "Delivered";
                    order.PaymentStatus = "Paid";
                }
            }

            shipment.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            if (order != null)
            {
                await _notificationService.SendNotificationAsync(
                    order.UserId,
                    "Shipping",
                    $"Order #{order.OrderNumber} - {shipment.Status}",
                    $"Your order status is now {shipment.Status} ({shipment.CurrentLocation}). Scheduled delivery: {shipment.EstimatedDelivery:dd MMM yyyy}.",
                    $"/Orders/Details/{order.Id}");
            }

            return true;
        }

        public async Task<(bool Success, string Message)> UpdateDeliveryScheduleAndStatusAsync(
            int shipmentId,
            string newStatus,
            DateTime scheduledDate,
            string? location = null,
            string? note = null)
        {
            var shipment = await _context.Shipments.Include(s => s.Milestones).FirstOrDefaultAsync(s => s.Id == shipmentId);
            if (shipment == null) return (false, "Shipment not found.");

            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == shipment.OrderId);
            if (order != null && (order.Status == "Cancelled" || order.Status == "Refunded"))
            {
                return (false, "Cannot update delivery for a cancelled or refunded order.");
            }

            var allowedStatuses = new[] { "Packed", "Dispatched", "InTransit", "OutForDelivery", "Delivered" };
            if (!allowedStatuses.Contains(newStatus))
            {
                return (false, "Invalid delivery status.");
            }

            shipment.Status = newStatus;
            shipment.EstimatedDelivery = scheduledDate.Date;
            shipment.CurrentLocation = !string.IsNullOrWhiteSpace(location)
                ? location.Trim()
                : (newStatus == "Delivered" ? shipment.DestinationAddress : $"{shipment.DestinationCity} Delivery Hub");

            var milestoneTitle = !string.IsNullOrWhiteSpace(note)
                ? note.Trim()
                : newStatus switch
                {
                    "Packed" => "Order Packed & Scheduled",
                    "Dispatched" => "Dispatched via Courier Partner",
                    "InTransit" => "In Transit to Destination City",
                    "OutForDelivery" => "Out for Delivery with Delivery Agent",
                    "Delivered" => $"Delivered on Scheduled Date ({scheduledDate:dd MMM yyyy})",
                    _ => $"Status Updated to {newStatus}"
                };

            shipment.Milestones.Add(new ShipmentMilestone
            {
                Title = milestoneTitle,
                Location = shipment.CurrentLocation,
                Timestamp = DateTime.UtcNow,
                IsCompleted = true
            });
            shipment.UpdatedAt = DateTime.UtcNow;

            if (order != null)
            {
                order.Status = newStatus switch
                {
                    "Packed" => "Confirmed",
                    "Dispatched" => "Shipped",
                    "InTransit" => "Shipped",
                    "OutForDelivery" => "OutForDelivery",
                    "Delivered" => "Delivered",
                    _ => order.Status
                };

                if (newStatus == "Delivered")
                {
                    order.PaymentStatus = "Paid";
                }
            }

            await _context.SaveChangesAsync();

            if (order != null)
            {
                await _notificationService.SendNotificationAsync(
                    order.UserId,
                    "Shipping",
                    $"Delivery Update: Order #{order.OrderNumber}",
                    $"Status: {order.Status} • Delivery Date: {shipment.EstimatedDelivery:dd MMM yyyy} • {shipment.CurrentLocation}",
                    $"/Orders/Details/{order.Id}");
            }

            return (true, $"Updated shipment #{shipment.TrackingNumber} to '{newStatus}' (Delivery Date: {scheduledDate:dd MMM yyyy}).");
        }

        public async Task<int> SyncDueDeliveriesAsync()
        {
            var today = DateTime.Now.Date;
            var activeStatuses = new[] { "Created", "Packed", "Dispatched", "InTransit", "OutForDelivery" };

            var dueShipments = await _context.Shipments
                .Include(s => s.Milestones)
                .Where(s => activeStatuses.Contains(s.Status) && s.EstimatedDelivery.Date <= today)
                .ToListAsync();

            if (!dueShipments.Any()) return 0;

            int deliveredCount = 0;
            foreach (var shipment in dueShipments)
            {
                var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == shipment.OrderId);
                if (order == null || order.Status == "Cancelled" || order.Status == "Refunded" || order.Status == "Returned" || order.Status == "ReturnRequested")
                {
                    continue;
                }

                shipment.Status = "Delivered";
                shipment.CurrentLocation = shipment.DestinationAddress;
                shipment.UpdatedAt = DateTime.UtcNow;
                shipment.Milestones.Add(new ShipmentMilestone
                {
                    Title = $"Delivered as per Scheduled Date ({shipment.EstimatedDelivery:dd MMM yyyy})",
                    Location = shipment.DestinationAddress,
                    Timestamp = DateTime.UtcNow,
                    IsCompleted = true
                });

                order.Status = "Delivered";
                order.PaymentStatus = "Paid";
                deliveredCount++;

                await _notificationService.SendNotificationAsync(
                    order.UserId,
                    "Order",
                    "Order Delivered!",
                    $"Order #{order.OrderNumber} has been delivered as scheduled on {shipment.EstimatedDelivery:dd MMM yyyy}.",
                    $"/Orders/Details/{order.Id}");
            }

            if (deliveredCount > 0)
            {
                await _context.SaveChangesAsync();
            }

            return deliveredCount;
        }

        public async Task RecordReturnMilestoneAsync(int orderId, string status, string title, string location)
        {
            var shipment = await _context.Shipments.Include(s => s.Milestones).FirstOrDefaultAsync(s => s.OrderId == orderId);
            if (shipment == null) return;

            shipment.Status = status;
            shipment.CurrentLocation = location;
            shipment.UpdatedAt = DateTime.UtcNow;
            shipment.Milestones.Add(new ShipmentMilestone
            {
                Title = title,
                Location = location,
                Timestamp = DateTime.UtcNow,
                IsCompleted = true
            });
            await _context.SaveChangesAsync();
        }

        public async Task<List<Shipment>> GetAllShipmentsAsync()
        {
            return await _context.Shipments.Include(s => s.Milestones).OrderByDescending(s => s.UpdatedAt).ToListAsync();
        }
    }
}
