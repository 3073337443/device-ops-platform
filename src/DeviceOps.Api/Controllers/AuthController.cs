using DeviceOps.Api.Auth;
using DeviceOps.Api.Contracts;
using DeviceOps.Api.Data;
using DeviceOps.Api.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DeviceOps.Api.Controllers;


[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly TokenService _tokenService;

    public AuthController(AppDbContext db, TokenService tokenService)
    {
        _db = db;
        _tokenService = tokenService;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest("Username and Password are required.");
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Username == request.Username.Trim());
        if (user is null || !user.IsEnabled)
        {
            return Unauthorized();
        }

        var hasher = new PasswordHasher<User>();
        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed)
        {
            return Unauthorized();
        }

        var (token, expiresAtUtc) = _tokenService.CreateToken(user);
        return Ok(new LoginResponse(token, expiresAtUtc, user.Username, user.DisplayName, user.Role.ToString()));
    }
}