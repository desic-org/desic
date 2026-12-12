namespace Desic.Domain.People;

// a record that belongs to a person and is covered by the person's version, so it must only be saved together with a change to the person
// (AuditingInterceptor refuses to save it otherwise)
public interface IPersonDetail
{
    Guid PersonId { get; }
}
