namespace PriceHunt.Application.Common;

/// <summary>
/// The request is well formed but breaks a rule. Errors are kept per field so that each transport can report them
/// its own way: REST as a 400 validation problem, SignalR as a hub error.
/// </summary>
public sealed class ValidationException : Exception
{
    public ValidationException(IReadOnlyDictionary<string, string[]> errors)
        : base(Describe(errors))
    {
        Errors = errors;
    }

    /// <summary>Messages keyed by the field name as the client knows it (camelCase).</summary>
    public IReadOnlyDictionary<string, string[]> Errors { get; }

    private static string Describe(IReadOnlyDictionary<string, string[]> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return string.Join(' ', errors.Values.SelectMany(messages => messages));
    }
}
