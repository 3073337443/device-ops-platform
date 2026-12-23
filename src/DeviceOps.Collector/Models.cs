namespace DeviceOps.Collector;

public record TelemetrySample(long DeviceId, double Value, string SampleId, DateTime CollectedAtUtc);