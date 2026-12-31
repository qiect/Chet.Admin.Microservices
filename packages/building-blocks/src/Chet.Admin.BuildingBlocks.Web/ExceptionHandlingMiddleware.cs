using Chet.Admin.BuildingBlocks.Application;
using Chet.Admin.BuildingBlocks.Web.Responses;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Chet.Admin.BuildingBlocks.Web;

/// <summary>
/// 将业务异常与未处理异常转换为统一 ApiResponse 错误响应。
/// </summary>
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
        ArgumentNullException.ThrowIfNull(context);

        try
        {
            await _next(context).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // 客户端主动取消
        }
        catch (ValidationException ex)
        {
            var errors = ex.Errors
                .GroupBy(error => error.PropertyName)
                .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).ToArray());
            var response = new ValidationErrorResponse
            {
                StatusCode = StatusCodes.Status400BadRequest,
                Success = false,
                Message = "Validation failed",
                Errors = errors,
            };
            await WriteAsync(context, StatusCodes.Status400BadRequest, response).ConfigureAwait(false);
        }
        catch (AppException ex)
        {
            _logger.LogWarning(ex, "Application exception {Code} returned {StatusCode}.", ex.Code, ex.StatusCode);
            await WriteAsync(context, ex.StatusCode, ApiResponse.Error(ex.Message, ex.StatusCode)).ConfigureAwait(false);
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Unauthorized access.");
            await WriteAsync(context, StatusCodes.Status401Unauthorized, ApiResponse.Error(ex.Message, StatusCodes.Status401Unauthorized)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception while processing {Method} {Path}.", context.Request.Method, context.Request.Path);
            await WriteAsync(context, StatusCodes.Status500InternalServerError, ApiResponse.Error("An unexpected error occurred", StatusCodes.Status500InternalServerError)).ConfigureAwait(false);
        }
    }

    private static Task WriteAsync(HttpContext context, int statusCode, ApiResponseBase response)
    {
        if (context.Response.HasStarted)
        {
            return Task.CompletedTask;
        }

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";
        return context.Response.WriteAsJsonAsync(response);
    }
}
