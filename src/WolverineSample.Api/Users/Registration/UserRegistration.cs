using Wolverine;
using WolverineSample.Api.Audit;
using WolverineSample.Api.Validation;

namespace WolverineSample.Api.Users.Registration;

// Saga identity: Wolverine matches the "UserRegistrationId" property of each message to UserRegistration.Id.
public record RegisterUser(Guid UserRegistrationId, string UserName, string Password) : IAuditable, IValidatable
{
    // Audit log gets the user name, never the password.
    public string AuditSubject => UserName;

    // Checked by ValidationMiddleware before the saga starts. Kept in memory only, never stored.
    public IReadOnlyDictionary<string, string?> GetValidationData()
    {
        return new Dictionary<string, string?>
        {
            ["UserName"] = UserName,
            ["Password"] = Password
        };
    }
}

public record ApproveRegistration(Guid UserRegistrationId);
public record RejectRegistration(Guid UserRegistrationId);

// Reply to the admin endpoints (InvokeAsync<RegistrationDecision>).
public record RegistrationDecision(Guid UserRegistrationId, bool Found, string? UserName = null);

// Long-running workflow for one registration, stored in users.Registrations by EF Core:
//
//   RegisterUser ──► Start ──► (saga row exists, user cannot authenticate yet)
//                                 │
//            ┌────────────────────┴────────────────────┐
//   ApproveRegistration                         RejectRegistration
//   add RegisteredUser + delete saga            delete saga
//   (one transaction)
//
// Wolverine loads the saga by id before each Handle, and saves or deletes it afterwards
// in the same EF Core transaction as anything else the handler changed.
public class UserRegistration : Saga
{
    public Guid Id { get; set; }
    public string UserName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public DateTimeOffset RequestedAt { get; set; }

    // Called when no saga with this id exists yet. The returned instance is inserted.
    public static UserRegistration Start(RegisterUser command, ILogger<UserRegistration> logger)
    {
        logger.LogInformation("Registration {Id} for {UserName} waits for admin approval", command.UserRegistrationId, command.UserName);

        return new UserRegistration
        {
            Id = command.UserRegistrationId,
            UserName = command.UserName,
            PasswordHash = Passwords.Hash(command.Password),
            RequestedAt = DateTimeOffset.UtcNow
        };
    }

    public RegistrationDecision Handle(ApproveRegistration command, UsersDbContext db)
    {
        db.Users.Add(new RegisteredUser
        {
            Id = Guid.NewGuid(),
            UserName = UserName,
            PasswordHash = PasswordHash,
            ApprovedAt = DateTimeOffset.UtcNow
        });

        // Workflow done: Wolverine deletes the saga row in the same transaction as the insert above.
        MarkCompleted();
        return new RegistrationDecision(Id, Found: true, UserName);
    }

    public RegistrationDecision Handle(RejectRegistration command)
    {
        MarkCompleted();
        return new RegistrationDecision(Id, Found: true, UserName);
    }

    // Without NotFound methods Wolverine throws when the saga does not exist (unknown or already decided).
    public static RegistrationDecision NotFound(ApproveRegistration command)
    {
        return new RegistrationDecision(command.UserRegistrationId, Found: false);
    }

    public static RegistrationDecision NotFound(RejectRegistration command)
    {
        return new RegistrationDecision(command.UserRegistrationId, Found: false);
    }
}
