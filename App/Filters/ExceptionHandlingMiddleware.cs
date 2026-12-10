using Microsoft.AspNetCore.Mvc;
using PharmaWms.Application.Common.Exceptions;

namespace PharmaWms.Api.Middleware;

public sealed class ExceptionHandlingMiddleware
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
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception ex)
    {
        var (statusCode, title, code) = ex switch
        {
            UnauthorizedDomainException u => (StatusCodes.Status401Unauthorized, u.Message, u.Code),
            ForbiddenDomainException f => (StatusCodes.Status403Forbidden, f.Message, f.Code),
            NotFoundDomainException n => (StatusCodes.Status404NotFound, n.Message, n.Code),
            DomainException d => (StatusCodes.Status400BadRequest, d.Message, d.Code),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected internal error occurred.", "INTERNAL_ERROR")
        };

        if (statusCode >= 500)
            _logger.LogError(ex, "Unhandled exception for {Method} {Path}", context.Request.Method, context.Request.Path);
        else
            _logger.LogWarning("Domain exception ({Code}): {Message}", code, ex.Message);

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Extensions = { ["code"] = code }
        };

        await context.Response.WriteAsync(System.Text.Json.JsonSerializer.Serialize(problem));
    }
}
