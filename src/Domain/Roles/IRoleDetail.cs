namespace Desic.Domain.Roles;

// a record that belongs to a role and is covered by the role's version, so it must only be saved together with a change to the role
// (AuditingInterceptor refuses to save it otherwise)
public interface IRoleDetail
{
    Guid RoleId { get; }
}
