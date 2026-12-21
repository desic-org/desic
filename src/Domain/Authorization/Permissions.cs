using System.Collections.Frozen;

namespace Desic.Domain.Authorization;

// what users can be allowed to do: granted through roles (RolePermission) or directly (UserPermission)
// do not rename or reuse a value once it has been used in a non-development database, since the values are stored there
// when adding a new item also add it to All
public static class Permissions
{
    public const int MaxLength = 100;

    public static class Countries
    {
        public const string Read = "countries.read";
    }

    public static class EntityTypes
    {
        public const string Read = "entity-types.read";
    }

    public static class People
    {
        public const string Create = "people.create";
        public const string Delete = "people.delete";
        public const string Read = "people.read"; // names, locale and time zone
        public const string ReadContactDetails = "people.read-contact-details"; // email addresses and phone numbers; also needed to change them
        public const string ReadDeleted = "people.read-deleted"; // deleted people, in addition to Read; Read and ReadContactDetails decide what is shown of them, as for people who aren't deleted
        public const string Update = "people.update"; // change a person and its contact details
    }

    public static class Roles
    {
        public const string Manage = "roles.manage"; // create and delete roles, and change their permissions
        public const string Read = "roles.read";
        public const string ReadDeleted = "roles.read-deleted"; // deleted roles, in addition to Read
    }

    public static class Users
    {
        public const string Create = "users.create";
        public const string Delete = "users.delete";
        public const string Disable = "users.disable"; // disable users and enable them again
        public const string ManageAccess = "users.manage-access"; // give and remove roles and direct permissions
        public const string Read = "users.read";
        public const string ReadDeleted = "users.read-deleted"; // deleted users, in addition to Read
        public const string Update = "users.update";
    }

    // compared exactly (case-sensitive)
    public static readonly FrozenSet<string> All = FrozenSet.Create(StringComparer.Ordinal,
        Countries.Read,
        EntityTypes.Read,
        People.Create,
        People.Delete,
        People.Read,
        People.ReadContactDetails,
        People.ReadDeleted,
        People.Update,
        Roles.Manage,
        Roles.Read,
        Roles.ReadDeleted,
        Users.Create,
        Users.Delete,
        Users.Disable,
        Users.ManageAccess,
        Users.Read,
        Users.ReadDeleted,
        Users.Update);
}
