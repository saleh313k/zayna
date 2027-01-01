using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Zayna.API.Localization;
using Zayna.Core.Exceptions;

namespace ZAYNA.API.Middlewares
{
    public class GlobalExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionMiddleware> _logger;

        public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        private static bool IsConflict(Exception? ex)
        {
            for (; ex != null; ex = ex.InnerException)
                if (ex is SqlException { Number: 1205 or 2601 or 2627 }) return true;
            return false;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (AppException ex)
            {
                _logger.LogWarning("Application error {ErrorCode} for {Method} {Path}. TraceId: {TraceId}", ex.Code, context.Request.Method, context.Request.Path, context.TraceIdentifier);
                if (context.Response.HasStarted) throw;
                context.Response.Clear();
                context.Response.StatusCode = ex.StatusCode;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new { success = false, code = ex.Code, message = ApiMessages.Text(context.Request, ex.Code, ex.Message), traceId = context.TraceIdentifier });
            }
            catch (DbUpdateConcurrencyException)
            {
                _logger.LogWarning("Concurrent update rejected for {Method} {Path}. TraceId: {TraceId}", context.Request.Method, context.Request.Path, context.TraceIdentifier);
                if (context.Response.HasStarted) throw;
                context.Response.Clear();
                context.Response.StatusCode = StatusCodes.Status409Conflict;
                await context.Response.WriteAsJsonAsync(new { success = false, code = "CONCURRENT_UPDATE", message = ApiMessages.Text(context.Request, "CONCURRENT_UPDATE", "This record was just changed by someone else. Please refresh and try again."), traceId = context.TraceIdentifier });
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                // Two requests collided in the database (unique index or deadlock): a conflict, not a server fault.
                _logger.LogWarning("Database conflict for {Method} {Path}. TraceId: {TraceId}", context.Request.Method, context.Request.Path, context.TraceIdentifier);
                if (context.Response.HasStarted) throw;
                context.Response.Clear();
                context.Response.StatusCode = StatusCodes.Status409Conflict;
                await context.Response.WriteAsJsonAsync(new { success = false, code = "CONCURRENT_UPDATE", message = ApiMessages.Text(context.Request, "CONCURRENT_UPDATE", "This record was just changed by someone else. Please refresh and try again."), traceId = context.TraceIdentifier });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled exception for {Method} {Path}. TraceId: {TraceId}", context.Request.Method, context.Request.Path, context.TraceIdentifier);
                if (context.Response.HasStarted) throw;
                context.Response.Clear();
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsJsonAsync(new { success = false, code = "SERVER_ERROR", message = "An unexpected error occurred. Please try again later.", traceId = context.TraceIdentifier });
            }
        }
    }
}
