namespace DeviceOps.Api.Contracts;

public record CreateDeviceRequest(
    string Code, string Name,
    long? GroupId, string? Unit,
    double? WarningThreshold, double? CriticalThreshold
);