using EcommercePlatform.Services.NotificationService;
using EcommercePlatform.Services.OrderService;
using EcommercePlatform.Services.ShippingService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommercePlatform.Controllers
{
    [Authorize(Roles = "DeliveryAgent,Admin")]
    public class DeliveryController : Controller
    {
        private readonly IShippingService _shippingService;
        private readonly IOrderService _orderService;
        private readonly INotificationService _notificationService;

        public DeliveryController(
            IShippingService shippingService,
            IOrderService orderService,
            INotificationService notificationService)
        {
            _shippingService = shippingService;
            _orderService = orderService;
            _notificationService = notificationService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? filter = null)
        {
            var autoDelivered = await _shippingService.SyncDueDeliveriesAsync();
            if (autoDelivered > 0)
            {
                TempData["InfoMessage"] = $"{autoDelivered} scheduled order(s) reached their delivery date and were automatically marked Delivered.";
            }

            var shipments = await _shippingService.GetAllShipmentsAsync();
            var orders = await _orderService.GetAllOrdersAsync();
            var orderMap = orders.ToDictionary(o => o.Id, o => o);
            var returns = await _orderService.GetAllReturnRequestsAsync();

            ViewBag.OrderMap = orderMap;
            ViewBag.ReturnPickups = returns.Where(r => r.Status == "Requested" || r.Status == "Approved" || r.Status == "PickupScheduled").ToList();
            ViewBag.Filter = filter;

            ViewBag.TotalShipments = shipments.Count;
            ViewBag.ActiveCount = shipments.Count(s => s.Status != "Delivered" && s.Status != "Returned" && s.Status != "ReturnPickedUp");
            ViewBag.DueTodayCount = shipments.Count(s => s.Status != "Delivered" && s.EstimatedDelivery.Date <= DateTime.Now.Date);
            ViewBag.DeliveredCount = shipments.Count(s => s.Status == "Delivered");
            ViewBag.ReturnPickupCount = ((List<Services.OrderService.Models.ReturnRequest>)ViewBag.ReturnPickups).Count;

            if (!string.IsNullOrWhiteSpace(filter))
            {
                shipments = filter.ToLowerInvariant() switch
                {
                    "active" => shipments.Where(s => s.Status != "Delivered" && s.Status != "Returned").ToList(),
                    "due" => shipments.Where(s => s.Status != "Delivered" && s.EstimatedDelivery.Date <= DateTime.Now.Date).ToList(),
                    "delivered" => shipments.Where(s => s.Status == "Delivered").ToList(),
                    _ => shipments
                };
            }

            return View(shipments);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdvanceStage(int shipmentId)
        {
            var ok = await _shippingService.AdvanceShipmentMilestoneAsync(shipmentId);
            TempData[ok ? "SuccessMessage" : "ErrorMessage"] = ok
                ? "Shipment moved to next delivery stage & order status updated!"
                : "Shipment could not be updated.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateDelivery(
            int shipmentId,
            string status,
            DateTime scheduledDate,
            string? location,
            string? note)
        {
            var result = await _shippingService.UpdateDeliveryScheduleAndStatusAsync(shipmentId, status, scheduledDate, location, note);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkDelivered(int shipmentId)
        {
            var result = await _shippingService.UpdateDeliveryScheduleAndStatusAsync(
                shipmentId,
                "Delivered",
                DateTime.Now.Date,
                null,
                $"Delivered by Delivery Agent ({User.Identity?.Name ?? "NovaMart Courier"})");

            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SyncDue()
        {
            var count = await _shippingService.SyncDueDeliveriesAsync();
            TempData["InfoMessage"] = count > 0
                ? $"Marked {count} scheduled delivery order(s) as Delivered per delivery date!"
                : "All deliveries due today or earlier are already up to date.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmReturnPickup(int returnRequestId)
        {
            var allReturns = await _orderService.GetAllReturnRequestsAsync();
            var req = allReturns.FirstOrDefault(r => r.Id == returnRequestId);
            if (req == null)
            {
                TempData["ErrorMessage"] = "Return request not found.";
                return RedirectToAction(nameof(Index));
            }

            await _orderService.UpdateReturnRequestStatusAsync(returnRequestId, "PickedUp", $"Picked up by {User.Identity?.Name}");
            await _orderService.UpdateOrderStatusAsync(req.OrderId, "ReturnPickedUp");
            await _shippingService.RecordReturnMilestoneAsync(
                req.OrderId,
                "ReturnPickedUp",
                $"Return Package Picked Up by Delivery Agent ({User.Identity?.Name})",
                "Reverse Logistics Hub");

            await _notificationService.SendNotificationAsync(
                req.UserId,
                "Return",
                "Return Package Picked Up",
                $"Your return package for Order #{req.OrderNumber} has been picked up and is awaiting final refund approval.",
                $"/Orders/Details/{req.OrderId}");

            TempData["SuccessMessage"] = $"Confirmed return pickup for Order #{req.OrderNumber}!";
            return RedirectToAction(nameof(Index));
        }
    }
}

