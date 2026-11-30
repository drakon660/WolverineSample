using Wolverine;

namespace WolverineSample.Api.Validation;

// Runs before the handler of every message that implements IValidatable (see Program.cs).
// Registered after AuditMiddleware, so the generated code is, in effect:
//
//   var audit = AuditMiddleware.Before(envelope);
//   try
//   {
//       ValidationMiddleware.Before(envelope);  // throws -> handler and AfterCommit are skipped
//       handler(...);
//       AuditMiddleware.AfterCommit(audit);     // IsSuccess = true
//   }
//   finally
//   {
//       await AuditMiddleware.Finally(audit);   // saved with IsSuccess = false when validation failed
//   }
//
// It throws instead of returning HandlerContinuation.Stop: with Stop, InvokeAsync callers
// would get no result and no reason. The exception carries the errors back to the endpoint.
public static class ValidationMiddleware
{
    // Takes the Envelope, not IValidatable: Wolverine binds the message parameter by its exact type,
    // so an interface parameter cannot be resolved ("unable to resolve a variable of type IValidatable").
    public static void Before(Envelope envelope)
    {
        if (envelope.Message is not IValidatable command)
        {
            return;
        }

        var errors = CommandValidator.Validate(command.GetValidationData());
        if (errors.Count > 0)
        {
            throw new CommandValidationException(errors);
        }
    }
}
