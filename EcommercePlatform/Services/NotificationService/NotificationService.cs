using EcommercePlatform.Data;
using EcommercePlatform.Services.NotificationService.Models;
using Microsoft.EntityFrameworkCore;

namespace EcommercePlatform.Services.NotificationService
{
    public interface INotificationService
    {
        Task<NotificationMessage> SendNotificationAsync(int userId, string type, string title, string message, string? actionUrl = null);
        Task<List<NotificationMessage>> GetUserNotificationsAsync(int userId);
        Task<int> GetUnreadCountAsync(int userId);
        Task<bool> MarkAsReadAsync(int notificationId);
        Task<bool> MarkAllAsReadAsync(int userId);
    }

    public class NotificationService : INotificationService
    {
        private readonly EcommerceDbContext _context;

        public NotificationService(EcommerceDbContext context)
        {
            _context = context;
        }

        public async Task<NotificationMessage> SendNotificationAsync(int userId, string type, string title, string message, string? actionUrl = null)
        {
            var notif = new NotificationMessage
            {
                UserId = userId,
                Type = type,
                Title = title,
                Message = message,
                ActionUrl = actionUrl,
                IsRead = false,
                CreatedAt = DateTime.UtcNow
            };

            _context.Notifications.Add(notif);
            await _context.SaveChangesAsync();
            return notif;
        }

        public async Task<List<NotificationMessage>> GetUserNotificationsAsync(int userId)
        {
            return await _context.Notifications
                .Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAt)
                .Take(20)
                .ToListAsync();
        }

        public async Task<int> GetUnreadCountAsync(int userId)
        {
            return await _context.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead);
        }

        public async Task<bool> MarkAsReadAsync(int notificationId)
        {
            var notif = await _context.Notifications.FindAsync(notificationId);
            if (notif == null) return false;
            notif.IsRead = true;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> MarkAllAsReadAsync(int userId)
        {
            var unread = await _context.Notifications.Where(n => n.UserId == userId && !n.IsRead).ToListAsync();
            foreach (var n in unread) n.IsRead = true;
            await _context.SaveChangesAsync();
            return true;
        }
    }
}

