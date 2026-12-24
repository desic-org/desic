using System.Collections.Frozen;

namespace Desic.Domain.Authorization;

// what users can be allowed to do: granted through roles (RolePermission) or directly (UserPermission)
// do not rename or reuse a value once it has been used in a non-development database, since the values are stored there
// when adding a new item also add it to Descriptions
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
        public const string Manage = "roles.manage"; // create, rename and delete roles, and change their permissions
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

    // what each permission allows, for the people who give it; compared exactly (case-sensitive)
    public static readonly FrozenDictionary<string, string> Descriptions = new Dictionary<string, string>
    {
        [Countries.Read] = "See the list of countries",
        [EntityTypes.Read] = "See the list of entity types",
        [People.Create] = "Add people",
        [People.Delete] = "Delete people who have no user",
        [People.Read] = "See people: their names, locale and time zone",
        [People.ReadContactDetails] = "See the email addresses and phone numbers of people; also needed to change them",
        [People.ReadDeleted] = "See deleted people, in addition to people.read",
        [People.Update] = "Change people and their contact details",
        [Roles.Manage] = "Add, rename and delete roles, and change their permissions",
        [Roles.Read] = "See roles and their permissions; also needed to choose one for a user",
        [Roles.ReadDeleted] = "See deleted roles, in addition to roles.read",
        [Users.Create] = "Add users",
        [Users.Delete] = "Delete users, together with their person",
        [Users.Disable] = "Disable users, and enable them again with the access that they had",
        [Users.ManageAccess] = "See and change the roles and permissions of users. To add one on this site, roles.read is needed too",
        [Users.Read] = "See users",
        [Users.ReadDeleted] = "See deleted users, in addition to users.read",
        [Users.Update] = "Change the username of users",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static readonly FrozenSet<string> All = Descriptions.Keys.ToFrozenSet(StringComparer.Ordinal);
}
