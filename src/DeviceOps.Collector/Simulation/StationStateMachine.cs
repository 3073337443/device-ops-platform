namespace DeviceOps.Collector.Simulation;

public record StationTickResult(double TemperatureC, IReadOnlyList<StationEvent> Events);

public class StationStateMachine
{
    private readonly long _stationId;
    private readonly SimulatorOptions _options;
    private readonly Random _random;
    private readonly Slot[] _slots;
    private long _sequence;
    private readonly object _lock = new();
    private int _offlineTicksLeft;

    private sealed class Slot
    {
        public int Index;
        public SlotState State;
        public Battery? Battery;
        public int TransitionTicksLeft;
        public PendingAction Action;
        public int FaultTicksLeft;
    }
    private sealed class Battery
    {
        public string Id = string.Empty;
        public double Soc;
        public BatteryState State;
    }
    private enum PendingAction { None, Borrow, Return }

    public StationStateMachine(long stationId, SimulatorOptions options)
    {
        _stationId = stationId;
        _options = options;
        _random = new Random(options.Seed + (int)(_stationId % 100000));
        var slotCount = Math.Max(1, options.SlotsPerStation);
        _slots = Enumerable.Range(1, slotCount).Select(i => new Slot { Index = i, State = SlotState.Empty }).ToArray();

        var readyCount = Math.Clamp(options.InitialReadyBatteries, 0, slotCount);
        for (var i = 0; i < readyCount; i++)
        {
            _slots[i].State = SlotState.Ready;
            _slots[i].Battery = new Battery
            {
                Id = $"BAT-{_stationId}-{i + 1:D2}",
                Soc = Math.Round(NextDouble(options.InitialSocMin, options.InitialSocMax), 1),
                State = BatteryState.Ready
            };
        }
    }
    private double NextDouble(double min, double max) => min + _random.NextDouble() * (max - min);

