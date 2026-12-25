using DeviceOps.Collector;
using DeviceOps.Collector.Simulation;


var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddHttpClient("api", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Api:BaseUrl"] ?? "http://localhost:5045");
});

var simulatorOptions = builder.Configuration.GetSection("Simulator").Get<SimulatorOptions>() ?? new SimulatorOptions();
var deviceIds = builder.Configuration.GetSection("Collector:DeviceIds").Get<long[]>() ?? [2L];
builder.Services.AddSingleton(new StationSimulator(deviceIds, simulatorOptions));

builder.Services.AddHostedService<CollectorWorker>();

if (builder.Configuration.GetValue<bool>("DeviceSimulator:Run"))
{
    var simOptions = builder.Configuration.GetSection("Simulator").Get<SimulatorOptions>() ?? new SimulatorOptions();
    var simIds = builder.Configuration.GetSection("DeviceSimulator:DeviceIds").Get<long[]>()
        ?? builder.Configuration.GetSection("Collector:DeviceIds").Get<long[]>() ?? [2L];
    var port = builder.Configuration.GetValue<int>("DeviceSimulator:Port", 1502);
    var forcedCode = builder.Configuration.GetValue<byte?>("DeviceSimulator:ForcedExceptionCode");
    await new ModbusStationServer(simIds, simOptions, port, forcedCode).RunAsync(CancellationToken.None);

    return;
}

var host = builder.Build();
host.Run();
