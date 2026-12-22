using DeviceOps.Api.Data;
using DeviceOps.Api.Contracts;
using DeviceOps.Api.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace DeviceOps.Api.Controllers;

[ApiController]
[Route("api/telemetry")]
public class TelemetryController : ControllerBase
{
    public AppDbContext _db;

    public TelemetryController(AppDbContext db)
    {
        _db = db;
    }

    [HttpPost("batch")]
    public async Task<IActionResult> CollectedDataToTable(TelemetryBatchRequest request)
    {
        if (request is null || request.Samples.Count > 500)
        {
            return BadRequest();
        }

        // 校验不存在的设备id
        var ids = request.Samples.Select(s => s.DeviceId).Distinct().ToList();
        var existingIds = await _db.devices
            .Where(d => ids.Contains(d.Id))
            .Select(d => d.Id)
            .ToListAsync();
        var missingIds = ids.Except(existingIds).ToList();
        if (missingIds.Count > 0)
        {
            return BadRequest(new { message = "Some devices do not exist.", missingIds });
        }

        var utcNow = DateTime.UtcNow;
        var rows = new List<Telemetry>();

        foreach (var sample in request.Samples)
        {
            var telemetry = new Telemetry
            {
                DeviceId = sample.DeviceId,
                Value = sample.Value,
                Quality = Quality.Good,
                SampleId = sample.SampleId,
                CollectedAtUtc = sample.CollectedAtUtc ?? utcNow,
                ReceivedAtUtc = utcNow,
            };
            rows.Add(telemetry);
        }
        _db.AddRange(rows);
        await _db.SaveChangesAsync();

        return Ok(new { accepted = rows.Count });

    }

}