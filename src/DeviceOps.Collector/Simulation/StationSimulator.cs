namespace DeviceOps.Collector.Simulation;

public class StationSimulator
{
    private readonly Dictionary<long, StationStateMachine> _stations;
    private DateTime _lastTickUtc;

    public StationSimulator(IEnumerable<long> deviceIds, SimulatorOptions options)
    {
        _stations = deviceIds.Distinct().ToDictionary(id => id, id => new StationStateMachine(id, options));
        _lastTickUtc = DateTime.UtcNow;
    }

    public SimulationFrame Tick(DateTime nowUtc)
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