using DeviceOps.Collector;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddHttpClient("api", client =>
{
    client.BaseAddress = new Uri(builder.Configuration["Api:BaseUrl"] ?? "http://localhost:5045");
});
builder.Services.AddHostedService<CollectorWorker>();

var host = builder.Build();
host.Run();
