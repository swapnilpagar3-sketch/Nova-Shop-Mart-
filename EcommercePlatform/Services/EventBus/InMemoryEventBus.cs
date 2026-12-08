using EcommercePlatform.Services.EventBus.Events;

namespace EcommercePlatform.Services.EventBus
{
    public interface IEventBus
    {
        Task PublishAsync<TEvent>(TEvent @event) where TEvent : IIntegrationEvent;
        void Subscribe<TEvent, THandler>() 
            where TEvent : IIntegrationEvent 
            where THandler : IIntegrationEventHandler<TEvent>;
        IReadOnlyList<EventLogEntry> GetRecentEventLogs();
    }

    public interface IIntegrationEventHandler<in TEvent> where TEvent : IIntegrationEvent
    {
        Task HandleAsync(TEvent @event);
    }

    public class EventLogEntry
    {
        public Guid EventId { get; set; }
        public string EventType { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
        public string MicroserviceOrigin { get; set; } = string.Empty;
    }

    public class InMemoryEventBus : IEventBus
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly Dictionary<string, List<Type>> _handlers = new();
        private readonly List<EventLogEntry> _eventLogs = new();
        private readonly object _lock = new();

        public InMemoryEventBus(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        public void Subscribe<TEvent, THandler>()
            where TEvent : IIntegrationEvent
            where THandler : IIntegrationEventHandler<TEvent>
        {
            var eventName = typeof(TEvent).Name;
            lock (_lock)
            {
                if (!_handlers.ContainsKey(eventName))
                {
                    _handlers[eventName] = new List<Type>();
                }
                if (!_handlers[eventName].Contains(typeof(THandler)))
                {
                    _handlers[eventName].Add(typeof(THandler));
                }
            }
        }

        public async Task PublishAsync<TEvent>(TEvent @event) where TEvent : IIntegrationEvent
        {
            var eventName = @event.EventType;

            // Log event for the live microservices visualizer
            lock (_lock)
            {
                _eventLogs.Insert(0, new EventLogEntry
                {
                    EventId = @event.EventId,
                    EventType = eventName,
                    Timestamp = @event.OccurredOn,
                    Summary = GetEventSummary(@event),
                    MicroserviceOrigin = GetOriginService(eventName)
                });
                if (_eventLogs.Count > 100) _eventLogs.RemoveAt(_eventLogs.Count - 1);
            }

            List<Type>? handlerTypes;
            lock (_lock)
            {
                if (!_handlers.TryGetValue(eventName, out handlerTypes)) return;
                handlerTypes = handlerTypes.ToList();
            }

            using var scope = _serviceProvider.CreateScope();
            foreach (var handlerType in handlerTypes)
            {
                var handler = scope.ServiceProvider.GetService(handlerType);
                if (handler != null)
                {
                    var method = handlerType.GetMethod(nameof(IIntegrationEventHandler<TEvent>.HandleAsync));
                    if (method != null)
                    {
                        var task = (Task?)method.Invoke(handler, new object[] { @event });
                        if (task != null) await task;
                    }
                }
            }
        }

        public IReadOnlyList<EventLogEntry> GetRecentEventLogs()
        {
            lock (_lock)
            {
                return _eventLogs.Take(25).ToList();
            }
        }

        private static string GetOriginService(string eventName) => eventName switch
        {
            nameof(OrderPlacedEvent) => "Order Service",
            nameof(InventoryReservedEvent) => "Inventory Service",
            nameof(PaymentCompletedEvent) => "Payment Service",
            nameof(OrderConfirmedEvent) => "Order Service",
            nameof(OrderCancelledEvent) => "Order Service",
            nameof(RefundProcessedEvent) => "Payment Service",
            nameof(ShipmentDispatchedEvent) => "Shipping Service",
            _ => "Event Broker"
        };

        private static string GetEventSummary(IIntegrationEvent @event) => @event switch
        {
            OrderPlacedEvent e => $"Order #{e.OrderNumber} placed for ${e.TotalAmount:F2} by {e.CustomerEmail}",
            InventoryReservedEvent e => e.IsSuccessful ? $"Stock reserved for Order #{e.OrderId}" : $"Stock reservation failed for Order #{e.OrderId}: {e.Reason}",
            PaymentCompletedEvent e => e.IsSuccessful ? $"Payment processed successfully (${e.Amount:F2}) for Order #{e.OrderNumber} (Tx: {e.TransactionNumber})" : $"Payment FAILED for Order #{e.OrderNumber}: {e.FailureReason}",
            OrderConfirmedEvent e => $"Order #{e.OrderNumber} confirmed. Assigned Tracking #{e.TrackingNumber}",
            OrderCancelledEvent e => $"Order #{e.OrderNumber} cancelled. Reason: {e.Reason}",
            RefundProcessedEvent e => $"Refund #{e.RefundReference} of ${e.Amount:F2} processed for Order #{e.OrderId}",
            ShipmentDispatchedEvent e => $"Shipment dispatched via {e.Carrier}. Tracking: {e.TrackingNumber}",
            _ => "Event dispatched"
        };
    }
}

