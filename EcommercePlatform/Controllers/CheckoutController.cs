using System.Security.Claims;
using EcommercePlatform.Services.CartService;
using EcommercePlatform.Services.DiscountService;
using EcommercePlatform.Services.OrderService;
using EcommercePlatform.Services.SagaOrchestrator;
using EcommercePlatform.Services.ShippingService;
using EcommercePlatform.Services.UserService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EcommercePlatform.Controllers
{
    [Authorize]
    public class CheckoutController : Controller
    {
        private readonly ICartService _cartService;
        private readonly IOrderService _orderService;
        private readonly IUserService _userService;
        private readonly IDiscountService _discountService;
        private readonly IOrderSagaCoordinator _sagaCoordinator;
        private readonly IShippingService _shippingService;

        public CheckoutController(
            ICartService cartService,
            IOrderService orderService,
            IUserService userService,
            IDiscountService discountService,
            IOrderSagaCoordinator sagaCoordinator,
            IShippingService shippingService)
        {
            _cartService = cartService;
            _orderService = orderService;
            _userService = userService;
            _discountService = discountService;
            _sagaCoordinator = sagaCoordinator;
            _shippingService = shippingService;
        }

        private string GetSessionId()
        {
            var sessionKey = "NovaMart_CartSession";
            var session = HttpContext.Session.GetString(sessionKey);
            return session ?? string.Empty;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var sessionId = GetSessionId();
            var user = await _userService.GetUserByIdAsync(userId);

            var items = await _cartService.GetCartItemsAsync(userId, sessionId);
            if (!items.Any())
            {
                TempData["ErrorMessage"] = "Your cart is empty. Please add products before checking out.";
                return RedirectToAction("Index", "Cart");
            }

            var subtotal = items.Sum(i => i.TotalPrice);
            var couponCode = HttpContext.Session.GetString("AppliedCoupon");
            decimal discount = 0;

            if (!string.IsNullOrEmpty(couponCode))
            {
                var couponResult = await _discountService.ValidateAndApplyCouponAsync(couponCode, subtotal);
                if (couponResult.IsValid) discount = couponResult.DiscountAmount;
            }

            var summary = await _cartService.GetCartSummaryAsync(userId, sessionId, discount, couponCode);
            ViewBag.CartSummary = summary;
            ViewBag.User = user;

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PlaceOrder(
            string customerName,
            string customerEmail,
            string address,
            string city,
            string postalCode,
            string paymentMethod,
            DateTime? preferredDeliveryDate = null,
            bool simulatePaymentFailure = false)
        {
            var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
            var sessionId = GetSessionId();

            var items = await _cartService.GetCartItemsAsync(userId, sessionId);
            if (!items.Any())
            {
                TempData["ErrorMessage"] = "Your cart is empty.";
                return RedirectToAction("Index", "Cart");
            }

            var subtotal = items.Sum(i => i.TotalPrice);
            var couponCode = HttpContext.Session.GetString("AppliedCoupon");
            decimal discount = 0;

            if (!string.IsNullOrEmpty(couponCode))
            {
                var couponResult = await _discountService.ValidateAndApplyCouponAsync(couponCode, subtotal);
                if (couponResult.IsValid) discount = couponResult.DiscountAmount;
            }

            var shippingFee = subtotal > 150 ? 0 : 10.00m;

            // 1. Order Service creates draft order
            var order = await _orderService.CreateDraftOrderAsync(
                userId,
                customerName.Trim(),
                customerEmail.Trim(),
                address.Trim(),
                city.Trim(),
                postalCode.Trim(),
                items,
                discount,
                couponCode,
                shippingFee,
                paymentMethod
            );

            // 2. Clear Cart & session coupon
            await _cartService.ClearCartAsync(userId, sessionId);
            HttpContext.Session.Remove("AppliedCoupon");

            var scheduledDate = preferredDeliveryDate.HasValue && preferredDeliveryDate.Value.Date >= DateTime.Now.Date
                ? preferredDeliveryDate.Value.Date
                : DateTime.Now.Date.AddDays(3);

            // 3. Execute Saga Orchestration Workflow
            var sagaResult = await _sagaCoordinator.ExecuteCheckoutSagaAsync(order.Id, simulatePaymentFailure, scheduledDate);

            if (!sagaResult.IsSuccessful)
            {
                TempData["ErrorMessage"] = $"Order placed with alert: {sagaResult.Message}";
                return RedirectToAction("Details", "Orders", new { id = order.Id });
            }

            if (scheduledDate <= DateTime.Now.Date)
            {
                await _shippingService.SyncDueDeliveriesAsync();
                TempData["SuccessMessage"] = $"Order #{order.OrderNumber} placed and delivered as per scheduled date ({scheduledDate:dd MMM yyyy})!";
            }
            else
            {
                TempData["SuccessMessage"] = $"Order #{order.OrderNumber} placed and confirmed! Scheduled delivery date: {scheduledDate:dd MMM yyyy}.";
            }
            return RedirectToAction("Details", "Orders", new { id = order.Id });
        }
    }
}

