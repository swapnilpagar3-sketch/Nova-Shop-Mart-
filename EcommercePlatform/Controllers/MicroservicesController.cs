using EcommercePlatform.Services.EventBus;
using EcommercePlatform.Services.InventoryService;
using EcommercePlatform.Services.OrderService;
using EcommercePlatform.Services.PaymentService;
using EcommercePlatform.Services.ShippingService;
using Microsoft.AspNetCore.Mvc;

namespace EcommercePlatform.Controllers
{
    public class MicroservicesController : Controller
    {
        private readonly IEventBus _eventBus;
        private readonly IInventoryService _inventoryService;
        private readonly IOrderService _orderService;
        private readonly IPaymentService _paymentService;
        private readonly IShippingService _shippingService;

        public MicroservicesController(
            IEventBus eventBus,
            IInventoryService inventoryService,
            IOrderService orderService,
            IPaymentService paymentService,
            IShippingService shippingService)
        {
            _eventBus = eventBus;
            _inventoryService = inventoryService;
            _orderService = orderService;
            _paymentService = paymentService;
            _shippingService = shippingService;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.EventLogs = _eventBus.GetRecentEventLogs();
            ViewBag.Inventory = await _inventoryService.GetAllInventoryAsync();
            ViewBag.Payments = await _paymentService.GetAllTransactionsAsync();
            ViewBag.Shipments = await _shippingService.GetAllShipmentsAsync();
            ViewBag.Orders = await _orderService.GetAllOrdersAsync();
            return View();
        }
    }
}

