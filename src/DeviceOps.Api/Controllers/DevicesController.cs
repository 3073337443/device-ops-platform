using DeviceOps.Api.Data;
using DeviceOps.Api.Contracts;
using Microsoft.AspNetCore.Mvc;
using DeviceOps.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;

namespace DeviceOps.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/devices")]
public class DeviceController : ControllerBase
{
    private readonly AppDbContext _db;

    public DeviceController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(long id)
    {
        var device = await _db.devices
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == id);

        return device is null ? NotFound() : Ok(device);
    }

    [HttpPost]
    public async Task<IActionResult> AddDevice(CreateDeviceRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest("Code and Name are required.");
        }
        var now = DateTime.UtcNow;
        var device = new Device
        {
            Code = request.Code.Trim(),
            Name = request.Name.Trim(),
            GroupId = request.GroupId,
            Unit = request.Unit?.Trim() ?? string.Empty,
            WarningThreshold = request.WarningThreshold,
            CriticalThreshold = request.CriticalThreshold,
            IsEnabled = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.devices.Add(device);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = device.Id }, device);
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var devices = await _db.devices.AsNoTracking().OrderBy(d => d.Code).ToListAsync();
        return Ok(devices);
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> UpdateById(long id, CreateDeviceRequest request)
    {
        var device = await _db.devices.FirstOrDefaultAsync(d => d.Id == id);
        if (device is null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(device.Code) || string.IsNullOrWhiteSpace(device.Name))
        {
            return BadRequest("Code and Name are required.");
        }

        if (device.WarningThreshold is not null
            && device.CriticalThreshold is not null
            && device.CriticalThreshold < device.WarningThreshold)
        {
            return BadRequest("CriticalThreshold must be >= WarningThreshold.");
        }
        if (request.GroupId is not null
            && !await _db.deviceGroups.AnyAsync(g => g.Id == request.GroupId))
        {
            return BadRequest("Group does not exist.");
        }

        device.Code = request.Code.Trim();
        device.Name = request.Name.Trim();
        device.GroupId = request.GroupId;
        device.Unit = request.Unit?.Trim() ?? string.Empty;
        device.WarningThreshold = request.WarningThreshold;
        device.CriticalThreshold = request.CriticalThreshold;
        device.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        return Ok(device);
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> DeleteById(long id)
    {
        var device = await _db.devices.FirstOrDefaultAsync(d => d.Id == id);

        if (device is null)
        {
            return NotFound();
        }

        _db.devices.Remove(device);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    [HttpGet("{id:long}/telemetry")]
    public async Task<IActionResult> GetDeviceTelemetry(
        long id,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20
    )
    {
        if (page < 1)
        {
            return BadRequest("Page must be greater than 1.");
        }

        if (pageSize < 1 || pageSize > 100)
        {
            return BadRequest("PageSize must be between 1 and 100");
        }

        var deviceExists = await _db.devices.AnyAsync(d => d.Id == id);
        if (!deviceExists)
        {
            return NotFound();
        }

        var query = _db.telemetries
            .AsNoTracking()
            .Where(t => t.DeviceId == id);

        if (fromUtc is not null)
        {
            var from = fromUtc.Value;
            query = query.Where(t => t.CollectedAtUtc >= from);
        }

        if (toUtc is not null)
        {
            var to = toUtc.Value;
            query = query.Where(t => t.CollectedAtUtc < to);
        }

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(t => t.CollectedAtUtc)
            .ThenByDescending(t => t.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return Ok(new { total, page, pageSize, items });
    }

    [HttpGet("snapshots")]
    public async Task<IActionResult> GetSnapshots([FromQuery] long? groupId)
    {
        var query = _db.devices.AsNoTracking();
        if (groupId is not null)
        {
            query = query.Where(d => d.GroupId == groupId);
        }

        var devices = await query.OrderBy(d => d.Code).ToArrayAsync();
        var result = new List<DeviceSnapshotResponse>();

        foreach (var device in devices)
        {
            var latest = await _db.telemetries
                .AsNoTracking()
                .Where(t => t.DeviceId == device.Id)
                .OrderByDescending(t => t.CollectedAtUtc)
                .ThenByDescending(t => t.Id)
                .Select(t => new { t.Value, t.CollectedAtUtc })
                .FirstOrDefaultAsync();

            result.Add(new DeviceSnapshotResponse(
            device.Id,
            device.Code,
            device.Name,
            device.GroupId,
            device.Unit,
            device.WarningThreshold,
            device.CriticalThreshold,
            device.IsEnabled,
            latest?.Value,
            latest?.CollectedAtUtc,
            GetDeviceState(device, latest?.Value)));
        }
        return Ok(result);
    }

    private static string GetDeviceState(Device device, double? latestValue)
    {
        if (!device.IsEnabled)
        {
            return "disabled";
        }

        if (latestValue is null)
        {
            return "offline";
        }

        if (device.CriticalThreshold is not null && latestValue >= device.CriticalThreshold)
        {
            return "alarm";
        }

        if (device.WarningThreshold is not null && latestValue >= device.WarningThreshold)
        {
            return "warn";
        }

        return "ok";
    }
}