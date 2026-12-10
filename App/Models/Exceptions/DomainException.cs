namespace PharmaWms.Application.Common.Exceptions;

public class DomainException : Exception
{
    public string Code { get; }

    public DomainException(string message, string code = "DOMAIN_ERROR") : base(message)
    {
        Code = code;
    }
}

public class UnauthorizedDomainException : DomainException
{
    public UnauthorizedDomainException(string message = "Authentication or e-signature verification failed.")
        : base(message, "UNAUTHORIZED")
    {
    }
}

public class ForbiddenDomainException : DomainException
{
    public ForbiddenDomainException(string message = "You do not have permission to perform this action.")
        : base(message, "FORBIDDEN")
    {
    }
}

public class NotFoundDomainException : DomainException
{
    public NotFoundDomainException(string entityName, object key)
        : base($"{entityName} ({key}) was not found.", "NOT_FOUND")
    {
    }
}
