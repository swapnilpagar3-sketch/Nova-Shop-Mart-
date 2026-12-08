using EcommercePlatform.Services.EventBus;
using EcommercePlatform.Services.EventBus.Events;
using EcommercePlatform.Services.InventoryService;
using EcommercePlatform.Services.NotificationService;
using EcommercePlatform.Services.OrderService;
using EcommercePlatform.Services.PaymentService;
using EcommercePlatform.Services.ShippingService;

namespace EcommercePlatform.Services.SagaOrchestrator
{
    public class OrderSagaResult
    {
        public bool IsSuccessful { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public int OrderId { get; set; }
        public string Status { get; set; } = string.Empty;
        public string PaymentStatus { get; set; } = string.Empty;
        public string? TrackingNumber { get; set; }
        public string Message { get; set; } = string.Empty;
        public List<string> ExecutionSteps { get; set; } = new();
    }

    public interface IOrderSagaCoordinator
    {
        Task<OrderSagaResult> ExecuteCheckoutSagaAsync(int orderId, bool simulatePaymentFailure = false, DateTime? preferredDeliveryDate = null);
        Task<(bool Success, string Message, string? RefundRef)> ExecuteCancelOrderSagaAsync(int orderId, string reason);
    }

    public class OrderSagaCoordinator : IOrderSagaCoordinator
    {
        private readonly IOrderService _orderService;
        private readonly IInventoryService _inventoryService;
        private readonly IPaymentService _paymentService;
        private readonly IShippingService _shippingService;
        private readonly INotificationService _notificationService;
        private readonly IEventBus _eventBus;

        public OrderSagaCoordinator(
            IOrderService orderService,
            IInventoryService inventoryService,
            IPaymentService paymentService,
            IShippingService shippingService,
            INotificationService notificationService,
            IEventBus eventBus)
        {
            _orderService = orderService;
            _inventoryService = inventoryService;
            _paymentService = paymentService;
            _shippingService = shippingService;
            _notificationService = notificationService;
            _eventBus = eventBus;
        }

        public async Task<OrderSagaResult> ExecuteCheckoutSagaAsync(int orderId, bool simulatePaymentFailure = false, DateTime? preferredDeliveryDate = null)
        {
            var result = new OrderSagaResult { OrderId = orderId };
            var order = await _orderService.GetOrderByIdAsync(orderId);
            if (order == null)
            {
                result.IsSuccessful = false;
                result.Message = "Order not found";
                return result;
            }
            result.OrderNumber = order.OrderNumber;

            // Step 1: Customer Places Order Event
            result.ExecutionSteps.Add($"[Order Service] Order #{order.OrderNumber} created with status 'PendingPayment'.");
            await _eventBus.PublishAsync(new OrderPlacedEvent
            {
                OrderId = order.Id,
                OrderNumber = order.OrderNumber,
                UserId = order.UserId,
                CustomerEmail = order.CustomerEmail,
                CustomerName = order.CustomerName,
                TotalAmount = order.TotalAmount,
                PaymentMethod = order.PaymentMethod,
                SimulatePaymentFailure = simulatePaymentFailure,
                Items = order.Items.Select(i => new OrderItemDto { ProductId = i.ProductId, ProductName = i.ProductName, Quantity = i.Quantity, UnitPrice = i.UnitPrice }).ToList()
            });

            // Step 2: Inventory Reservation
            var stockItems = order.Items.Select(i => (i.ProductId, i.Quantity)).ToList();
            var reserveResult = await _inventoryService.ReserveStockAsync(order.Id, stockItems);

            if (!reserveResult.Success)
            {
                result.ExecutionSteps.Add($"[Inventory Service] FAILED: {reserveResult.ErrorMessage}. Triggering order cancellation.");
                await _orderService.UpdateOrderStatusAsync(order.Id, "Cancelled", "Failed");
                await _eventBus.PublishAsync(new InventoryReservedEvent { OrderId = order.Id, IsSuccessful = false, Reason = reserveResult.ErrorMessage });
                
                await _notificationService.SendNotificationAsync(order.UserId, "Order", "Order Failed - Out of Stock", $"Unfortunately, some items in Order #{order.OrderNumber} are out of stock.");
                
                result.IsSuccessful = false;
                result.Status = "Cancelled";
                result.PaymentStatus = "Failed";
                result.Message = reserveResult.ErrorMessage ?? "Stock reservation failed.";
                return result;
            }

            result.ExecutionSteps.Add($"[Inventory Service] Successfully reserved {order.Items.Sum(i => i.Quantity)} item(s) for Order #{order.OrderNumber}.");
            await _eventBus.PublishAsync(new InventoryReservedEvent { OrderId = order.Id, IsSuccessful = true });

            // Step 3: Payment Processing
            result.ExecutionSteps.Add($"[Payment Service] Initiating payment authorization (₹{order.TotalAmount:F2} via {order.PaymentMethod})...");
            var paymentTx = await _paymentService.ProcessPaymentAsync(order.Id, order.OrderNumber, order.TotalAmount, order.PaymentMethod, simulatePaymentFailure);

            if (paymentTx.Status == "Failed")
            {
                // SAGA COMPENSATION: Release Inventory & Cancel Order
                result.ExecutionSteps.Add($"[Payment Service] DECLINED: {paymentTx.FailureReason}");
                result.ExecutionSteps.Add($"[Saga Orchestrator] Triggering compensation workflow...");

                await _inventoryService.ReleaseReservationAsync(stockItems);
                result.ExecutionSteps.Add($"[Inventory Service] Compensation complete: Released reserved stock back to available inventory.");

                await _orderService.UpdateOrderStatusAsync(order.Id, "PaymentFailed", "Failed");
                result.ExecutionSteps.Add($"[Order Service] Order #{order.OrderNumber} status set to 'PaymentFailed' (retry available).");

                await _eventBus.PublishAsync(new PaymentCompletedEvent
                {
                    OrderId = order.Id,
                    OrderNumber = order.OrderNumber,
                    TransactionNumber = paymentTx.TransactionNumber,
                    Amount = order.TotalAmount,
                    IsSuccessful = false,
                    FailureReason = paymentTx.FailureReason
                });

                await _notificationService.SendNotificationAsync(order.UserId, "Payment", "Payment Failed for Order", $"Your payment for Order #{order.OrderNumber} could not be processed. Please check your payment details or retry.", $"/Orders/Details/{order.Id}");

                result.IsSuccessful = false;
                result.Status = "PaymentFailed";
                result.PaymentStatus = "Failed";
                result.Message = paymentTx.FailureReason ?? "Payment was declined by gateway.";
                return result;
            }

            result.ExecutionSteps.Add($"[Payment Service] Payment authorized! Tx #{paymentTx.TransactionNumber}.");
            await _eventBus.PublishAsync(new PaymentCompletedEvent
            {
                OrderId = order.Id,
                OrderNumber = order.OrderNumber,
                TransactionNumber = paymentTx.TransactionNumber,
                Amount = order.TotalAmount,
                IsSuccessful = true
            });

            // Step 4: Commit Inventory
            await _inventoryService.CommitReservationAsync(stockItems);
            result.ExecutionSteps.Add($"[Inventory Service] Committed stock deduction for Order #{order.OrderNumber}.");

            // Step 5: Shipping Service
            result.ExecutionSteps.Add($"[Shipping Service] Forwarding order to fulfillment & carrier allocation...");
            var shipment = await _shippingService.CreateShipmentAsync(order.Id, order.OrderNumber, order.ShippingAddress, order.City, preferredDeliveryDate);
            result.ExecutionSteps.Add($"[Shipping Service] Carrier: {shipment.Carrier} &bull; Tracking ID: {shipment.TrackingNumber}.");

            // Step 6: Order Status Updated to Confirmed with Tracking
            await _orderService.UpdateOrderStatusAsync(order.Id, "Confirmed", "Paid", shipment.TrackingNumber);
            result.ExecutionSteps.Add($"[Order Service] Order #{order.OrderNumber} confirmed and marked 'Paid'.");

            await _eventBus.PublishAsync(new OrderConfirmedEvent
            {
                OrderId = order.Id,
                OrderNumber = order.OrderNumber,
                TrackingNumber = shipment.TrackingNumber
            });

            // Step 7: Notification Service sends confirmation
            await _notificationService.SendNotificationAsync(order.UserId, "Order", "Order Confirmed!", $"Order #{order.OrderNumber} has been confirmed! Track shipment with {shipment.TrackingNumber}.", $"/Orders/Details/{order.Id}");
            result.ExecutionSteps.Add($"[Notification Service] Dispatched order confirmation & receipt to {order.CustomerEmail}.");

            result.IsSuccessful = true;
            result.Status = "Confirmed";
            result.PaymentStatus = "Paid";
            result.TrackingNumber = shipment.TrackingNumber;
            result.Message = "Order processed, stock reserved, payment approved, and shipment initiated successfully!";
            return result;
        }

