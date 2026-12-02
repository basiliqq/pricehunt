using Microsoft.AspNetCore.SignalR;
using PriceHunt.Application.Common;

namespace PriceHunt.Api.Hubs;

/// <summary>
/// The SignalR counterpart of the REST exception handler: turns a validation failure into an error the client can read.
/// </summary>
internal sealed class ValidationHubFilter : IHubFilter
{
    public async ValueTask<object?> InvokeMethodAsync(
        HubInvocationContext invocationContext,
        Func<HubInvocationContext, ValueTask<object?>> next)
    {
        try
        {
            return await next(invocationContext);
        }
        catch (ValidationException exception)
        {
            // HubException is the one exception type whose message SignalR passes on to the caller;
            // everything else is reported as a generic server error.
            throw new HubException(exception.Message, exception);
        }
    }
}
