using System.Net;
using System.Security.Claims;
using System.Text;
using EcommercePlatform.Services.NotificationService;
using EcommercePlatform.Services.OrderService;
using EcommercePlatform.Services.OrderService.Models;
using EcommercePlatform.Services.SagaOrchestrator;
using EcommercePlatform.Services.ShippingService;
using EcommercePlatform.Services.ShippingService.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommercePlatform.Controllers
{
    [Authorize]
    public class OrdersController : Controller
    {
        private readonly IOrderService _orderService;
        private readonly IShippingService _shippingService;
        private readonly IOrderSagaCoordinator _sagaCoordinator;
        private readonly INotificationService _notificationService;
        private readonly IWebHostEnvironment _env;

        public OrdersController(
            IOrderService orderService,
            IShippingService shippingService,
            IOrderSagaCoordinator sagaCoordinator,
            INotificationService notificationService,
            IWebHostEnvironment env)
        {
            _orderService = orderService;
            _shippingService = shippingService;
            _sagaCoordinator = sagaCoordinator;
            _notificationService = notificationService;
            _env = env;
        }

        public async Task<IActionResult> Index()
        {
            await _shippingService.SyncDueDeliveriesAsync();

            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var isPrivileged = User.IsInRole("Admin") || User.IsInRole("DeliveryAgent");

            var orders = isPrivileged
                ? await _orderService.GetAllOrdersAsync()
                : await _orderService.GetUserOrdersAsync(userId);

            var shipments = await _shippingService.GetAllShipmentsAsync();
            ViewBag.ShipmentsMap = shipments.GroupBy(s => s.OrderId).ToDictionary(g => g.Key, g => g.First());

            return View(orders);
        }

        public async Task<IActionResult> Details(int id)
        {
            await _shippingService.SyncDueDeliveriesAsync();

            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var isPrivileged = User.IsInRole("Admin") || User.IsInRole("DeliveryAgent");

            var order = await _orderService.GetOrderByIdAsync(id);
            if (order == null || (!isPrivileged && order.UserId != userId))
            {
                return NotFound();
            }

            ViewBag.Shipment = await _shippingService.GetShipmentByOrderIdAsync(id);
            ViewBag.ReturnRequest = await _orderService.GetReturnRequestByOrderIdAsync(id);
            return View(order);
        }

        [HttpGet]
        public async Task<IActionResult> Invoice(int id, bool autoPrint = false)
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var isUserAdmin = User.IsInRole("Admin");

            var order = await _orderService.GetOrderByIdAsync(id);
            if (order == null || (!isUserAdmin && order.UserId != userId))
            {
                return NotFound();
            }

            ViewBag.Shipment = await _shippingService.GetShipmentByOrderIdAsync(id);
            ViewBag.AutoPrint = autoPrint;
            ViewBag.LogoDataUri = GetLogoDataUri();
            return View(order);
        }

        [HttpGet]
        public async Task<IActionResult> DownloadBill(int id)
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var isUserAdmin = User.IsInRole("Admin");

            var order = await _orderService.GetOrderByIdAsync(id);
            if (order == null || (!isUserAdmin && order.UserId != userId))
            {
                return NotFound();
            }

            var shipment = await _shippingService.GetShipmentByOrderIdAsync(id);
            var html = BuildStandaloneInvoiceHtml(order, shipment, GetLogoDataUri());
            var bytes = Encoding.UTF8.GetBytes(html);

            return File(bytes, "text/html; charset=utf-8", $"NovaMart_Invoice_{order.OrderNumber}.html");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id, string reason = "Customer requested cancellation")
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var order = await _orderService.GetOrderByIdAsync(id);

            if (order == null || (!User.IsInRole("Admin") && order.UserId != userId))
            {
                return NotFound();
            }

            var result = await _sagaCoordinator.ExecuteCancelOrderSagaAsync(id, reason);
            if (!result.Success)
            {
                TempData["ErrorMessage"] = result.Message;
            }
            else
            {
                TempData["SuccessMessage"] = result.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestReturn(int orderId, string reason, string? comments, string resolutionType = "Refund")
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var result = await _orderService.CreateReturnRequestAsync(orderId, userId, reason, comments, resolutionType);

            if (!result.Success)
            {
                TempData["ErrorMessage"] = result.Message;
            }
            else
            {
                await _shippingService.RecordReturnMilestoneAsync(
                    orderId,
                    "ReturnRequested",
                    $"Return Requested by Customer ({reason})",
                    "Customer Pickup Address");

                await _notificationService.SendNotificationAsync(
                    userId,
                    "Return",
                    "Return Request Submitted",
                    $"Your return request for Order #{result.Request!.OrderNumber} ({reason}) has been logged for pickup.",
                    $"/Orders/Details/{orderId}");

                TempData["SuccessMessage"] = result.Message;
            }

            return RedirectToAction(nameof(Details), new { id = orderId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AdvanceShipment(int shipmentId, int orderId)
        {
            if (!User.IsInRole("Admin") && !User.IsInRole("DeliveryAgent"))
            {
                return Forbid();
            }

            await _shippingService.AdvanceShipmentMilestoneAsync(shipmentId);
            TempData["SuccessMessage"] = "Shipment milestone & order status updated successfully!";
            return RedirectToAction(nameof(Details), new { id = orderId });
        }

        private string GetLogoDataUri()
        {
            try
            {
                var webRoot = !string.IsNullOrEmpty(_env.WebRootPath)
                    ? _env.WebRootPath
                    : Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                var logoPath = Path.Combine(webRoot, "images", "Novamart3.webp");
                if (System.IO.File.Exists(logoPath))
                {
                    var bytes = System.IO.File.ReadAllBytes(logoPath);
                    return $"data:image/webp;base64,{Convert.ToBase64String(bytes)}";
                }
            }
            catch
            {
                // Fallback to relative path
            }
            return "/images/Novamart3.webp";
        }

        private static string BuildStandaloneInvoiceHtml(Order order, Shipment? shipment, string logoDataUri)
        {
            static string E(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

            var rows = new StringBuilder();
            int idx = 1;
            foreach (var item in order.Items)
            {
                rows.Append($@"
                <tr>
                    <td style='border:1px solid #ddd;padding:9px;text-align:center;'>{idx}</td>
                    <td style='border:1px solid #ddd;padding:9px;'>{E(item.ProductName)}</td>
                    <td style='border:1px solid #ddd;padding:9px;text-align:right;'>&#8377;{item.UnitPrice:N2}</td>
                    <td style='border:1px solid #ddd;padding:9px;text-align:center;'>{item.Quantity}</td>
                    <td style='border:1px solid #ddd;padding:9px;text-align:right;font-weight:bold;'>&#8377;{item.TotalPrice:N2}</td>
                </tr>");
                idx++;
            }

            var discountRow = order.DiscountAmount > 0
                ? $@"<tr>
                        <td colspan='4' style='border:1px solid #ddd;padding:9px;text-align:right;color:#15803d;'><strong>Promo Discount ({E(order.CouponCode)})</strong></td>
                        <td style='border:1px solid #ddd;padding:9px;text-align:right;color:#15803d;'>-&#8377;{order.DiscountAmount:N2}</td>
                    </tr>"
                : string.Empty;

            var shippingText = order.ShippingFee == 0 ? "FREE" : $"&#8377;{order.ShippingFee:N2}";
            var trackingInfo = shipment != null
                ? $"<br><strong>Courier:</strong> {E(shipment.Carrier)}<br><strong>Tracking ID:</strong> {E(shipment.TrackingNumber)}"
                : string.Empty;

            return $@"<!DOCTYPE html>
<html lang='en'>
<head>
    <meta charset='utf-8' />
    <meta name='viewport' content='width=device-width, initial-scale=1.0' />
    <title>NovaMart Tax Invoice - {E(order.OrderNumber)}</title>
    <style>
        body {{ font-family: 'Segoe UI', Arial, sans-serif; margin: 24px; background: #f8fafc; color: #111827; }}
        .invoice-box {{ max-width: 820px; margin: 0 auto; background: #fff; border: 1px solid #e5e7eb; border-radius: 10px; padding: 28px; box-shadow: 0 4px 18px rgba(0,0,0,0.06); }}
        .toolbar {{ max-width: 820px; margin: 0 auto 14px; display: flex; justify-content: flex-end; gap: 10px; }}
        .btn-print {{ background: #f26522; color: #fff; border: none; padding: 10px 20px; border-radius: 25px; font-weight: 700; cursor: pointer; }}
        @media print {{
            body {{ margin: 0; background: #fff; }}
            .toolbar {{ display: none !important; }}
            .invoice-box {{ border: none; box-shadow: none; padding: 10px; }}
        }}
    </style>
</head>
<body>
    <div class='toolbar'>
        <button class='btn-print' onclick='window.print()'>Print / Save as PDF</button>
    </div>
    <div class='invoice-box'>
        <div style='text-align:center;margin-bottom:18px;'>
            <img src='{logoDataUri}' alt='NovaMart' style='height:54px;margin-bottom:8px;' />
            <div style='font-size:12px;color:#555;line-height:1.5;'>
                NovaMart India Private Limited &bull; Unit 12, BKC Tower, Bandra Kurla Complex, Mumbai &ndash; 400 051<br>
                GSTIN: 27AAACN1234F1ZP &nbsp;|&nbsp; support@novamart.com &nbsp;|&nbsp; Toll-Free: 1800-123-NOVA
            </div>
            <hr style='border:none;border-top:2px solid #f26522;margin:14px 0;' />
            <div style='font-size:20px;font-weight:800;color:#0f2537;'>TAX INVOICE</div>
            <div style='font-size:12px;color:#555;margin-top:4px;'>
                Invoice No: <strong>INV-{E(order.OrderNumber)}</strong> &nbsp;|&nbsp; Date: {order.CreatedAt:dd MMM yyyy, hh:mm tt}
            </div>
        </div>

        <table style='width:100%;border:none;margin-bottom:16px;font-size:13px;'>
            <tr>
                <td style='vertical-align:top;width:55%;padding:4px 0;'>
                    <strong>Bill &amp; Ship To:</strong><br>
                    <strong>{E(order.CustomerName)}</strong><br>
                    {E(order.ShippingAddress)}<br>
                    {E(order.City)} &ndash; {E(order.PostalCode)}<br>
                    Email: {E(order.CustomerEmail)}
                </td>
                <td style='vertical-align:top;width:45%;text-align:right;padding:4px 0;'>
                    <strong>Order Number:</strong> #{E(order.OrderNumber)}<br>
                    <strong>Status:</strong> {E(order.Status)}<br>
                    <strong>Payment:</strong> {E(order.PaymentMethod)} ({E(order.PaymentStatus)}){trackingInfo}
                </td>
            </tr>
        </table>

        <table style='width:100%;border-collapse:collapse;font-size:13px;'>
            <thead>
                <tr style='background:#f26522;color:#fff;'>
                    <th style='border:1px solid #ddd;padding:9px;text-align:center;'>#</th>
                    <th style='border:1px solid #ddd;padding:9px;text-align:left;'>Product Description</th>
                    <th style='border:1px solid #ddd;padding:9px;text-align:right;'>Unit Price</th>
                    <th style='border:1px solid #ddd;padding:9px;text-align:center;'>Qty</th>
                    <th style='border:1px solid #ddd;padding:9px;text-align:right;'>Amount</th>
                </tr>
            </thead>
            <tbody>{rows}</tbody>
            <tfoot>
                <tr>
                    <td colspan='4' style='border:1px solid #ddd;padding:9px;text-align:right;'><strong>Subtotal (Incl. GST)</strong></td>
                    <td style='border:1px solid #ddd;padding:9px;text-align:right;'>&#8377;{order.SubTotal:N2}</td>
                </tr>
                {discountRow}
                <tr>
                    <td colspan='4' style='border:1px solid #ddd;padding:9px;text-align:right;'><strong>Delivery Charges</strong></td>
                    <td style='border:1px solid #ddd;padding:9px;text-align:right;'>{shippingText}</td>
                </tr>
                <tr style='background:#fff3ec;'>
                    <td colspan='4' style='border:1px solid #ddd;padding:11px;text-align:right;font-weight:900;font-size:15px;color:#f26522;'>GRAND TOTAL</td>
                    <td style='border:1px solid #ddd;padding:11px;text-align:right;font-weight:900;font-size:15px;color:#f26522;'>&#8377;{order.TotalAmount:N2}</td>
                </tr>
            </tfoot>
        </table>

        <div style='margin-top:20px;font-size:12px;color:#555;text-align:center;border-top:1px dashed #ccc;padding-top:12px;'>
            Thank you for shopping with <strong>NovaMart India</strong>! For support call <strong>1800-123-NOVA</strong> or email <strong>support@novamart.com</strong><br>
            <em>This is a computer-generated tax invoice and does not require a physical signature.</em>
        </div>
    </div>
</body>
</html>";
        }
    }
}
