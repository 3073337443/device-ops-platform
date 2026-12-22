using DeviceOps.Api.Data;
using DeviceOps.Api.Contracts;
using Microsoft.AspNetCore.Mvc;
using DeviceOps.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DeviceOps.Api.Controllers;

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
}