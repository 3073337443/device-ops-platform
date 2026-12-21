namespace DeviceOps.Api.Domain.Entities;

public class Alarm
{
    public long Id { get; set; }
    public long DeviceId { get; set; }
    public Device Device { get; set; } = null!;
    public AlarmLevel Level { get; set; }
    public string Message { get; set; } = string.Empty;
    public double? TriggerValue { get; set; }
    public AlarmStatus Status { get; set; } = AlarmStatus.Open;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? AcknowledgedAtUtc { get; set; }
    public long? AcknowledgedByUserId { get; set; }
    public User? AcknowledgedByUser { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public long? ResolvedByUserId { get; set; }
    public User? ResolvedByUser { get; set; }
}