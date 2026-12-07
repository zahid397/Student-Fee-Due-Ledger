namespace StudentFeeLedger.Api.Domain;

public abstract class DomainException : Exception
{
    public int StatusCode { get; }
    public string ErrorCode { get; }

    protected DomainException(int statusCode, string errorCode, string message)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
    }
}

public sealed class DomainNotFoundException : DomainException
{
    public DomainNotFoundException(string message)
        : base(StatusCodes.Status404NotFound, "NOT_FOUND", message) { }
}

public sealed class DomainValidationException : DomainException
{
    public DomainValidationException(string message)
        : base(StatusCodes.Status422UnprocessableEntity, "VALIDATION_ERROR", message) { }
}

public sealed class DomainConflictException : DomainException
{
    public DomainConflictException(string message)
        : base(StatusCodes.Status409Conflict, "CONFLICT", message) { }
}
