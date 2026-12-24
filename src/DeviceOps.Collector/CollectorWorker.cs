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

            try
            {
                await PollCommandsAsync(deviceIds, apiKey, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Command poll failed");
            }

            await Task.Delay(TimeSpan.FromSeconds(interval), stoppingToken);
        }
    }

    private async Task PollCommandsAsync(long[] deviceIds, string apiKey, CancellationToken stoppingToken)
    {
        var client = _httpClientFactory.CreateClient("api");
        client.DefaultRequestHeaders.Remove("X-Api-Key");
        client.DefaultRequestHeaders.Add("X-Api-Key", apiKey);

        foreach (var deviceId in deviceIds)
        {
            var response = await client.GetAsync(
                $"/api/collector/commands/pending?deviceId={deviceId}",
                stoppingToken
            );

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Command poll failed for device {DeviceId}: {Status}",
                    deviceId,
                    (int)response.StatusCode);
                continue;
            }

            var commands = await response.Content.ReadFromJsonAsync<List<PendingCommand>>(stoppingToken) ?? new();

            foreach (var command in commands)
            {
                _logger.LogInformation(
                    "Executing command {Id}: {Type} {Payload}",
                    command.Id,
                    command.Type,
                    command.Payload
                );

                await Task.Delay(300, stoppingToken); // 模拟

                var complete = await client.PostAsJsonAsync(
                    $"/api/collector/commands/{command.Id}/complete",
                    new CompleteCommandRequest(true, $"simulated {command.Type} ok"),
                    stoppingToken
                );

                _logger.LogInformation(
                    "Command {Id} completed: {Status}",
                command.Id,
                (int)complete.StatusCode
                );
            }
        }
    }
}