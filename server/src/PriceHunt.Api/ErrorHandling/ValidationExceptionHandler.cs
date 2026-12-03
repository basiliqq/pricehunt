using Microsoft.AspNetCore.Diagnostics;
using PriceHunt.Application.Common;

namespace PriceHunt.Api.ErrorHandling;

/// <summary>
/// Answers a <see cref="ValidationException"/> with RFC 9457 problem details: a 400 that lists the errors by field.
/// Anything else is left to the default handler, which answers with a 500 that reveals nothing.
/// </summary>
/// <remarks>
/// A query parameter that cannot even be bound, such as "page=abc", never gets this far: the framework answers
/// that one itself before the action runs, in the same shape.
/// </remarks>
internal sealed class ValidationExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not ValidationException validation)
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new HttpValidationProblemDetails(validation.Errors.ToDictionary())
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "One or more validation errors occurred.",
            },
            Exception = exception,
        });
    }
}
