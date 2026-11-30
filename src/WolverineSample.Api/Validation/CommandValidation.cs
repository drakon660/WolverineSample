namespace WolverineSample.Api.Validation;

// A command that hands the data to validate to ValidationMiddleware as key/value pairs.
public interface IValidatable
{
    IReadOnlyDictionary<string, string?> GetValidationData();
}

// Thrown by ValidationMiddleware; the handler never runs. Errors are keyed like the validation data,
// in the shape Results.ValidationProblem expects.
public class CommandValidationException(Dictionary<string, string[]> errors)
    : Exception("Command validation failed.")
{
    public Dictionary<string, string[]> Errors { get; } = errors;
}

// Rules for specific keys. A key the command does not provide is not checked.
public static class CommandValidator
{
    private static readonly Dictionary<string, Func<string?, string?>> Rules = new()
    {
        ["UserName"] = value => string.IsNullOrWhiteSpace(value)
            ? "User name is required."
            : value.Length > 50 ? "User name must be 50 characters or fewer." : null,
        ["Password"] = value => value is null || value.Length < 6
            ? "Password must be at least 6 characters."
            : null
    };

    public static Dictionary<string, string[]> Validate(IReadOnlyDictionary<string, string?> data)
    {
        var errors = new Dictionary<string, string[]>();

        foreach (var (key, value) in data)
        {
            if (Rules.TryGetValue(key, out var rule) && rule(value) is { } error)
            {
                errors[key] = [error];
            }
        }

        return errors;
    }
}
