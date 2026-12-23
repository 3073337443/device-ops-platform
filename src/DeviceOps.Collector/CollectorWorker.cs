using System.Net;
using System.Net.Http.Json;

namespace DeviceOps.Collector;

public class CollectorWorker : BackgroundService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CollectorWorker> _logger;
    private readonly FileOfflineQueue _fileOfflineQueue = new(Path.Combine(AppContext.BaseDirectory, "offline-queue.json"));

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
            var pending = await _fileOfflineQueue.LoadAsync();
            try
            {
                var samples = deviceIds.Select(id => new TelemetrySample(
                    id,
                    // 模拟数据
                    Math.Round(50 + Random.Shared.NextDouble() * 50, 2),
                    Guid.NewGuid().ToString("N"),
                    DateTime.UtcNow));

                pending.AddRange(samples);

                var batch = pending.Take(500).ToList();
                var rest = pending.Skip(500).ToList();

                var client = _httpClientFactory.CreateClient("api");
                client.DefaultRequestHeaders.Remove("X-Api-Key");
                client.DefaultRequestHeaders.Add("X-Api-Key", apiKey);

                var response = await client.PostAsJsonAsync("/api/telemetry/batch", new { samples = batch }, stoppingToken);
                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation("Batch posted: {Count} samples, status {Status}", batch.Count, (int)response.StatusCode);
                    await _fileOfflineQueue.SaveAsync(rest);
                }
                else if (response.StatusCode == HttpStatusCode.BadRequest)
                {
                    var body = await response.Content.ReadAsStringAsync(stoppingToken);
                    _logger.LogWarning("Batch rejected (400), dropped: {Body}", body);
                    await _fileOfflineQueue.SaveAsync(rest);
                }
                else
                {
                    var body = await response.Content.ReadAsStringAsync(stoppingToken);
                    _logger.LogWarning("Batch failed: {Status} {Body}", (int)response.StatusCode, body);
                    await _fileOfflineQueue.SaveAsync(pending);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Collector cycle failed, queued {Count}", pending.Count);
                if (pending.Count > 0)
                {
                    await _fileOfflineQueue.SaveAsync(pending);
                }
            }

            await Task.Delay(TimeSpan.FromSeconds(interval), stoppingToken);
        }
    }
}