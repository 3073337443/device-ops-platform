using DeviceOps.Api.Domain.Entities;

namespace DeviceOps.Api.Contracts;

public record AlarmResponse(
    long Id,
    long DeviceId,
    string DeviceName,
    string DeviceCode,
    string Unit,
    double? WarningThreshold,
    double? CriticalThreshold,
    AlarmLevel Level,
    string Message,
    double? TriggerValue,
    AlarmStatus Status,
    DateTime CreatedAtUtc,
    DateTime? AcknowledgedAtUtc,
    string? AcknowledgedByName,
    DateTime? ResolvedAtUtc,
    string? ResolvedByName)
{
    public static AlarmResponse From(Alarm alarm) => new(
        alarm.Id,
        alarm.DeviceId,
        alarm.Device?.Name ?? string.Empty,
        alarm.Device?.Code ?? string.Empty,
        alarm.Device?.Unit ?? string.Empty,
        alarm.Device?.WarningThreshold,
        alarm.Device?.CriticalThreshold,
        alarm.Level,
        alarm.Message,
        alarm.TriggerValue,
        alarm.Status,
        alarm.CreatedAtUtc,
        alarm.AcknowledgedAtUtc,
        alarm.AcknowledgedByUser?.DisplayName,
        alarm.ResolvedAtUtc,
        alarm.ResolvedByUser?.DisplayName);
}