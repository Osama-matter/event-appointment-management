using ClinicBookingSystem.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Text.Json;

namespace ClinicBookingSystem.API.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception: {Message}", ex.Message);
            await HandleExceptionAsync(context, ex);
        }
    }

    private static Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var (statusCode, title, detail) = exception switch
        {
            NotFoundException => (HttpStatusCode.NotFound, "Resource Not Found", exception.Message),
            SchedulingConflictException => (HttpStatusCode.Conflict, "Scheduling Conflict", exception.Message),
            UnauthorizedException => (HttpStatusCode.Unauthorized, "Unauthorized", exception.Message),
            UnauthorizedActionException => (HttpStatusCode.Forbidden, "Forbidden", exception.Message),
            EventFullException => (HttpStatusCode.BadRequest, "Session Full", exception.Message),
            InvalidStatusTransitionException => (HttpStatusCode.BadRequest, "Invalid Status Transition", exception.Message),
            DomainException => (HttpStatusCode.BadRequest, "Business Rule Violation", exception.Message),
            DbUpdateException dbEx when dbEx.InnerException?.Message.Contains("IX_PatientAppointments_DoctorId_SlotDateTime") == true
                || dbEx.Message.Contains("IX_PatientAppointments_DoctorId_SlotDateTime")
                => (HttpStatusCode.Conflict, "Scheduling Conflict", "This time slot has just been booked by another user. Please choose a different slot."),
            _ => (HttpStatusCode.InternalServerError, "An unexpected error occurred.", exception.Message)
        };

        var problem = new ProblemDetails
        {
            Status = (int)statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };

        context.Response.ContentType = "application/problem+json";
        context.Response.StatusCode = (int)statusCode;

        return context.Response.WriteAsync(JsonSerializer.Serialize(problem));
    }
}