        public async Task<(bool Success, string Message, string? RefundRef)> ExecuteCancelOrderSagaAsync(int orderId, string reason)
        {
            var order = await _orderService.GetOrderByIdAsync(orderId);
            if (order == null) return (false, "Order not found", null);

            var cancelResult = await _orderService.CancelOrderAsync(orderId, reason);
            if (!cancelResult.Success) return (false, cancelResult.Message, null);

            // Restock Inventory
            var stockItems = order.Items.Select(i => (i.ProductId, i.Quantity)).ToList();
            foreach (var (productId, qty) in stockItems)
            {
                await _inventoryService.RestockAsync(productId, qty);
            }

            // Process Payment Refund
            string? refundRef = null;
            if (order.PaymentStatus == "Paid")
            {
                var refundResult = await _paymentService.ProcessRefundAsync(order.Id, order.TotalAmount, reason);
                refundRef = refundResult.RefundRef;
                await _orderService.UpdateOrderStatusAsync(order.Id, "Refunded", "Refunded");

                await _eventBus.PublishAsync(new RefundProcessedEvent
                {
                    OrderId = order.Id,
                    RefundReference = refundRef ?? "N/A",
                    Amount = order.TotalAmount,
                    IsSuccessful = true
                });

                await _notificationService.SendNotificationAsync(order.UserId, "Refund", "Refund Initiated", $"Refund of ₹{order.TotalAmount:F2} for cancelled Order #{order.OrderNumber} has been initiated (Ref: {refundRef}).", $"/Orders/Details/{order.Id}");
            }
            else
            {
                await _notificationService.SendNotificationAsync(order.UserId, "Order", "Order Cancelled", $"Order #{order.OrderNumber} has been cancelled successfully.", $"/Orders/Details/{order.Id}");
            }

            await _eventBus.PublishAsync(new OrderCancelledEvent
            {
                OrderId = order.Id,
                OrderNumber = order.OrderNumber,
                UserId = order.UserId,
                Reason = reason,
                RefundAmount = order.TotalAmount
            });

            return (true, $"Order cancelled successfully. { (refundRef != null ? $"Refund #{refundRef} initiated." : "") }", refundRef);
        }
    }
}

