using System.Net.Http.Json;

namespace DeviceOps.Collector;

public class CollectorWorker : BackgroundService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CollectorWorker> _logger;

    public CollectorWorker(IHttpClientFactory httpClientFactory, IConfiguration configuration, ILogger<CollectorWorker> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var deviceIds = _configuration.GetSection("Collector:DeviceIds").Get<long[]>() ?? [2L];
        var interval = _configuration.GetValue<int>("Collector:IntervalSeconds", 5);
        var apiKey = _configuration["Api:ApiKey"]
            ?? throw new InvalidOperationException("Api:ApiKey is not configured.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var samples = deviceIds.Select(id => new
                {
                    deviceId = id,
                    // 模拟数据
                    value = Math.Round(50 + Random.Shared.NextDouble() * 50, 2),
                    sampleId = Guid.NewGuid().ToString("N"),
                    collectedAtUtc = DateTime.UtcNow
                }).ToList();

                var client = _httpClientFactory.CreateClient("api");
                client.DefaultRequestHeaders.Remove("X-Api-Key");
                client.DefaultRequestHeaders.Add("X-Api-Key", apiKey);

                var response = await client.PostAsJsonAsync("/api/telemetry/batch", new { samples }, stoppingToken);
                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation("Batch posted: {Count} samples, status {Status}", samples.Count, (int)response.StatusCode);
                }
                else
                {
                    var body = await response.Content.ReadAsStringAsync(stoppingToken);
                    _logger.LogWarning("Batch failed: {Status} {Body}", (int)response.StatusCode, body);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Collector cycle failed");
            }

            await Task.Delay(TimeSpan.FromSeconds(interval), stoppingToken);
        }
    }
}