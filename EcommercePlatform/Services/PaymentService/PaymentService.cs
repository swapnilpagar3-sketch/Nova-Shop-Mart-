using EcommercePlatform.Data;
using EcommercePlatform.Services.PaymentService.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommercePlatform.Services.PaymentService
{
    public interface IPaymentService
    {
        Task<PaymentTransaction> ProcessPaymentAsync(int orderId, string orderNumber, decimal amount, string paymentMethod, bool simulateFailure = false);
        Task<(bool Success, string Message, string? RefundRef)> ProcessRefundAsync(int orderId, decimal amount, string reason);
        Task<PaymentTransaction?> GetTransactionByOrderIdAsync(int orderId);
        Task<List<PaymentTransaction>> GetAllTransactionsAsync();
    }

    public class PaymentService : IPaymentService
    {
        private readonly EcommerceDbContext _context;

        public PaymentService(EcommerceDbContext context)
        {
            _context = context;
        }

        public async Task<PaymentTransaction> ProcessPaymentAsync(int orderId, string orderNumber, decimal amount, string paymentMethod, bool simulateFailure = false)
        {
            var txNumber = $"TXN-{DateTime.UtcNow:yyyyMMddHHmmss}-{new Random().Next(1000, 9999)}";
            
            var transaction = new PaymentTransaction
            {
                OrderId = orderId,
                OrderNumber = orderNumber,
                Amount = amount,
                PaymentMethod = paymentMethod,
                TransactionNumber = txNumber,
                ProcessedAt = DateTime.UtcNow
            };

            // Simulate Payment Gateway logic
            if (simulateFailure)
            {
                transaction.Status = "Failed";
                transaction.FailureReason = "Payment gateway declined: Insufficient funds or invalid card verification check (Simulated Scenario).";
            }
            else
            {
                transaction.Status = "Success";
            }

            _context.PaymentTransactions.Add(transaction);
            await _context.SaveChangesAsync();
            return transaction;
        }

        public async Task<(bool Success, string Message, string? RefundRef)> ProcessRefundAsync(int orderId, decimal amount, string reason)
        {
            var tx = await _context.PaymentTransactions.FirstOrDefaultAsync(t => t.OrderId == orderId && t.Status == "Success");
            if (tx == null)
            {
                return (false, "No successful payment transaction found for this order to refund.", null);
            }

            var refundRef = $"RFND-{DateTime.UtcNow:yyyyMMddHHmmss}-{new Random().Next(1000, 9999)}";
            tx.Status = "Refunded";
            tx.RefundReference = refundRef;
            tx.RefundedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return (true, $"Refund of ₹{amount:F2} successfully initiated back to the original payment source.", refundRef);
        }

        public async Task<PaymentTransaction?> GetTransactionByOrderIdAsync(int orderId)
        {
            return await _context.PaymentTransactions.FirstOrDefaultAsync(t => t.OrderId == orderId);
        }

        public async Task<List<PaymentTransaction>> GetAllTransactionsAsync()
        {
            return await _context.PaymentTransactions.OrderByDescending(t => t.ProcessedAt).ToListAsync();
        }
    }
}

