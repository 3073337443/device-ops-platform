using DeviceOps.Api.Contracts;
using DeviceOps.Api.Data;
using DeviceOps.Api.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DeviceOps.Api.Controllers;


[Authorize]
[ApiController]
[Route("api/commands")]
public class CommandsController : ControllerBase
{
    private readonly AppDbContext _db;

    public CommandsController(AppDbContext db)
    {
        _db = db;
    }

    [HttpPost]
    public async Task<IActionResult> AddCommand(CreateCommandRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Type))
        {
            return BadRequest("Type is required.");
        }

        if (request.Payload is not null && request.Payload.Length > 500)
        {
            return BadRequest("Payload can't exceed 500 characters.");
        }

        if (!await _db.devices.AnyAsync(d => d.Id == request.DeviceId))
        {
            return NotFound();
        }

        var command = new Command
        {
            DeviceId = request.DeviceId,
            Type = request.Type.Trim(),
            Payload = request.Payload,
            Status = CommandStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow,
        };

        _db.commands.Add(command);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = command.Id }, command);
    }

    [HttpGet]
    public async Task<IActionResult> GetCommand(
        [FromQuery] long? deviceId,
        [FromQuery] CommandStatus? status,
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

        var query = _db.commands.AsNoTracking().AsQueryable();

        if (deviceId is not null)
        {
            query = query.Where(c => c.DeviceId == deviceId);
        }

        if (status is not null)
        {
            query = query.Where(c => c.Status == status);
        }

        var total = await query.CountAsync();
        var commands = await query
            .OrderByDescending(c => c.CreatedAtUtc)
            .ThenByDescending(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return Ok(new { total, page, pageSize, commands });
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(long id)
    {
        var command = await _db.commands
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id);

        return command is null ? NotFound() : Ok(command);
    }
}