namespace DeviceOps.Api.Domain.Entities;

public class DeviceGroup
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
