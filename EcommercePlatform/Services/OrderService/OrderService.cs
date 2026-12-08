using EcommercePlatform.Data;
using EcommercePlatform.Services.CartService.Models;
using EcommercePlatform.Services.OrderService.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommercePlatform.Services.OrderService
{
    public interface IOrderService
    {
        Task<Order> CreateDraftOrderAsync(int userId, string customerName, string customerEmail, string address, string city, string postalCode, List<CartItem> cartItems, decimal discountAmount, string? couponCode, decimal shippingFee, string paymentMethod);
        Task<Order?> GetOrderByIdAsync(int id);
        Task<Order?> GetOrderByNumberAsync(string orderNumber);
        Task<List<Order>> GetUserOrdersAsync(int userId);
        Task<List<Order>> GetAllOrdersAsync();
        Task<bool> UpdateOrderStatusAsync(int orderId, string status, string? paymentStatus = null, string? trackingNumber = null);
        Task<(bool Success, string Message)> CancelOrderAsync(int orderId, string reason);
        Task<(bool Success, string Message, ReturnRequest? Request)> CreateReturnRequestAsync(int orderId, int userId, string reason, string? comments, string resolutionType);
        Task<ReturnRequest?> GetReturnRequestByOrderIdAsync(int orderId);
        Task<List<ReturnRequest>> GetAllReturnRequestsAsync();
        Task<(bool Success, string Message)> UpdateReturnRequestStatusAsync(int returnRequestId, string newStatus, string? adminNotes = null);
    }

    public class OrderService : IOrderService
    {
        private readonly EcommerceDbContext _context;

        public OrderService(EcommerceDbContext context)
        {
            _context = context;
        }

        public async Task<Order> CreateDraftOrderAsync(int userId, string customerName, string customerEmail, string address, string city, string postalCode, List<CartItem> cartItems, decimal discountAmount, string? couponCode, decimal shippingFee, string paymentMethod)
        {
            var subtotal = cartItems.Sum(i => i.TotalPrice);
            var total = Math.Max(0, subtotal - discountAmount + shippingFee);
            var orderNumber = $"ORD-{DateTime.UtcNow:yyyyMMdd}-{new Random().Next(10000, 99999)}";

            var order = new Order
            {
                OrderNumber = orderNumber,
                UserId = userId,
                CustomerName = customerName,
                CustomerEmail = customerEmail,
                ShippingAddress = address,
                City = city,
                PostalCode = postalCode,
                SubTotal = subtotal,
                DiscountAmount = discountAmount,
                CouponCode = couponCode,
                ShippingFee = shippingFee,
                TotalAmount = total,
                Status = "PendingPayment",
                PaymentStatus = "Unpaid",
                PaymentMethod = paymentMethod,
                CreatedAt = DateTime.UtcNow
            };

            foreach (var item in cartItems)
            {
                order.Items.Add(new OrderItem
                {
                    ProductId = item.ProductId,
                    ProductName = item.ProductName,
                    ProductImage = item.ProductImage,
                    UnitPrice = item.UnitPrice,
                    Quantity = item.Quantity,
                    TotalPrice = item.TotalPrice
                });
            }

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();
            return order;
        }

        public async Task<Order?> GetOrderByIdAsync(int id)
        {
            return await _context.Orders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id);
        }

        public async Task<Order?> GetOrderByNumberAsync(string orderNumber)
        {
            return await _context.Orders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);
        }

        public async Task<List<Order>> GetUserOrdersAsync(int userId)
        {
            return await _context.Orders
                .Include(o => o.Items)
                .Where(o => o.UserId == userId)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();
        }

        public async Task<List<Order>> GetAllOrdersAsync()
        {
            return await _context.Orders
                .Include(o => o.Items)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();
        }

        public async Task<bool> UpdateOrderStatusAsync(int orderId, string status, string? paymentStatus = null, string? trackingNumber = null)
        {
            var order = await _context.Orders.FindAsync(orderId);
            if (order == null) return false;

            order.Status = status;
            if (!string.IsNullOrEmpty(paymentStatus)) order.PaymentStatus = paymentStatus;
            if (!string.IsNullOrEmpty(trackingNumber)) order.TrackingNumber = trackingNumber;

            if (status == "Cancelled") order.CancelledAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<(bool Success, string Message)> CancelOrderAsync(int orderId, string reason)
        {
            var order = await _context.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == orderId);
            if (order == null) return (false, "Order not found.");

            if (order.Status == "Delivered")
            {
                return (false, "Delivered orders cannot be cancelled directly. Please initiate a return request.");
            }

            if (order.Status == "Cancelled" || order.Status == "Refunded")
            {
                return (false, "Order is already cancelled or refunded.");
            }

            order.Status = "Cancelled";
            order.CancelledAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return (true, "Order has been cancelled.");
        }

        public async Task<(bool Success, string Message, ReturnRequest? Request)> CreateReturnRequestAsync(
            int orderId,
            int userId,
            string reason,
            string? comments,
            string resolutionType)
        {
            var order = await _context.Orders.Include(o => o.Items).FirstOrDefaultAsync(o => o.Id == orderId);
            if (order == null) return (false, "Order not found.", null);
            if (order.UserId != userId) return (false, "Unauthorized return request.", null);

            if (order.Status != "Delivered")
            {
                return (false, "Only delivered orders can be returned.", null);
            }

            var existing = await _context.ReturnRequests.FirstOrDefaultAsync(r => r.OrderId == orderId && r.Status != "Rejected");
            if (existing != null)
            {
                return (false, "A return request already exists for this order.", existing);
            }

            var req = new ReturnRequest
            {
                OrderId = order.Id,
                OrderNumber = order.OrderNumber,
                UserId = order.UserId,
                CustomerName = order.CustomerName,
                Reason = reason.Trim(),
                Comments = comments?.Trim(),
                ResolutionType = string.IsNullOrWhiteSpace(resolutionType) ? "Refund" : resolutionType.Trim(),
                Status = "Requested",
                RefundAmount = order.TotalAmount,
                RequestedAt = DateTime.UtcNow
            };

            order.Status = "ReturnRequested";
            _context.ReturnRequests.Add(req);
            await _context.SaveChangesAsync();

            return (true, $"Return request submitted for Order #{order.OrderNumber}. Pickup & refund review initiated.", req);
        }

        public async Task<ReturnRequest?> GetReturnRequestByOrderIdAsync(int orderId)
        {
            return await _context.ReturnRequests
                .OrderByDescending(r => r.RequestedAt)
                .FirstOrDefaultAsync(r => r.OrderId == orderId);
        }

        public async Task<List<ReturnRequest>> GetAllReturnRequestsAsync()
        {
            return await _context.ReturnRequests
                .OrderByDescending(r => r.RequestedAt)
                .ToListAsync();
        }

        public async Task<(bool Success, string Message)> UpdateReturnRequestStatusAsync(int returnRequestId, string newStatus, string? adminNotes = null)
        {
            var req = await _context.ReturnRequests.FindAsync(returnRequestId);
            if (req == null) return (false, "Return request not found.");

            req.Status = newStatus;
            req.ProcessedAt = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(adminNotes)) req.AdminNotes = adminNotes.Trim();

            await _context.SaveChangesAsync();
            return (true, $"Return request #{req.Id} updated to {newStatus}.");
        }
    }
}

