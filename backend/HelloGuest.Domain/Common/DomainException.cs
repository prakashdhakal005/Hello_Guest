namespace HelloGuest.Domain.Common;

public class DomainException : Exception
{
    public string Code { get; }
    public int StatusCode { get; }
    public object? Details { get; }

    public DomainException(string code, string message, int statusCode = 400, object? details = null)
        : base(message)
    {
        Code = code;
        StatusCode = statusCode;
        Details = details;
    }
}

public sealed class NotFoundException(string code, string message)
    : DomainException(code, message, 404);

public sealed class ConflictException(string code, string message, object? details = null)
    : DomainException(code, message, 409, details);

public sealed class ForbiddenException(string code, string message)
    : DomainException(code, message, 403);

public sealed class UnauthorizedException(string code, string message)
    : DomainException(code, message, 401);

public sealed class TenantAccessDeniedException(string message = "Tenant access violation.")
    : DomainException("TENANT_ACCESS_DENIED", message, 403);
