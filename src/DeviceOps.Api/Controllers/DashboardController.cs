using DeviceOps.Api.Contracts;
using DeviceOps.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DeviceOps.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/dashboard")]
public class DashboardController : ControllerBase
{
    private readonly AppDbContext _db;

    public DashboardController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary()
    {
        var since = DateTime.UtcNow.AddHours(-24);

        var deviceCount = await _db.devices.CountAsync();
        var enabledDeviceCount = await _db.devices.CountAsync(d => d.IsEnabled);
        var telemetryLast24h = await _db.telemetries.CountAsync(t => t.ReceivedAtUtc >= since);

        var openAlarms = await _db.alarms.CountAsync(a => a.Status == AlarmStatus.Open);
        var warningOpen = await _db.alarms.CountAsync(a => a.Status == AlarmStatus.Open && a.Level == AlarmLevel.Warning);
        var criticalOpen = await _db.alarms.CountAsync(a => a.Status == AlarmStatus.Open && a.Level == AlarmLevel.Critical);

        var latestAlarms = await _db.alarms
            .AsNoTracking()
            .Where(a => a.Status == AlarmStatus.Open)
            .Include(a => a.Device)
            .Include(a => a.AcknowledgedByUser)
            .Include(a => a.ResolvedByUser)
            .OrderByDescending(a => a.CreatedAtUtc)
            .ThenByDescending(a => a.Id)
            .Take(5)
            .ToListAsync();

        return Ok(new
        {
            deviceCount,
            enabledDeviceCount,
            telemetryLast24h,
            openAlarms,
            warningOpen,
            criticalOpen,
            latestAlarms = latestAlarms.Select(AlarmResponse.From)
        });
    }
}