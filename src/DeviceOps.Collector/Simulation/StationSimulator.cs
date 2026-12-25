namespace DeviceOps.Collector.Simulation;

public class StationSimulator
{
    private readonly Dictionary<long, StationStateMachine> _stations;
    private DateTime _lastTickUtc;
    private readonly object _lock = new();

    public StationSimulator(IEnumerable<long> deviceIds, SimulatorOptions options)
    {
        _stations = deviceIds.Distinct().ToDictionary(id => id, id => new StationStateMachine(id, options));
        _lastTickUtc = DateTime.UtcNow;
    }

    public SimulationFrame Tick(DateTime nowUtc)
    {
        lock (_lock)
        {
            var elapsed = nowUtc - _lastTickUtc;
            _lastTickUtc = nowUtc;
            var samples = new List<StationTelemetry>();
            var events = new List<StationEvent>();

            foreach (var (deviceId, machine) in _stations)
            {
                var result = machine.Tick(nowUtc, elapsed);
                samples.Add(new StationTelemetry(deviceId, result.TemperatureC, nowUtc));
                events.AddRange(result.Events);
            }
            return new SimulationFrame(samples, events);
        }

    }

    public bool TryOpenSlot(long deviceId, int slotNumber)
    {
        lock (_lock)
        {
            return _stations.TryGetValue(deviceId, out var machine) && machine.TryOpenSlot(slotNumber);
        }
    }

    public string DescribeSlots(long deviceId)
    {
        lock (_lock)
        {
            return _stations.TryGetValue(deviceId, out var machine) ? machine.DescribeSlots() : string.Empty;
        }

    }

}