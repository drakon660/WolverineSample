using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WolverineSample.Api.Users.Registration;

namespace WolverineSample.Api.Users;

// A user that an admin approved. Only these (plus the built-in fake users) can authenticate.
public class RegisteredUser
{
    public Guid Id { get; init; }
    public required string UserName { get; init; }
    public required string PasswordHash { get; init; }
    public DateTimeOffset ApprovedAt { get; init; }
}

public class UsersDbContext(DbContextOptions<UsersDbContext> options) : DbContext(options)
{
    public DbSet<RegisteredUser> Users => Set<RegisteredUser>();

    // Wolverine persists the UserRegistration saga through this mapping.
    public DbSet<UserRegistration> Registrations => Set<UserRegistration>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("users");

        modelBuilder.Entity<RegisteredUser>(user =>
        {
            user.HasKey(x => x.Id);
            user.Property(x => x.UserName).HasMaxLength(100);
            user.HasIndex(x => x.UserName).IsUnique();
        });

        modelBuilder.Entity<UserRegistration>(registration =>
        {
            registration.HasKey(x => x.Id);
            registration.Property(x => x.UserName).HasMaxLength(100);
        });
    }
}

// Never store plain-text passwords, even in a sample.
public static class Passwords
{
    private static readonly PasswordHasher<RegisteredUser> Hasher = new();

    public static string Hash(string password)
    {
        return Hasher.HashPassword(null!, password);
    }

    public static bool Verify(string hash, string password)
    {
        return Hasher.VerifyHashedPassword(null!, hash, password) != PasswordVerificationResult.Failed;
    }
}
