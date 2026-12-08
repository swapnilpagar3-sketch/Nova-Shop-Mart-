using EcommercePlatform.Services.DiscountService;
using EcommercePlatform.Services.ProductService;
using Microsoft.AspNetCore.Mvc;

namespace EcommercePlatform.Controllers
{
    public class HomeController : Controller
    {
        private readonly IProductService _productService;
        private readonly IDiscountService _discountService;

        public HomeController(IProductService productService, IDiscountService discountService)
        {
            _productService = productService;
            _discountService = discountService;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.FeaturedProducts = await _productService.GetFeaturedProductsAsync();
            ViewBag.Categories = await _productService.GetCategoriesAsync();
            ViewBag.ActiveCoupons = await _discountService.GetActiveCouponsAsync();
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }
    }
}
