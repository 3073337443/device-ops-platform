using DeviceOps.Api.Data;
using DeviceOps.Api.Contracts;
using DeviceOps.Api.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.AspNetCore.Authorization;
using DeviceOps.Api.Auth;

namespace DeviceOps.Api.Controllers;

[Authorize(AuthenticationSchemes = ApiKeyAuthenticationHandler.SchemeName)]
[ApiController]
[Route("api/telemetry")]
public class TelemetryController : ControllerBase
{
    private readonly AppDbContext _db;

    public TelemetryController(AppDbContext db)
    {
        _db = db;
    }

    [HttpPost("batch")]
    public async Task<IActionResult> CollectedDataToTable(TelemetryBatchRequest request)
    {
        if (request is null || request.Samples.Count == 0 || request.Samples.Count > 500)
        {
            return BadRequest("Samples must contain 1 to 500 items.");
        }

        // 校验不存在的设备id
        var ids = request.Samples.Select(s => s.DeviceId).Distinct().ToList();
        var existingDevices = await _db.devices
            .Where(d => ids.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id);

        var openAlarmKeys = (await _db.alarms
            .Where(a => ids.Contains(a.DeviceId) && a.Status == AlarmStatus.Open)
            .Select(a => new { a.DeviceId, a.Level })
            .ToListAsync())
            .Select(a => (a.DeviceId, a.Level))
            .ToHashSet();

        var missingIds = ids.Except(existingDevices.Keys).ToList();
        if (missingIds.Count > 0)
        {
            return BadRequest(new { message = "Some devices do not exist.", missingIds });
        }

        /*
            existingKeys 存数据库中已存在的 (DeviceId, SampleId)，循环中命中即跳过
            seenKeys 存本批已接受的新键，拦住同批重复。
        */
        var existingKeys = new HashSet<(long DeviceId, string SampleId)>();
        var sampleIds = request.Samples
            .Where(s => !string.IsNullOrWhiteSpace(s.SampleId))
            .Select(s => s.SampleId!.Trim())
            .Distinct()
            .ToList();
        if (sampleIds.Count > 0)
        {
            var existing = await _db.telemetries
                .Where(t => ids.Contains(t.DeviceId)
                    && t.SampleId != null
                    && sampleIds.Contains(t.SampleId))
                .Select(t => new { t.DeviceId, t.SampleId })
                .ToListAsync();

            foreach (var items in existing)
            {
                existingKeys.Add((items.DeviceId, items.SampleId!));
            }
        }

        var utcNow = DateTime.UtcNow;
        var rows = new List<Telemetry>();
        var seenKeys = new HashSet<(long DeviceId, string SampleId)>();
        var duplicates = 0;
        var alarms = new List<Alarm>();

        foreach (var sample in request.Samples)
        {
            var sampleId = string.IsNullOrWhiteSpace(sample.SampleId)
                ? null
                : sample.SampleId.Trim();

            if (sampleId is not null)
            {
                var key = (sample.DeviceId, sampleId);
                if (existingKeys.Contains(key) || !seenKeys.Add(key))
                {
                    duplicates++;
                    continue;
                }
            }

            var telemetry = new Telemetry
            {
                DeviceId = sample.DeviceId,
                Value = sample.Value,
                Quality = Quality.Good,
                SampleId = sampleId,
                CollectedAtUtc = sample.CollectedAtUtc ?? utcNow,
                ReceivedAtUtc = utcNow,
            };
            rows.Add(telemetry);

            var device = existingDevices[sample.DeviceId];
            var Level = GetAlarmLevel(device, sample.Value);
            if (Level is not null && openAlarmKeys.Add((device.Id, Level.Value)))
            {
                alarms.Add(new Alarm
                {
                    DeviceId = device.Id,
                    Level = Level.Value,
                    Message = $"Device {device.Code} value {sample.Value} reached threshold",
                    TriggerValue = sample.Value,
                    Status = AlarmStatus.Open,
                    CreatedAtUtc = utcNow
                });
            }
        }
        if (rows.Count > 0)
        {
            _db.telemetries.AddRange(rows);
            _db.alarms.AddRange(alarms);
            await _db.SaveChangesAsync();
        }

        return Ok(new { accepted = rows.Count, duplicates, alarmsCreated = alarms.Count });

    }

    private static AlarmLevel? GetAlarmLevel(Device device, double value)
    {
        if (device.CriticalThreshold is not null && value >= device.CriticalThreshold)
        {
            return AlarmLevel.Critical;
        }

        if (device.WarningThreshold is not null && value >= device.WarningThreshold)
        {
            return AlarmLevel.Warning;
        }

        return null;
    }
}