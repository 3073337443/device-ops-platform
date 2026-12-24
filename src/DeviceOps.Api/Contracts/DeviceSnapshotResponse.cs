namespace DeviceOps.Api.Contracts;

public record DeviceSnapshotResponse(
    long Id,
    string Code,
    string Name,
    long? GroupId,
    string Unit,
    double? WarningThreshold,
    double? CriticalThreshold,
    bool IsEnabled,
    double? LatestValue,
    DateTime? LatestCollectedAtUtc,
    string State);