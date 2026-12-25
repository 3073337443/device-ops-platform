namespace DeviceOps.Collector.Simulation;

public enum SlotState { Empty, Charging, Ready, DoorOpening, DoorOpen, Closing, Disabled, Fault }

public enum BatteryState { Charging, Ready, Rented, Fault }

public enum StationEventType
{
    BatteryTaken,
    BatteryReturned,
    ChargingStarted,
    ChargingCompleted,
    SlotDoorOpened,
    SlotDoorClosed,
    SlotFault,
    SlotRecovered,
    StationOffline,
    StationOnline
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