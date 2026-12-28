namespace Desic.Application.Common;

public class ConflictError(ConflictReason reason, string message) : Error(message)
{
    public ConflictReason Reason { get; } = reason;
}
