using HelloGuest.Domain.Common;

namespace HelloGuest.Domain.Entities.Platform;

public class SystemLog : BaseEntity
{
    public DateTime TimestampUtc { get; set; }
    public string Level { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? Exception { get; set; }
    public string? SourceContext { get; set; }
    public string? EventName { get; set; }
    public string? TraceId { get; set; }
    public Guid? RestaurantId { get; set; }
    public Guid? UserId { get; set; }
    public string? RequestPath { get; set; }
    public int? StatusCode { get; set; }
    public string? PropertiesJson { get; set; }
}
