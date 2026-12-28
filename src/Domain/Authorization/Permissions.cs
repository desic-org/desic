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

    public static class Labels
    {
        public const string Read = "labels.read";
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

    public static class Processes
    {
        public const string Read = "processes.read"; // also the message of one that failed
    }

    public static class Roles
    {
        public const string Manage = "roles.manage"; // create, rename and delete roles, and change their permissions
        public const string Read = "roles.read";
        public const string ReadDeleted = "roles.read-deleted"; // deleted roles, in addition to Read
    }

    public static class System
    {
        public const string ManageMode = "system.manage-mode"; // make the system read-only, take it down, and make it work normally again
    }

    public static class Users
    {
        public const string Create = "users.create";
        public const string Delete = "users.delete";
        public const string Disable = "users.disable"; // disable users and enable them again
        public const string ManageAccess = "users.manage-access"; // give and remove roles and direct permissions; seeing them needs ReadAccess
        public const string Read = "users.read";
        public const string ReadAccess = "users.read-access"; // the roles and permissions of a user, and who has a role
        public const string ReadDeleted = "users.read-deleted"; // deleted users, in addition to Read
        public const string Update = "users.update";
    }

    // what each permission allows, for the people who give it; compared exactly (case-sensitive)
    public static readonly FrozenDictionary<string, string> Descriptions = new Dictionary<string, string>
    {
        [Countries.Read] = "See the list of countries",
        [EntityTypes.Read] = "See entity types",
        [Labels.Read] = "See labels: names that can be shown as who did something when it wasn't a user, such as System",
        [People.Create] = "Add people",
        [People.Delete] = "Delete people who have no user",
        [People.Read] = "See people: their names, locale and time zone",
        [People.ReadContactDetails] = "See the email addresses and phone numbers of people; also needed to change them",
        [People.ReadDeleted] = "See deleted people, in addition to people.read",
        [People.Update] = "Change people and their contact details",
        [Processes.Read] = "See processes, such as filling the database, and the technical error of one that failed. That can contain names of tables, servers or files, a username or login, or a value that was being saved",
        [Roles.Manage] = "Add, rename and delete roles, and change their permissions. Everyone who has a role can see its name, so that isn't the place for a remark about people",
        [Roles.Read] = "See roles and their permissions; also needed to choose one for a user, and to filter the users by a role on this site",
        [Roles.ReadDeleted] = "See deleted roles, in addition to roles.read",
        [System.ManageMode] = "Make the site read-only for everyone, take it down, and make it work normally again. Someone with this permission can keep the site closed for everyone, also for administrators, so only give it to people whom you would trust as an administrator",
        [Users.Create] = "Add users",
        [Users.Delete] = "Delete users, together with their person",
        [Users.Disable] = "Disable users, and enable them again with the access that they had",
        [Users.ManageAccess] = "Give and take away roles and permissions of users. To see them, users.read-access is needed too, and to add one on this site also roles.read",
        [Users.Read] = "See users",
        [Users.ReadAccess] = "See the roles of users and all their permissions, and who has a role",
        [Users.ReadDeleted] = "See deleted users, in addition to users.read",
        [Users.Update] = "Change the username of users",
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static readonly FrozenSet<string> All = Descriptions.Keys.ToFrozenSet(StringComparer.Ordinal);
}
