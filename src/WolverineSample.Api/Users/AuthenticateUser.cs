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

/// <summary>Stands in for a real identity provider. Hard-coded users, fake tokens.</summary>
public class FakeAuthenticator
{
    private static readonly Dictionary<string, string> Users = new(StringComparer.OrdinalIgnoreCase)
    {
        ["alice"] = "password1",
        ["bob"] = "password2"
    };

    public AuthenticationResult Authenticate(string userName, string password) =>
        Users.TryGetValue(userName, out var expected) && expected == password
            ? new AuthenticationResult(userName, $"fake-token-{Guid.NewGuid():N}")
            : throw new InvalidCredentialsException(userName);
}

public static class AuthenticateUserHandler
{
    // Throws InvalidCredentialsException on bad credentials, so the audit entry records a failure.
    public static AuthenticationResult Handle(AuthenticateUser command, FakeAuthenticator authenticator) =>
        authenticator.Authenticate(command.UserName, command.Password);
}
