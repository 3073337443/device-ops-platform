namespace DeviceOps.Api.Domain.Entities;

public class Telemetry
{
    public long Id { get; set; }
    public long DeviceId { get; set; }
    public Device Device { get; set; } = null!;
    public double Value { get; set; }
    public Quality Quality { get; set; } = Quality.Good;
    public string? SampleId { get; set; }
    public DateTime CollectedAtUtc { get; set; }
    public DateTime ReceivedAtUtc { get; set; }
}