    public StationTickResult Tick(DateTime nowUtc, TimeSpan elapsed)
    {
        var events = new List<StationEvent>();
        var elapsedMinutes = Math.Max(0, elapsed.TotalMinutes);

        if (_offlineTicksLeft > 0)
        {
            _offlineTicksLeft--;
            if (_offlineTicksLeft == 0)
            {
                events.Add(NewStationEvent(nowUtc, StationEventType.StationOnline, "station online"));
            }
        }

        foreach (var slot in _slots)
        {
            if (slot.State is SlotState.DoorOpening or SlotState.DoorOpen or SlotState.Closing)
            {
                slot.TransitionTicksLeft--;
                if (slot.TransitionTicksLeft > 0) continue;
                if (slot.State == SlotState.DoorOpening)
                {
                    slot.State = SlotState.DoorOpen;
                    slot.TransitionTicksLeft = 1;
                    events.Add(NewEvent(nowUtc, slot, StationEventType.SlotDoorOpened, "door opened"));
                }
                else if (slot.State == SlotState.DoorOpen)
                {
                    slot.State = SlotState.Closing;
                    slot.TransitionTicksLeft = 1;
                    if (slot.Action == PendingAction.Borrow && slot.Battery is not null)
                    {
                        var battery = slot.Battery;
                        slot.Battery = null;
                        events.Add(NewEvent(nowUtc, slot, StationEventType.BatteryTaken, "battery taken", battery.Id, battery.Soc));
                    }
                    else if (slot.Action == PendingAction.Return)
                    {
                        var battery = new Battery
                        {
                            Id = $"BAT-{_stationId}-{slot.Index:D2}-{_sequence + 1:D4}",
                            Soc = Math.Round(NextDouble(_options.ReturnSocMin, _options.ReturnSocMax), 1),
                            State = BatteryState.Charging
                        };
                        slot.Battery = battery;
                        events.Add(NewEvent(nowUtc, slot, StationEventType.BatteryReturned, "battery returned", battery.Id, battery.Soc));
                        events.Add(NewEvent(nowUtc, slot, StationEventType.ChargingStarted, "charging started", battery.Id, battery.Soc));
                    }
                }
                else
                {
                    slot.State = slot.Action == PendingAction.Borrow ? SlotState.Empty : SlotState.Charging;
                    slot.Action = PendingAction.None;
                }
                continue;
            }
        }

        foreach (var slot in _slots)
        {
            if (slot.State != SlotState.Fault) continue;
            slot.FaultTicksLeft--;
            if (slot.FaultTicksLeft > 0) continue;
            slot.State = slot.Battery is not null ? SlotState.Charging : SlotState.Empty;
            if (slot.Battery is not null) slot.Battery.State = BatteryState.Charging;
            events.Add(NewEvent(nowUtc, slot, StationEventType.SlotRecovered, "slot recovered"));
        }

        if (_offlineTicksLeft > 0)
        {
            var offlineTemp = Math.Round(_options.BaseTemperatureC + _random.NextDouble() - 0.5, 2);
            return new StationTickResult(offlineTemp, events);
        }


        foreach (var slot in _slots)
        {
            if (slot.State != SlotState.Charging || slot.Battery is null) continue;
            slot.Battery.Soc = Math.Round(Math.Min(100, slot.Battery.Soc + _options.ChargeRatePercentPerMinute * elapsedMinutes), 1);
            if (slot.Battery.Soc >= 100)
            {
                slot.Battery.State = BatteryState.Ready;
                slot.State = SlotState.Ready;
                events.Add(NewEvent(nowUtc, slot, StationEventType.ChargingCompleted, "charging completed"));
            }
        }

        if (!_slots.Any(s => s.State == SlotState.Fault) && _random.NextDouble() < _options.FaultProbabilityPerTick)
        {
            var chargingSlots = _slots.Where(s => s.State == SlotState.Charging && s.Battery is not null).ToArray();
            if (chargingSlots.Length > 0)
            {
                var slot = chargingSlots[_random.Next(chargingSlots.Length)];
                slot.State = SlotState.Fault;
                slot.FaultTicksLeft = Math.Max(1, _options.FaultDurationTicks);
                slot.Battery!.State = BatteryState.Fault;
                events.Add(NewEvent(nowUtc, slot, StationEventType.SlotFault, "battery over-temperature"));
            }
        }


        var busy = _slots.Any(s => s.State is SlotState.DoorOpening or SlotState.DoorOpen or SlotState.Closing);

        if (!busy)
        {
            var readySlots = _slots.Where(s => s.State == SlotState.Ready).ToArray();
            var emptySlots = _slots.Where(s => s.State == SlotState.Empty).ToArray();
            if (readySlots.Length > 0 && _random.NextDouble() < _options.BorrowProbabilityPerTick)
            {
                var slot = readySlots[_random.Next(readySlots.Length)];
                slot.State = SlotState.DoorOpening;
                slot.TransitionTicksLeft = 1;
                slot.Action = PendingAction.Borrow;
            }
            else if (emptySlots.Length > 0 && _random.NextDouble() < _options.ReturnProbabilityPerTick)
            {
                var slot = emptySlots[_random.Next(emptySlots.Length)];
                slot.State = SlotState.DoorOpening;
                slot.TransitionTicksLeft = 1;
                slot.Action = PendingAction.Return;
            }
        }

        if (_offlineTicksLeft == 0
            && !_slots.Any(s => s.State is SlotState.DoorOpening or SlotState.DoorOpen or SlotState.Closing)
            && _random.NextDouble() < _options.OfflineProbabilityPerTick)
        {
            _offlineTicksLeft = Math.Max(1, _options.OfflineDurationTicks);
            events.Add(NewStationEvent(nowUtc, StationEventType.StationOffline, "station offline"));
        }


        var chargingCount = _slots.Count(s => s.State == SlotState.Charging);
        var faultCount = _slots.Count(s => s.State == SlotState.Fault);
        var noise = _random.NextDouble() - 0.5;
        var temperature = Math.Round(_options.BaseTemperatureC
            + _options.ChargingHeatPerSlotC * chargingCount
            + _options.FaultHeatC * faultCount + noise, 2);

        return new StationTickResult(temperature, events);
    }

    public bool TryOpenSlot(int slotNumber)
    {
        if (_offlineTicksLeft > 0) return false;
        if (slotNumber < 1 || slotNumber > _slots.Length) return false;
        var slot = _slots[slotNumber - 1];
        if (slot.State is not (SlotState.Ready or SlotState.Empty)) return false;
        slot.State = SlotState.DoorOpening;
        slot.TransitionTicksLeft = 1;
        slot.Action = slot.Battery is not null ? PendingAction.Borrow : PendingAction.Return;
        return true;
    }

    public string DescribeSlots() => $"offline={_offlineTicksLeft > 0};" + string.Join(",", _slots.Select(s => $"{s.Index}:{s.State}"));

    private StationEvent NewEvent(DateTime nowUtc, Slot slot, StationEventType type, string message, string? batteryId = null, double? soc = null)
    {
        _sequence++;
        return new StationEvent(
            EventId: $"{_stationId}-{_sequence}",
            Sequence: _sequence,
            StationId: _stationId,
            SlotId: slot.Index,
            BatteryId: batteryId ?? slot.Battery?.Id,
            Type: type,
            OccurredAtUtc: nowUtc,
            OrderId: null,
            Soc: soc ?? slot.Battery?.Soc,
            TemperatureC: null,
            Message: message);
    }

    private StationEvent NewStationEvent(DateTime nowUtc, StationEventType type, string message)
    {
        _sequence++;
        return new StationEvent(
            EventId: $"{_stationId}-{_sequence}", Sequence: _sequence, StationId: _stationId,
            SlotId: 0, BatteryId: null, Type: type, OccurredAtUtc: nowUtc,
            OrderId: null, Soc: null, TemperatureC: null, Message: message);
    }


}