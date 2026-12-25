namespace DeviceOps.Collector.Simulation;

public class SimulatorOptions
{
    public int Seed { get; set; } = 20261225;
    public int SlotsPerStation { get; set; } = 8;
    public int InitialReadyBatteries { get; set; } = 5;
    public double InitialSocMin { get; set; } = 80;
    public double InitialSocMax { get; set; } = 100;
    public double ReturnSocMin { get; set; } = 15;
    public double ReturnSocMax { get; set; } = 35;
    public double BorrowProbabilityPerTick { get; set; } = 0.25;
    public double ReturnProbabilityPerTick { get; set; } = 0.2;
    public double ChargeRatePercentPerMinute { get; set; } = 6;
    public double BaseTemperatureC { get; set; } = 38;
    public double ChargingHeatPerSlotC { get; set; } = 6.0;
    public string EventsFile { get; set; } = "logs/station-events.jsonl";
    public double FaultProbabilityPerTick { get; set; } = 0.005;
    public int FaultDurationTicks { get; set; } = 10;
    public double FaultHeatC { get; set; } = 20;
    public double OfflineProbabilityPerTick { get; set; } = 0.002;
    public int OfflineDurationTicks { get; set; } = 15;

}
