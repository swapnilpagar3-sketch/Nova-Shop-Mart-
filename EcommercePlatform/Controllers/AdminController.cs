using EcommercePlatform.Services.InventoryService;
using EcommercePlatform.Services.NotificationService;
using EcommercePlatform.Services.OrderService;
using EcommercePlatform.Services.PaymentService;
using EcommercePlatform.Services.ProductService;
using EcommercePlatform.Services.ShippingService;
using EcommercePlatform.Services.UserService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommercePlatform.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly IUserService _userService;
        private readonly IOrderService _orderService;
        private readonly IShippingService _shippingService;
        private readonly IProductService _productService;
        private readonly IInventoryService _inventoryService;
        private readonly IPaymentService _paymentService;
        private readonly INotificationService _notificationService;

        public AdminController(
            IUserService userService,
            IOrderService orderService,
            IShippingService shippingService,
            IProductService productService,
            IInventoryService inventoryService,
            IPaymentService paymentService,
            INotificationService notificationService)
        {
            _userService = userService;
            _orderService = orderService;
            _shippingService = shippingService;
            _productService = productService;
            _inventoryService = inventoryService;
            _paymentService = paymentService;
            _notificationService = notificationService;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            await _shippingService.SyncDueDeliveriesAsync();

            var users = await _userService.GetAllUsersAsync();
            var orders = await _orderService.GetAllOrdersAsync();
            var shipments = await _shippingService.GetAllShipmentsAsync();
            var products = await _productService.GetProductsAsync();
            var inventory = await _inventoryService.GetAllInventoryAsync();
            var returns = await _orderService.GetAllReturnRequestsAsync();

            ViewBag.Users = users;
            ViewBag.Orders = orders;
            ViewBag.ShipmentsMap = shipments.GroupBy(s => s.OrderId).ToDictionary(g => g.Key, g => g.First());
            ViewBag.Products = products;
            ViewBag.InventoryMap = inventory.GroupBy(i => i.ProductId).ToDictionary(g => g.Key, g => g.First());
            ViewBag.ReturnRequests = returns;

            ViewBag.TotalRevenue = orders.Where(o => o.Status != "Cancelled" && o.Status != "Refunded" && o.Status != "Returned").Sum(o => o.TotalAmount);
            ViewBag.TotalOrders = orders.Count;
            ViewBag.PendingReturns = returns.Count(r => r.Status == "Requested" || r.Status == "PickedUp");
            ViewBag.TotalUsers = users.Count;
            ViewBag.LowStockCount = inventory.Count(i => i.AvailableStock <= i.LowStockThreshold);

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateUserRole(int userId, string role)
        {
            var result = await _userService.UpdateUserRoleAsync(userId, role);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOrderDelivery(int orderId, string shipmentStatus, DateTime deliveryDate, string? location)
        {
            var shipment = await _shippingService.GetShipmentByOrderIdAsync(orderId);
            if (shipment == null)
            {
                TempData["ErrorMessage"] = "No active shipment found for this order.";
                return RedirectToAction(nameof(Index));
            }

            var result = await _shippingService.UpdateDeliveryScheduleAndStatusAsync(
                shipment.Id,
                shipmentStatus,
                deliveryDate,
                location,
                $"Updated by Admin ({User.Identity?.Name})");

            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveReturn(int returnRequestId, string? adminNotes)
        {
            var allReturns = await _orderService.GetAllReturnRequestsAsync();
            var req = allReturns.FirstOrDefault(r => r.Id == returnRequestId);
            if (req == null)
            {
                TempData["ErrorMessage"] = "Return request not found.";
                return RedirectToAction(nameof(Index));
            }

            var order = await _orderService.GetOrderByIdAsync(req.OrderId);
            if (order == null)
            {
                TempData["ErrorMessage"] = "Associated order not found.";
                return RedirectToAction(nameof(Index));
            }

            // Restock items back into inventory
            foreach (var item in order.Items)
            {
                await _inventoryService.RestockAsync(item.ProductId, item.Quantity);
            }

            // Process refund if paid
            string? refundRef = null;
            if (order.PaymentStatus == "Paid")
            {
                var refund = await _paymentService.ProcessRefundAsync(order.Id, order.TotalAmount, $"Customer Return: {req.Reason}");
                refundRef = refund.RefundRef;
            }

            await _orderService.UpdateOrderStatusAsync(order.Id, "Returned", "Refunded");
            await _orderService.UpdateReturnRequestStatusAsync(returnRequestId, "Completed", adminNotes ?? $"Approved & Refunded ({refundRef ?? "Direct"})");
            await _shippingService.RecordReturnMilestoneAsync(
                order.Id,
                "Returned",
                $"Return Completed & Refund Issued {(refundRef != null ? $"({refundRef})" : "")}",
                "NovaMart Returns Center");

            await _notificationService.SendNotificationAsync(
                order.UserId,
                "Refund",
                "Return Approved & Refund Issued",
                $"Your return for Order #{order.OrderNumber} is complete! Refund of ₹{order.TotalAmount:N2} has been initiated.",
                $"/Orders/Details/{order.Id}");

            TempData["SuccessMessage"] = $"Approved return & refunded ₹{order.TotalAmount:N2} for Order #{order.OrderNumber}. Items restocked!";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectReturn(int returnRequestId, string? adminNotes)
        {
            var allReturns = await _orderService.GetAllReturnRequestsAsync();
            var req = allReturns.FirstOrDefault(r => r.Id == returnRequestId);
            if (req == null)
            {
                TempData["ErrorMessage"] = "Return request not found.";
                return RedirectToAction(nameof(Index));
            }

            await _orderService.UpdateReturnRequestStatusAsync(returnRequestId, "Rejected", adminNotes ?? "Rejected by Admin");
            await _orderService.UpdateOrderStatusAsync(req.OrderId, "Delivered");
            await _shippingService.RecordReturnMilestoneAsync(
                req.OrderId,
                "Delivered",
                $"Return Request Declined: {adminNotes ?? "Not eligible for return"}",
                "NovaMart Support Desk");

            await _notificationService.SendNotificationAsync(
                req.UserId,
                "Return",
                "Return Request Update",
                $"Your return request for Order #{req.OrderNumber} was declined. {(string.IsNullOrWhiteSpace(adminNotes) ? "" : "Note: " + adminNotes)}",
                $"/Orders/Details/{req.OrderId}");

            TempData["InfoMessage"] = $"Return request for Order #{req.OrderNumber} has been marked Rejected.";
            return RedirectToAction(nameof(Index));
        }
    }
}

