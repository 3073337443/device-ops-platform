namespace DeviceOps.Collector.Simulation;

public enum SlotState { Empty, Charging, Ready, DoorOpening, DoorOpen, Closing, Disabled }

public enum BatteryState { Charging, Ready, Rented }

public enum StationEventType
{
    BatteryTaken,
    BatteryReturned,
    ChargingStarted,
    ChargingCompleted,
    SlotDoorOpened,
    SlotDoorClosed
}

public record StationEvent(
    string EventId,
    long Sequence,
    long StationId,
    int SlotId,
    string? BatteryId,
    StationEventType Type,
    DateTime OccurredAtUtc,
    string? OrderId,
    double? Soc,
    double? TemperatureC,
    string? Message);

public record StationTelemetry(long DeviceId, double Value, DateTime CollectedAtUtc);

public record SimulationFrame(
    IReadOnlyList<StationTelemetry> Samples,
    IReadOnlyList<StationEvent> Events);