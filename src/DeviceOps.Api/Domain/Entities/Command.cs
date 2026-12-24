namespace DeviceOps.Api.Domain.Entities;

public class Command
{
    public long Id { get; set; }
    public long DeviceId { get; set; }
    public Device Device { get; set; } = null!;
    public string Type { get; set; } = string.Empty;
    public string? Payload { get; set; }
    public CommandStatus Status { get; set; } = CommandStatus.Pending;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public string? ResultMessage { get; set; }
}
