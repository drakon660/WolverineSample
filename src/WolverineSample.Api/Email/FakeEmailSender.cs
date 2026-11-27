using System.Collections.Concurrent;

namespace WolverineSample.Api.Email;

public record SentEmail(string To, string Subject, string Body, DateTimeOffset SentAt);

public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken);
}

public class EmailDeliveryException(string message) : Exception(message);

/// <summary>
/// Stands in for an SMTP/API email client. Keeps sent mail in memory and can be told to fail
/// the next N sends, to show Wolverine retrying a message that the outbox already committed.
/// </summary>
public class FakeEmailSender(ILogger<FakeEmailSender> logger) : IEmailSender
{
    // Mail to this recipient always fails: retries run out and the order becomes ConfirmationFailed.
    public const string AlwaysFailsRecipient = "fail@example.com";

    private readonly ConcurrentQueue<SentEmail> _sent = new();
    private int _failuresRemaining;

    public IReadOnlyCollection<SentEmail> Sent => _sent.ToArray();

    public void FailNextSends(int count)
    {
        Interlocked.Exchange(ref _failuresRemaining, count);
    }

    public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken)
    {
        if (to == AlwaysFailsRecipient)
        {
            logger.LogWarning("Fake email server rejected mail to {To}", to);
            throw new EmailDeliveryException($"Fake email server always rejects mail to {to}.");
        }

        if (Interlocked.Decrement(ref _failuresRemaining) >= 0)
        {
            logger.LogWarning("Fake email server rejected mail to {To}", to);
            throw new EmailDeliveryException($"Fake email server rejected mail to {to}.");
        }

        Interlocked.Exchange(ref _failuresRemaining, 0);
        _sent.Enqueue(new SentEmail(to, subject, body, DateTimeOffset.UtcNow));
        logger.LogInformation("Sent email to {To}: {Subject}", to, subject);
        return Task.CompletedTask;
    }
}
