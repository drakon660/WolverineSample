using Microsoft.EntityFrameworkCore;
using WolverineSample.Api.Audit;

namespace WolverineSample.Api.Users;

// Messages in this namespace are wrapped by AuditMiddleware (see Program.cs).
public record AuthenticateUser(string UserName, string Password) : IAuditable
{
    // Only the user name goes into the audit log, never the password.
    public string AuditSubject => UserName;
}

public record AuthenticationResult(string UserName, string Token);

public class InvalidCredentialsException(string userName) : Exception($"Invalid credentials for '{userName}'.");

/// <summary>Stands in for a real identity provider: two built-in users plus admin-approved ones, fake tokens.</summary>
public class FakeAuthenticator
{
    private static readonly Dictionary<string, string> BuiltInUsers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["alice"] = "password1",
        ["bob"] = "password2"
    };

    public async Task<AuthenticationResult> AuthenticateAsync(string userName, string password, UsersDbContext db, CancellationToken cancellationToken)
    {
        var valid = BuiltInUsers.TryGetValue(userName, out var expected)
            ? expected == password
            : await db.Users.FirstOrDefaultAsync(x => x.UserName == userName, cancellationToken) is { } user
              && Passwords.Verify(user.PasswordHash, password);

        // A registration still waiting for approval has no RegisteredUser row, so it lands here too.
        return valid
            ? new AuthenticationResult(userName, $"fake-token-{Guid.NewGuid():N}")
            : throw new InvalidCredentialsException(userName);
    }
}

public static class AuthenticateUserHandler
{
    // Throws InvalidCredentialsException on bad credentials, so the audit entry records a failure.
    public static Task<AuthenticationResult> Handle(
        AuthenticateUser command, FakeAuthenticator authenticator, UsersDbContext db, CancellationToken cancellationToken)
    {
        return authenticator.AuthenticateAsync(command.UserName, command.Password, db, cancellationToken);
    }
}
