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

var host = builder.Build();
host.Run();
