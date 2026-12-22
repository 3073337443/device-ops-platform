namespace DeviceOps.Api.Contracts;

public record TelemetrySampleRequest(long DeviceId, double Value, string? SampleId, DateTime? CollectedAtUtc);

/// <summary>
/// 批量读数
/// </summary>
public record TelemetryBatchRequest(List<TelemetrySampleRequest> Samples);