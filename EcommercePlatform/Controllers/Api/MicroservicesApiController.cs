using EcommercePlatform.Services.CartService;
using EcommercePlatform.Services.DiscountService;
using EcommercePlatform.Services.InventoryService;
using EcommercePlatform.Services.NotificationService;
using EcommercePlatform.Services.OrderService;
using EcommercePlatform.Services.PaymentService;
using EcommercePlatform.Services.ProductService;
using EcommercePlatform.Services.ReviewService;
using EcommercePlatform.Services.ShippingService;
using EcommercePlatform.Services.UserService;
using Microsoft.AspNetCore.Mvc;

namespace EcommercePlatform.Controllers.Api
{
    [ApiController]
    [Route("api")]
    public class MicroservicesApiController : ControllerBase
    {
        private readonly IUserService _userService;
        private readonly IProductService _productService;
        private readonly IInventoryService _inventoryService;
        private readonly ICartService _cartService;
        private readonly IOrderService _orderService;
        private readonly IPaymentService _paymentService;
        private readonly IDiscountService _discountService;
        private readonly IShippingService _shippingService;
        private readonly IReviewService _reviewService;
        private readonly INotificationService _notificationService;

        public MicroservicesApiController(
            IUserService userService,
            IProductService productService,
            IInventoryService inventoryService,
            ICartService cartService,
            IOrderService orderService,
            IPaymentService paymentService,
            IDiscountService discountService,
            IShippingService shippingService,
            IReviewService reviewService,
            INotificationService notificationService)
        {
            _userService = userService;
            _productService = productService;
            _inventoryService = inventoryService;
            _cartService = cartService;
            _orderService = orderService;
            _paymentService = paymentService;
            _discountService = discountService;
            _shippingService = shippingService;
            _reviewService = reviewService;
            _notificationService = notificationService;
        }

        // 1. User Service API
        [HttpGet("users/{id}")]
        public async Task<IActionResult> GetUser(int id)
        {
            var user = await _userService.GetUserByIdAsync(id);
            if (user == null) return NotFound();
            return Ok(new { user.Id, user.FullName, user.Email, user.Role, user.AvatarUrl, user.City });
        }

        // 2. Product Service API
        [HttpGet("products")]
        public async Task<IActionResult> GetProducts([FromQuery] int? categoryId, [FromQuery] string? search)
        {
            var products = await _productService.GetProductsAsync(categoryId, search);
            return Ok(products);
        }

        [HttpGet("products/{id}")]
        public async Task<IActionResult> GetProduct(int id)
        {
            var product = await _productService.GetProductByIdAsync(id);
            if (product == null) return NotFound();
            return Ok(product);
        }

        // 3. Inventory Service API
        [HttpGet("inventory/{productId}")]
        public async Task<IActionResult> GetInventory(int productId)
        {
            var inv = await _inventoryService.GetInventoryAsync(productId);
            if (inv == null) return NotFound();
            return Ok(inv);
        }

        // 4. Cart Service API
        [HttpGet("cart")]
        public async Task<IActionResult> GetCart([FromQuery] string sessionId)
        {
            var summary = await _cartService.GetCartSummaryAsync(null, sessionId);
            return Ok(summary);
        }

        // 5. Order Service API
        [HttpGet("orders/{id}")]
        public async Task<IActionResult> GetOrder(int id)
        {
            var order = await _orderService.GetOrderByIdAsync(id);
            if (order == null) return NotFound();
            return Ok(order);
        }

        // 6. Payment Service API
        [HttpGet("payments/order/{orderId}")]
        public async Task<IActionResult> GetPayment(int orderId)
        {
            var tx = await _paymentService.GetTransactionByOrderIdAsync(orderId);
            if (tx == null) return NotFound();
            return Ok(tx);
        }

        // 7. Discount Service API
        [HttpGet("discounts/validate")]
        public async Task<IActionResult> ValidateCoupon([FromQuery] string code, [FromQuery] decimal subtotal)
        {
            var result = await _discountService.ValidateAndApplyCouponAsync(code, subtotal);
            return Ok(new { result.IsValid, result.Message, result.DiscountAmount });
        }

        // 8. Shipping Service API
        [HttpGet("shipping/track/{trackingNumber}")]
        public async Task<IActionResult> TrackShipment(string trackingNumber)
        {
            var shipment = await _shippingService.GetShipmentByTrackingNumberAsync(trackingNumber);
            if (shipment == null) return NotFound();
            return Ok(shipment);
        }

        // 9. Review Service API
        [HttpGet("reviews/{productId}")]
        public async Task<IActionResult> GetReviews(int productId)
        {
            var reviews = await _reviewService.GetReviewsByProductIdAsync(productId);
            return Ok(reviews);
        }

        // 10. Notification Service API
        [HttpGet("notifications/user/{userId}")]
        public async Task<IActionResult> GetNotifications(int userId)
        {
            var notifs = await _notificationService.GetUserNotificationsAsync(userId);
            return Ok(notifs);
        }
    }
}

