namespace DeviceOps.Collector;

public record TelemetrySample(long DeviceId, double Value, string SampleId, DateTime CollectedAtUtc);

public record PendingCommand(long Id, string Type, string? Payload);

public record CompleteCommandRequest(bool Success, string? Message);