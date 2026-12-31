namespace Chet.Admin.BuildingBlocks.Application;

/// <summary>
/// 应用层业务异常基类，统一由 Web 异常处理中间件转换为 API 错误响应。
/// </summary>
public abstract class AppException : Exception
{
    protected AppException(string message, int statusCode, string code, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        Code = code;
    }

    public int StatusCode { get; }

    public string Code { get; }
}

public sealed class NotFoundException : AppException
{
    public NotFoundException(string message)
        : base(message, 404, "not_found")
    {
    }

    public NotFoundException(string entityName, int id)
        : base($"{entityName} with ID {id} not found.", 404, "not_found")
    {
    }

    public NotFoundException(string message, Exception innerException)
        : base(message, 404, "not_found", innerException)
    {
    }
}

public sealed class BadRequestException : AppException
{
    public BadRequestException(string message)
        : base(message, 400, "bad_request")
    {
    }

    public BadRequestException(string message, Exception innerException)
        : base(message, 400, "bad_request", innerException)
    {
    }
}

public sealed class ConflictException : AppException
{
    public ConflictException(string message)
        : base(message, 409, "conflict")
    {
    }

    public ConflictException(string message, Exception innerException)
        : base(message, 409, "conflict", innerException)
    {
    }
}

public sealed class UnauthorizedException : AppException
{
    public UnauthorizedException(string message)
        : base(message, 401, "unauthorized")
    {
    }

    public UnauthorizedException(string message, Exception innerException)
        : base(message, 401, "unauthorized", innerException)
    {
    }
}

public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string message)
        : base(message, 403, "forbidden")
    {
    }

    public ForbiddenException(string message, Exception innerException)
        : base(message, 403, "forbidden", innerException)
    {
    }
}

public sealed class ServiceUnavailableException : AppException
{
    public ServiceUnavailableException(string message)
        : base(message, 503, "service_unavailable")
    {
    }

    public ServiceUnavailableException(string message, Exception innerException)
        : base(message, 503, "service_unavailable", innerException)
    {
    }
}

public sealed class BusinessRuleException : AppException
{
    public BusinessRuleException(string message)
        : base(message, 400, "bad_request")
    {
    }

    public BusinessRuleException(string message, Exception innerException)
        : base(message, 400, "bad_request", innerException)
    {
    }
}
