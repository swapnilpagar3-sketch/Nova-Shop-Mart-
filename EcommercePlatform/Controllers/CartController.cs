using System.Security.Claims;
using EcommercePlatform.Services.CartService;
using EcommercePlatform.Services.DiscountService;
using Microsoft.AspNetCore.Mvc;

namespace EcommercePlatform.Controllers
{
    public class CartController : Controller
    {
        private readonly ICartService _cartService;
        private readonly IDiscountService _discountService;

        public CartController(ICartService cartService, IDiscountService discountService)
        {
            _cartService = cartService;
            _discountService = discountService;
        }

        private string GetSessionId()
        {
            var sessionKey = "NovaMart_CartSession";
            var session = HttpContext.Session.GetString(sessionKey);
            if (string.IsNullOrEmpty(session))
            {
                session = Guid.NewGuid().ToString("N");
                HttpContext.Session.SetString(sessionKey, session);
            }
            return session;
        }

        private int? GetCurrentUserId()
        {
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (int.TryParse(idStr, out var id)) return id;
            }
            return null;
        }

        public async Task<IActionResult> Index()
        {
            var userId = GetCurrentUserId();
            var sessionId = GetSessionId();
            var couponCode = HttpContext.Session.GetString("AppliedCoupon");
            decimal discount = 0;

            var items = await _cartService.GetCartItemsAsync(userId, sessionId);
            var subtotal = items.Sum(i => i.TotalPrice);

            if (!string.IsNullOrEmpty(couponCode))
            {
                var couponResult = await _discountService.ValidateAndApplyCouponAsync(couponCode, subtotal);
                if (couponResult.IsValid)
                {
                    discount = couponResult.DiscountAmount;
                }
                else
                {
                    HttpContext.Session.Remove("AppliedCoupon");
                    couponCode = null;
                }
            }

            var summary = await _cartService.GetCartSummaryAsync(userId, sessionId, discount, couponCode);
            ViewBag.ActiveCoupons = await _discountService.GetActiveCouponsAsync();
            return View(summary);
        }

        [HttpPost]
        public async Task<IActionResult> Add(int productId, string name, string image, decimal price, int quantity = 1, bool isAjax = false)
        {
            var userId = GetCurrentUserId();
            var sessionId = GetSessionId();

            await _cartService.AddToCartAsync(userId, sessionId, productId, name, image, price, quantity);

            if (isAjax || Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                var count = await _cartService.GetCartCountAsync(userId, sessionId);
                return Json(new { success = true, message = $"{name} added to cart!", cartCount = count });
            }

            TempData["SuccessMessage"] = $"{name} added to your cart!";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateQuantity(int cartItemId, int quantity)
        {
            await _cartService.UpdateQuantityAsync(cartItemId, quantity);
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(int cartItemId)
        {
            await _cartService.RemoveItemAsync(cartItemId);
            TempData["InfoMessage"] = "Item removed from cart.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApplyCoupon(string couponCode)
        {
            var userId = GetCurrentUserId();
            var sessionId = GetSessionId();
            var items = await _cartService.GetCartItemsAsync(userId, sessionId);
            var subtotal = items.Sum(i => i.TotalPrice);

            var result = await _discountService.ValidateAndApplyCouponAsync(couponCode, subtotal);
            if (result.IsValid)
            {
                HttpContext.Session.SetString("AppliedCoupon", result.Coupon!.Code);
                TempData["SuccessMessage"] = result.Message;
            }
            else
            {
                HttpContext.Session.Remove("AppliedCoupon");
                TempData["ErrorMessage"] = result.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RemoveCoupon()
        {
            HttpContext.Session.Remove("AppliedCoupon");
            TempData["InfoMessage"] = "Coupon removed.";
            return RedirectToAction(nameof(Index));
        }
    }
}

