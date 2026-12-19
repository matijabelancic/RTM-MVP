using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Rtm.Api.Observability;
using Rtm.Domain.Common;

namespace Rtm.Api.Hosting;

/// <summary>Maps exceptions to RFC 9457 problem details. Every response carries the trace id.</summary>
public sealed class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    private static readonly IReadOnlyList<string> None = [];

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title, errors) = exception switch
        {
            DomainException d => (StatusCodes.Status422UnprocessableEntity, d.Message, d.Details),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict,
                "The item was changed by someone else. Reload it and apply your change again.", None),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg } =>
                (StatusCodes.Status409Conflict, $"An item with the same code already exists ({pg.ConstraintName}).", None),
            KeyNotFoundException k => (StatusCodes.Status404NotFound, k.Message, None),
            BadHttpRequestException b => (b.StatusCode, b.Message, None),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred.", None),
        };

        if (status == StatusCodes.Status409Conflict)
        {
            RtmTelemetry.DesignConflicts.Add(1, new KeyValuePair<string, object?>("path", httpContext.Request.Path.Value));
            Log.ConcurrencyConflict(logger, httpContext.Request.Path.Value ?? string.Empty, httpContext.User.Identity?.Name ?? "anonymous");
        }
        else if (status >= 500)
        {
            Log.Unhandled(logger, exception, httpContext.Request.Path.Value ?? string.Empty);
        }

        httpContext.Response.StatusCode = status;
        var problem = new ProblemDetails { Status = status, Title = title, Instance = httpContext.Request.Path };
        problem.Extensions["traceId"] = Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier;
        if (errors.Count > 0)
        {
            problem.Extensions["errors"] = errors;
        }

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception,
        });
    }
}
