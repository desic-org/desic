namespace Desic.Domain.Roles;

// predefined roles, which can't be changed or deleted by users
public static class SystemRoles
{
    // when adding a new item make sure to also add it to the All() method
    // all fields (Id, Name) should be unique (case-insensitive) across all records
    // do not change any values for an existing record once it has been added to a non-development database

    // has every permission by definition, so it has no RolePermission records (which would need updating whenever a permission is added)
    public static readonly SystemRole Administrator = new(Id: new("00000009-0000-0000-0000-000000000001"), Name: nameof(Administrator));

    public static IEnumerable<SystemRole> All()
    {
        yield return Administrator;
    }

    public static bool IsSystemRole(Guid id) => All().Any(x => x.Id == id);
}
