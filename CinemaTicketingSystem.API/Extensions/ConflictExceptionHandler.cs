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
///     Two requests changed the same data at the same moment and the database let only one through. For the
///     loser that is a 409 (try again), not the generic 500 of <see cref="GlobalExceptionHandler" />.
///     Application services that can say something more specific catch these exceptions themselves.
/// </summary>
public sealed class ConflictExceptionHandler(ILogger<ConflictExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not (ConcurrencyConflictException or UniqueConstraintViolationException)) return false;

        logger.LogWarning("Concurrent change rejected: {Message}", exception.Message);

        ILocalizer localizer = httpContext.RequestServices.GetRequiredService<ILocalizer>();

        ProblemDetails problemDetails = new()
        {
            Status = StatusCodes.Status409Conflict,
            Title = localizer.L(ErrorCodes.ConcurrentChange)
        };

        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
        return true;
    }
}
