namespace Desic.Application.Common;

public class NotFoundError(NotFoundItem item, string message) : Error(message)
{
    public NotFoundItem Item { get; } = item;
}
