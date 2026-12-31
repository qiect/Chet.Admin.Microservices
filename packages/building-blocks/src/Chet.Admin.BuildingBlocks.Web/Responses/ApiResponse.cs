using Chet.Admin.BuildingBlocks.Application.Common;

namespace Chet.Admin.BuildingBlocks.Web.Responses;

/// <summary>
/// 统一 API 响应包装基类：{ statusCode, success, message, timestamp, data }。
/// </summary>
public abstract class ApiResponseBase
{
    public int StatusCode { get; set; }

    public bool Success { get; set; }

    public string? Message { get; set; }

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class ApiResponse : ApiResponseBase
{
    public object? Data { get; set; }

    public static ApiResponse Ok(object? data = null, string? message = null, int statusCode = 200) => new()
    {
        StatusCode = statusCode,
        Success = true,
        Data = data,
        Message = message,
    };

    public static ApiResponse Error(string? message = null, int statusCode = 500) => new()
    {
        StatusCode = statusCode,
        Success = false,
        Data = null,
        Message = message,
    };

    public static ApiResponse NoContent(string? message = null, int statusCode = 204) => new()
    {
        StatusCode = statusCode,
        Success = true,
        Data = null,
        Message = message,
    };
}

public class ApiResponse<T> : ApiResponseBase
{
    public T? Data { get; set; }

    public static ApiResponse<T> Ok(T? data = default, string? message = null, int statusCode = 200) => new()
    {
        StatusCode = statusCode,
        Success = true,
        Data = data,
        Message = message,
    };

    public static ApiResponse<T> Error(string? message = null, int statusCode = 500) => new()
    {
        StatusCode = statusCode,
        Success = false,
        Data = default,
        Message = message,
    };
}

public class PaginatedResponse<T> : ApiResponse<PagedResult<T>>
{
    public static PaginatedResponse<T> Ok(
        List<T>? items,
        int totalCount,
        int pageNumber,
        int pageSize,
        string? message = null,
        int statusCode = 200) => new()
    {
        StatusCode = statusCode,
        Success = true,
        Message = message,
        Data = new PagedResult<T>(items ?? [], pageNumber, pageSize, totalCount),
    };
}

public class ValidationErrorResponse : ApiResponseBase
{
    public Dictionary<string, string[]>? Errors { get; set; }
}
