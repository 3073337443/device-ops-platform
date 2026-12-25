using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using DeviceOps.Collector.Communication;
using DeviceOps.Collector.Simulation;

namespace DeviceOps.Collector;

public class CollectorWorker : BackgroundService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CollectorWorker> _logger;
    private readonly FileOfflineQueue _fileOfflineQueue = new(Path.Combine(AppContext.BaseDirectory, "offline-queue.json"));
    private readonly StationSimulator _simulator;

    private static readonly JsonSerializerOptions EventJsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };


    public CollectorWorker(IHttpClientFactory httpClientFactory, IConfiguration configuration, ILogger<CollectorWorker> logger, StationSimulator simulator)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
        _simulator = simulator;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var deviceIds = _configuration.GetSection("Collector:DeviceIds").Get<long[]>() ?? [2L];
        var interval = _configuration.GetValue<int>("Collector:IntervalSeconds", 5);
        var apiKey = _configuration["Api:ApiKey"]
            ?? throw new InvalidOperationException("Api:ApiKey is not configured.");

        var mode = _configuration["Collector:Mode"] ?? "Simulation";
        var modbusHost = _configuration["Collector:ModbusHost"] ?? "127.0.0.1";
        var modbusPort = _configuration.GetValue<int>("Collector:ModbusPort", 1502);
        var modbusTimeoutMs = _configuration.GetValue<int>("Collector:ModbusTimeoutMs", 1000);

        var modbusRegister = (ushort)_configuration.GetValue<int>("Collector:ModbusRegister", 0);
        var modbusMaxRetries = _configuration.GetValue<int>("Collector:ModbusMaxRetries", 2);
        var modbusRetryDelayMs = _configuration.GetValue<int>("Collector:ModbusRetryDelayMs", 200);
        var consecutiveFailures = new Dictionary<long, int>();


        while (!stoppingToken.IsCancellationRequested)
        {
            var pending = await _fileOfflineQueue.LoadAsync();
            try
            {
                var now = DateTime.UtcNow;
                var samples = new List<TelemetrySample>();
                if (mode.Equals("Modbus", StringComparison.OrdinalIgnoreCase))
                {
                    var modbusTcpClient = new ModbusTcpClient(modbusHost, modbusPort, modbusTimeoutMs);
                    foreach (var deviceId in deviceIds)
                    {
                        var attempts = modbusMaxRetries + 1;
                        for (var attempt = 1; attempt <= attempts; attempt++)
                        {
                            try
                            {
                                var registers = await modbusTcpClient.ReadHoldingRegistersAsync((byte)deviceId, modbusRegister, 1, stoppingToken);
                                samples.Add(new TelemetrySample(deviceId, Math.Round(registers[0] / 10.0, 2), Guid.NewGuid().ToString("N"), now));
                                if (consecutiveFailures.TryGetValue(deviceId, out var previous) && previous > 0)
                                {
                                    _logger.LogInformation("Modbus recovered: device {DeviceId} after {Failures} failed cycles", deviceId, previous);
                                }
                                consecutiveFailures[deviceId] = 0;
                                break;
                            }
                            catch (ModbusDeviceException ex) when (ex.ExceptionCode is 0x01 or 0x02 or 0x03 or 0x0B)
                            {
                                consecutiveFailures[deviceId] = consecutiveFailures.GetValueOrDefault(deviceId) + 1;
                                _logger.LogError("Modbus config error: device {DeviceId}, unit {UnitId}, function {FunctionCode}, exceptionCode {ExceptionCode}, register {Register}",
                                    deviceId, (byte)deviceId, ex.FunctionCode, ex.ExceptionCode, modbusRegister);
                                break;
                            }
                            catch (Exception ex) when (
                                (ex is ModbusDeviceException or ModbusProtocolException or IOException or SocketException) ||
                                (ex is OperationCanceledException && !stoppingToken.IsCancellationRequested))
                            {
                                if (attempt < attempts)
                                {
                                    _logger.LogWarning("Modbus read attempt {Attempt}/{Attempts} failed: device {DeviceId}, {Error}", attempt, attempts, deviceId, ex.Message);
                                    await Task.Delay(modbusRetryDelayMs, stoppingToken);
                                    continue;
                                }
                                var failures = consecutiveFailures.GetValueOrDefault(deviceId) + 1;
                                consecutiveFailures[deviceId] = failures;
                                _logger.LogWarning(ex, "Modbus read failed after {Attempts} attempts: device {DeviceId}, consecutive failed cycles {Failures}", attempts, deviceId, failures);
                            }
                        }
                    }
                }
                else
                {
                    var frame = _simulator.Tick(now);
                    samples = frame.Samples
                        .Select(s => new TelemetrySample(s.DeviceId, s.Value, Guid.NewGuid().ToString("N"), s.CollectedAtUtc))
                        .ToList();
                    foreach (var evt in frame.Events)
                    {
                        _logger.LogInformation("Station {StationId} slot {SlotId} {Type} battery={BatteryId} soc={Soc}",
                            evt.StationId, evt.SlotId, evt.Type, evt.BatteryId, evt.Soc);
                    }
                    await AppendEventsAsync(frame.Events, stoppingToken);
                }
                pending.AddRange(samples);

                if (pending.Count > 0)
                {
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
                await PollCommandsAsync(deviceIds, apiKey, mode, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Command poll failed");
            }

            await Task.Delay(TimeSpan.FromSeconds(interval), stoppingToken);
        }
    }

    private async Task PollCommandsAsync(long[] deviceIds, string apiKey, string mode, CancellationToken stoppingToken)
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

                var (success, message) = await ExecuteCommandAsync(command, deviceId, mode, stoppingToken);

                var complete = await client.PostAsJsonAsync(
                    $"/api/collector/commands/{command.Id}/complete",
                    new CompleteCommandRequest(success, message),
                    stoppingToken);

                _logger.LogInformation(
                    "Command {Id} completed: {Status}",
                command.Id,
                (int)complete.StatusCode
                );
            }
        }
    }

    private async Task AppendEventsAsync(IReadOnlyList<StationEvent> events, CancellationToken stoppingToken)
    {
        if (events.Count == 0) return;
        var configured = _configuration["Simulator:EventsFile"] ?? "logs/station-events.jsonl";
        var path = Path.IsPathRooted(configured) ? configured : Path.Combine(AppContext.BaseDirectory, configured);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var lines = events.Select(e => JsonSerializer.Serialize(e, EventJsonOptions));
        await File.AppendAllLinesAsync(path, lines, stoppingToken);
    }

    private async Task<(bool Success, string Message)> ExecuteCommandAsync(
        PendingCommand command,
        long deviceId,
        string mode,
        CancellationToken stoppingToken)
    {
        if (mode.Equals("Modbus", StringComparison.OrdinalIgnoreCase)
        && command.Type.Equals("open_door", StringComparison.OrdinalIgnoreCase))
        {
            var slot = ParseSlot(command.Payload);
            try
            {
                var modbus = new ModbusTcpClient(
                    _configuration["Collector:ModbusHost"] ?? "127.0.0.1",
                    _configuration.GetValue<int>("Collector:ModbusPort", 1502),
                    _configuration.GetValue<int>("Collector:ModbusTimeoutMs", 1000));

                await modbus.WriteSingleRegisterAsync((byte)deviceId, 1, (ushort)slot, stoppingToken);
                return (true, $"open_door slot={slot} written via Modbus FC06");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Command {Id} Modbus write failed", command.Id);
                return (false, $"open_door failed: {ex.Message}");
            }
        }

        await Task.Delay(300, stoppingToken);
        return (true, $"simulated {command.Type} ok");
    }

    private static int ParseSlot(string? payload)
    {
        if (!string.IsNullOrWhiteSpace(payload))
        {
            foreach (var part in payload.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split('=', 2);
                if (kv.Length == 2 && kv[0].Trim().Equals("slot", StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(kv[1].Trim(), out var slot) && slot >= 1)
                {
                    return slot;
                }
            }
        }
        return 1;
    }

}