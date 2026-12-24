using DeviceOps.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace DeviceOps.Api.Data;

public class AppDbContext : DbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<DeviceGroup> deviceGroups => Set<DeviceGroup>();
    public DbSet<Device> devices => Set<Device>();
    public DbSet<Telemetry> telemetries => Set<Telemetry>();
    public DbSet<Alarm> alarms => Set<Alarm>();
    public DbSet<Command> commands => Set<Command>();

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {

    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.Username).HasMaxLength(64).IsRequired();
            entity.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.PasswordHash).HasMaxLength(255).IsRequired();
            entity.Property(x => x.Role).HasConversion<string>(v => v.ToString().ToUpperInvariant(), v => Enum.Parse<UserRole>(v, true)).HasMaxLength(32).IsRequired();
            entity.HasIndex(x => x.Username).IsUnique();
            entity.Property(x => x.Id).HasColumnType("bigint unsigned");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("datetime(3)");
            entity.Property(x => x.Role).HasDefaultValue(UserRole.Viewer).HasSentinel(UserRole.Viewer);
            entity.Property(x => x.IsEnabled).HasDefaultValue(true);
            entity.Property(x => x.CreatedAtUtc).HasDefaultValueSql("CURRENT_TIMESTAMP(3)");

        });

        modelBuilder.Entity<DeviceGroup>(entity =>
        {
            entity.ToTable("devicegroups");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(500);
            entity.HasIndex(x => x.Name).IsUnique();
            entity.Property(x => x.Id).HasColumnType("bigint unsigned");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("datetime(3)");
            entity.Property(x => x.CreatedAtUtc).HasDefaultValueSql("CURRENT_TIMESTAMP(3)");
        });

        modelBuilder.Entity<Device>(entity =>
        {
            entity.ToTable("devices");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Code).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Unit).HasMaxLength(32).IsRequired();
            entity.HasOne(x => x.Group).WithMany().HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(x => x.Code).IsUnique();
            entity.HasIndex(x => x.GroupId);
            entity.Property(x => x.Id).HasColumnType("bigint unsigned");
            entity.Property(x => x.GroupId).HasColumnType("bigint unsigned");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("datetime(3)");
            entity.Property(x => x.LastOnlineAtUtc).HasColumnType("datetime(3)");
            entity.Property(x => x.UpdatedAtUtc).HasColumnType("datetime(3)");
            entity.Property(x => x.CreatedAtUtc).HasDefaultValueSql("CURRENT_TIMESTAMP(3)");
            entity.Property(x => x.UpdatedAtUtc).HasDefaultValueSql("CURRENT_TIMESTAMP(3)");
            entity.Property(x => x.Unit).HasDefaultValue("");
            entity.Property(x => x.IsEnabled).HasDefaultValue(true);
        });

        modelBuilder.Entity<Telemetry>(entity =>
        {
            entity.ToTable("telemetry");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.SampleId).HasMaxLength(64);
            entity.Property(x => x.Quality).HasConversion<string>(v => v.ToString().ToUpperInvariant(), v => Enum.Parse<Quality>(v, true)).HasMaxLength(16).IsRequired();
            entity.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.DeviceId, x.CollectedAtUtc });
            entity.HasIndex(x => new { x.DeviceId, x.SampleId }).IsUnique();
            entity.Property(x => x.Id).HasColumnType("bigint unsigned");
            entity.Property(x => x.DeviceId).HasColumnType("bigint unsigned");
            entity.Property(x => x.CollectedAtUtc).HasColumnType("datetime(3)");
            entity.Property(x => x.ReceivedAtUtc).HasColumnType("datetime(3)");
            entity.Property(x => x.Quality).HasDefaultValue(Quality.Good);
            entity.Property(x => x.ReceivedAtUtc).HasDefaultValueSql("CURRENT_TIMESTAMP(3)");

        });

        modelBuilder.Entity<Alarm>(entity =>
        {
            entity.ToTable("alarms");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.Message).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Level).HasConversion<string>(v => v.ToString().ToUpperInvariant(), v => Enum.Parse<AlarmLevel>(v, true)).HasMaxLength(16).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>(v => v.ToString().ToUpperInvariant(), v => Enum.Parse<AlarmStatus>(v, true)).HasMaxLength(16).IsRequired();
            entity.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.AcknowledgedByUser).WithMany().HasForeignKey(x => x.AcknowledgedByUserId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.ResolvedByUser).WithMany().HasForeignKey(x => x.ResolvedByUserId).OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(x => new { x.DeviceId, x.Status });
            entity.HasIndex(x => x.CreatedAtUtc);
            entity.HasIndex(x => x.AcknowledgedByUserId);
            entity.HasIndex(x => x.ResolvedByUserId);
            entity.Property(x => x.Id).HasColumnType("bigint unsigned");
            entity.Property(x => x.DeviceId).HasColumnType("bigint unsigned");
            entity.Property(x => x.AcknowledgedByUserId).HasColumnType("bigint unsigned");
            entity.Property(x => x.ResolvedByUserId).HasColumnType("bigint unsigned");
            entity.Property(x => x.CreatedAtUtc).HasColumnType("datetime(3)");
            entity.Property(x => x.AcknowledgedAtUtc).HasColumnType("datetime(3)");
            entity.Property(x => x.ResolvedAtUtc).HasColumnType("datetime(3)");
            entity.Property(x => x.Status).HasDefaultValue(AlarmStatus.Open);
            entity.Property(x => x.CreatedAtUtc).HasDefaultValueSql("CURRENT_TIMESTAMP(3)");


        });

        modelBuilder.Entity<Command>(entity =>
        {
            entity.ToTable("commands");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedOnAdd();
            entity.Property(x => x.Id).HasColumnType("bigint unsigned");
            entity.Property(x => x.DeviceId).HasColumnType("bigint unsigned");
            entity.Property(x => x.Type).HasMaxLength(50).IsRequired();
            entity.Property(x => x.ResultMessage).HasMaxLength(500);
            entity.Property(x => x.Payload).HasMaxLength(500);
            entity.Property(x => x.Status)
                .HasConversion<string>(x => x.ToString().ToUpperInvariant(), x => Enum.Parse<CommandStatus>(x, true))
                .HasMaxLength(16)
                .IsRequired()
                .HasDefaultValue(CommandStatus.Pending);
            entity.Property(x => x.CreatedAtUtc).HasColumnType("datetime(3)");
            entity.Property(x => x.SentAtUtc).HasColumnType("datetime(3)");
            entity.Property(x => x.CompletedAtUtc).HasColumnType("datetime(3)");
            entity.Property(x => x.CreatedAtUtc).HasDefaultValueSql("CURRENT_TIMESTAMP(3)");
            entity.HasOne(x => x.Device).WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.DeviceId, x.Status });
            entity.HasIndex(x => x.CreatedAtUtc);

        });
    }

}