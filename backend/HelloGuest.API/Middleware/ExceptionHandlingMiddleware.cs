using System.Diagnostics;
using FluentValidation;
using HelloGuest.Application.Common.Abstractions;
using HelloGuest.Application.Common.Models;
using HelloGuest.Domain.Common;
using Serilog.Context;

namespace HelloGuest.API.Middleware;

public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ICurrentUser currentUser)
    {
        try
        {
            await _next(context);
        }
        catch (ValidationException vex)
        {
            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
            var errors = vex.Errors
                .GroupBy(e => e.PropertyName)
                .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

            using (LogContext.PushProperty("RestaurantId", currentUser.RestaurantId))
            using (LogContext.PushProperty("UserId", currentUser.UserId))
            using (LogContext.PushProperty("RequestPath", context.Request.Path.Value))
            {
                _logger.LogWarning(
                    "Event {EventName} on {RequestPath} returned {StatusCode} (TraceId: {TraceId})",
                    "Validation.Failed", context.Request.Path.Value, StatusCodes.Status400BadRequest, traceId);
            }

            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(new ApiErrorResponse(
                "VALIDATION_ERROR",
                "One or more validation errors occurred.",
                traceId,
                errors));
        }
        catch (DomainException dex)
        {
            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
            using (LogContext.PushProperty("RestaurantId", currentUser.RestaurantId))
            using (LogContext.PushProperty("UserId", currentUser.UserId))
            using (LogContext.PushProperty("RequestPath", context.Request.Path.Value))
            {
                _logger.LogWarning(
                    "Event {EventName} ({ErrorCode}) on {RequestPath} returned {StatusCode} (TraceId: {TraceId}): {ErrorMessage}",
                    "Domain.Rejected", dex.Code, context.Request.Path.Value, dex.StatusCode, traceId, dex.Message);
            }

            context.Response.StatusCode = dex.StatusCode;
            await context.Response.WriteAsJsonAsync(new ApiErrorResponse(
                dex.Code,
                dex.Message,
                traceId,
                dex.Details));
        }
        catch (Exception ex)
        {
            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
            using (LogContext.PushProperty("RestaurantId", currentUser.RestaurantId))
            using (LogContext.PushProperty("UserId", currentUser.UserId))
            using (LogContext.PushProperty("RequestPath", context.Request.Path.Value))
            {
                _logger.LogError(
                    ex,
                    "Event {EventName} on {RequestPath} returned {StatusCode} (TraceId: {TraceId})",
                    "System.UnhandledException", context.Request.Path.Value, StatusCodes.Status500InternalServerError, traceId);
            }

            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            await context.Response.WriteAsJsonAsync(new ApiErrorResponse(
                "INTERNAL_SERVER_ERROR",
                "An unexpected error occurred.",
                traceId));
        }
    }
}
