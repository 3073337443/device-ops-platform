using DeviceOps.Api.Data;
using DeviceOps.Api.Domain.Entities;
using DeviceOps.Api.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;

namespace DeviceOps.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/devicegroups")]
public class DeviceGroupController : ControllerBase
{
    private readonly AppDbContext _db;

    public DeviceGroupController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var groups = await _db.deviceGroups
            .AsNoTracking()
            .OrderBy(g => g.Name)
            .ToListAsync();
        return Ok(groups);
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(long id)
    {
        var group = await _db.deviceGroups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == id);
        return group is null ? NotFound() : Ok(group);
    }

    [HttpGet("{id:long}/devices")]
    public async Task<IActionResult> GetDevicesByGroupId(long id)
    {
        var group = await _db.deviceGroups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == id);

        if (group is null)
        {
            return NotFound();
        }

        var devices = await _db.devices
            .AsNoTracking()
            .Where(d => d.GroupId == id)
            .OrderBy(d => d.Code)
            .ToListAsync();

        return Ok(devices);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateDeviceGroupRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest("Name iis required.");
        }

        var group = new DeviceGroup
        {
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            CreatedAtUtc = DateTime.UtcNow,
        };

        _db.deviceGroups.Add(group);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById), new { id = group.Id }, group);
    }
}