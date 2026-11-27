namespace SprintForge.Application.Common.Exceptions;

public abstract class AppException : Exception
{
    public int StatusCode { get; }
    public string Title { get; }

    protected AppException(int statusCode, string title, string message) : base(message)
    {
        StatusCode = statusCode;
        Title = title;
    }
}

public class NotFoundException : AppException
{
    public NotFoundException(string message) : base(404, "Resource Not Found", message) { }
}

public class ForbiddenException : AppException
{
    public ForbiddenException(string message = "You do not have permission to perform this action.")
        : base(403, "Forbidden", message) { }
}

public class UnauthorizedException : AppException
{
    public UnauthorizedException(string message = "Authentication failed.")
        : base(401, "Unauthorized", message) { }
}

public class ConflictException : AppException
{
    public ConflictException(string message) : base(409, "Conflict", message) { }
}

public class ValidationAppException : AppException
{
    public IDictionary<string, string[]> Errors { get; }

    public ValidationAppException(IDictionary<string, string[]> errors)
        : base(400, "Validation Failed", "One or more validation errors occurred.")
    {
        Errors = errors;
    }

    public ValidationAppException(string field, string message)
        : this(new Dictionary<string, string[]> { { field, new[] { message } } })
    { }
}
