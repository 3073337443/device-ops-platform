using DeviceOps.Api.Auth;
using DeviceOps.Api.Contracts;
using DeviceOps.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DeviceOps.Api.Controllers;

[Authorize(AuthenticationSchemes = ApiKeyAuthenticationHandler.SchemeName)]
[ApiController]
[Route("api/collector/commands")]
public class CollectorController : ControllerBase
{
    private readonly AppDbContext _db;

    public CollectorController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet("pending")]
    public async Task<IActionResult> GetPending([FromQuery] long deviceId)
    {
        var items = await _db.commands
            .Where(c => c.DeviceId == deviceId && c.Status == CommandStatus.Pending)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Take(20)
            .ToListAsync();

        var now = DateTime.UtcNow;
        foreach (var item in items)
        {
            item.Status = CommandStatus.Sent;
            item.SentAtUtc = now;
        }

        if (items.Count > 0)
        {
            await _db.SaveChangesAsync();
        }

        return Ok(items);
    }

    [HttpPost("{id:long}/complete")]
    public async Task<IActionResult> CompleteCommand(long id, CompleteCommandRequest request)
    {
        var item = await _db.commands.FirstOrDefaultAsync(c => c.Id == id);
        if (item is null)
        {
            return NotFound();
        }

        if (item.Status != CommandStatus.Sent)
        {
            return BadRequest("Only SENT commands can be completed.");
        }

        if (request.Message is not null && request.Message.Length > 500)
        {
            return BadRequest("Message can't exceed 500 characters.");
        }

        item.Status = request.Success ? CommandStatus.Completed : CommandStatus.Failed;
        item.CompletedAtUtc = DateTime.UtcNow;
        item.ResultMessage = string.IsNullOrWhiteSpace(request.Message) ? null : request.Message.Trim();

        await _db.SaveChangesAsync();

        return Ok(item);
    }

}