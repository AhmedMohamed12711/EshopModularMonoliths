namespace Ordering.Orders.Models;

public class InboxMessage
{
    public Guid Id { get; set; }
    public string EventType { get; set; } = default!;
    public DateTime ProcessedOn { get; set; }
}
