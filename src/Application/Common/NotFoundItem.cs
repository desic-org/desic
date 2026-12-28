namespace Desic.Application.Common;

// what wasn't found, because a request can have more than one id; the Api gives each one its own problem type (ProblemTypes)
public enum NotFoundItem
{
    EntityType,
    Label,
    Permission,
    Person,
    Process,
    Role,
    User,
}
