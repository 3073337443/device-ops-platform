using DeviceOps.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DeviceOps.Api.Contracts;

[Authorize]
[ApiController]
[Route("api/alarms")]
public class AlarmsController : ControllerBase
{
    private readonly AppDbContext _db;

    public AlarmsController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> GetAlarms(
        [FromQuery] AlarmStatus? status,
        [FromQuery] long? deviceId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (page < 1)
        {
            return BadRequest("Page must be greater than 1.");
        }

        if (pageSize < 1 || pageSize > 100)
        {
            return BadRequest("PageSize must be between 1 and 100");
        }

        var query = _db.alarms.AsNoTracking();

        if (status is not null)
        {
            query = query.Where(a => a.Status == status);
        }

        if (deviceId is not null)
        {
            query = query.Where(a => a.DeviceId == deviceId);
        }

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(a => a.CreatedAtUtc)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return Ok(new { total, page, pageSize, items });

    }


    [HttpPost("{id:long}/ack")]
    public async Task<IActionResult> AckAlarms(int id)
    {
        var alarm = await _db.alarms.FirstOrDefaultAsync(a => a.Id == id);
        if (alarm is null)
        {
            return NotFound();
        }
        if (alarm.Status != AlarmStatus.Open)
        {
            return BadRequest("Only OPEN alarms can be acknowledged.");
        }
        alarm.Status = AlarmStatus.Ack;
        alarm.AcknowledgedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return Ok(alarm);
    }


    [HttpPost("{id:long}/resolve")]
    public async Task<IActionResult> ResolveAlarms(int id)
    {
        var alarm = await _db.alarms.FirstOrDefaultAsync(a => a.Id == id);
        if (alarm is null)
        {
            return NotFound();
        }

        if (alarm.Status != AlarmStatus.Ack)
        {
            return BadRequest("Only ACK alarms can be resolved.");
        }
        alarm.Status = AlarmStatus.Resolved;
        alarm.ResolvedAtUtc = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        return Ok(alarm);
    }
}