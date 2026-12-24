using DeviceOps.Api.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DeviceOps.Api.Data;


public static class DbSeeder
{
    public static async Task SeedAminAsync(IServiceProvider services, IConfiguration configuration)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await db.Database.MigrateAsync();

        if (await db.Users.AnyAsync())
        {
            return;
        }

        var password = configuration["Seed:AdminPassword"]
            ?? throw new InvalidOperationException("Seed:AdminPassword is not configured.");

        var hasher = new PasswordHasher<User>();
        var admin = new User
        {
            Username = "admin",
            DisplayName = "管理员",
            Role = UserRole.Admin,
            IsEnabled = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        admin.PasswordHash = hasher.HashPassword(admin, password);
        db.Users.Add(admin);
        await db.SaveChangesAsync();
    }
}