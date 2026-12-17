#region

using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.SharedKernel;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

#endregion

namespace CinemaTicketingSystem.Presentation.API.Extensions;

/// <summary>
///     A request the framework could not read (malformed JSON, a value that is not a GUID, ...) is the caller's
///     mistake: it is answered with 400, not with the generic 500 of <see cref="GlobalExceptionHandler" />.
/// </summary>
public sealed class BadRequestExceptionHandler(ILogger<BadRequestExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not BadHttpRequestException badRequest) return false;

        logger.LogWarning("Bad request: {Message}", badRequest.Message);

        ILocalizer localizer = httpContext.RequestServices.GetRequiredService<ILocalizer>();

        ProblemDetails problemDetails = new()
        {
            Status = badRequest.StatusCode,
            Title = localizer.L(ErrorCodes.BadRequestTitle),
            Detail = badRequest.InnerException?.Message ?? badRequest.Message
        };

        httpContext.Response.StatusCode = badRequest.StatusCode;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
        return true;
    }
}
