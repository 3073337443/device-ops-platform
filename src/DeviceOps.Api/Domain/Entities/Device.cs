namespace DeviceOps.Api.Domain.Entities;

public class Device
{
    public long Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public long? GroupId { get; set; }
    public DeviceGroup? Group { get; set; }
    public string Unit { get; set; } = string.Empty;
    public double? WarningThreshold { get; set; }
    public double? CriticalThreshold { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTime? LastOnlineAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}