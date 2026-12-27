namespace Desic.Domain.EntityTypes;

public static class SystemEntityTypes
{
    public static SystemEntityType? GetById(Guid Id) => _dictionaryById.TryGetValue(Id, out var value) ? value : null;
    public static SystemEntityType? GetByKey(string key) => _dictionaryByKey.TryGetValue(key, out var value) ? value : null;
    public static SystemEntityType? GetByName(string name) => _dictionaryByName.TryGetValue(name, out var value) ? value : null;

    public static IEnumerable<EntityType> AllAsEntities()
    {
        foreach (var value in All()) yield return value.ToEntity();
    }

    // when adding a new item make sure to also add it to the All() method
    // all fields (Id, Name, and Key) should be unique (case-insensitive) across all records
    // see SystemEntityTypeValidator for validation rules
    // do not change any values for an existing item once it has been added to a non-development database
    // this list should be ordered by Id
    // the third and the fourth group of an Id start with an 8, the version and the variant of UUIDv8 (RFC 9562): a new one needs both too, because strict clients refuse an id without them
#pragma warning disable format
    public static readonly SystemEntityType Unspecified                   = new(Id: new("00000001-0000-8000-8000-000000000000"), Key: "unsp", Name: nameof(Unspecified));
    public static readonly SystemEntityType EntityType                    = new(Id: new("00000002-0000-8000-8000-000000000000"), Key: "enty", Name: nameof(EntityType));
    public static readonly SystemEntityType Label                         = new(Id: new("00000003-0000-8000-8000-000000000000"), Key: "labl", Name: nameof(Label));
    public static readonly SystemEntityType Tag                           = new(Id: new("00000004-0000-8000-8000-000000000000"), Key: "tags", Name: nameof(Tag));
    public static readonly SystemEntityType User                          = new(Id: new("00000005-0000-8000-8000-000000000000"), Key: "user", Name: nameof(User));
    public static readonly SystemEntityType Iso3166Country                = new(Id: new("00000006-0000-8000-8000-000000000000"), Key: "ctry", Name: nameof(Iso3166Country));
    public static readonly SystemEntityType Process                       = new(Id: new("00000007-0000-8000-8000-000000000000"), Key: "proc", Name: nameof(Process));
    public static readonly SystemEntityType UserIdentity                  = new(Id: new("00000008-0000-8000-8000-000000000000"), Key: "usid", Name: nameof(UserIdentity));
    public static readonly SystemEntityType Role                          = new(Id: new("00000009-0000-8000-8000-000000000000"), Key: "role", Name: nameof(Role));
    public static readonly SystemEntityType RolePermission                = new(Id: new("00000010-0000-8000-8000-000000000000"), Key: "rlpm", Name: nameof(RolePermission));
    public static readonly SystemEntityType UserRole                      = new(Id: new("00000011-0000-8000-8000-000000000000"), Key: "usrl", Name: nameof(UserRole));
    public static readonly SystemEntityType UserPermission                = new(Id: new("00000012-0000-8000-8000-000000000000"), Key: "uspm", Name: nameof(UserPermission));
    public static readonly SystemEntityType Person                        = new(Id: new("00000013-0000-8000-8000-000000000000"), Key: "pers", Name: nameof(Person));
    public static readonly SystemEntityType EmailAddress                  = new(Id: new("00000014-0000-8000-8000-000000000000"), Key: "emad", Name: nameof(EmailAddress));
    public static readonly SystemEntityType PhoneNumber                   = new(Id: new("00000015-0000-8000-8000-000000000000"), Key: "phon", Name: nameof(PhoneNumber));
    public static readonly SystemEntityType IanaTimeZone                  = new(Id: new("00000016-0000-8000-8000-000000000000"), Key: "tmzn", Name: nameof(IanaTimeZone));
    public static readonly SystemEntityType UserAppearance                = new(Id: new("00000017-0000-8000-8000-000000000000"), Key: "usap", Name: nameof(UserAppearance));
    public static readonly SystemEntityType UserListPreference            = new(Id: new("00000018-0000-8000-8000-000000000000"), Key: "uslp", Name: nameof(UserListPreference));
    public static readonly SystemEntityType SystemStatus                  = new(Id: new("00000019-0000-8000-8000-000000000000"), Key: "syst", Name: nameof(SystemStatus));
#pragma warning restore format

    // this should be ordered by Id (i.e. same order as list above)
    internal static IEnumerable<SystemEntityType> All()
    {
        yield return Unspecified;
        yield return EntityType;
        yield return Label;
        yield return Tag;
        yield return User;
        yield return Iso3166Country;
        yield return Process;
        yield return UserIdentity;
        yield return Role;
        yield return RolePermission;
        yield return UserRole;
        yield return UserPermission;
        yield return Person;
        yield return EmailAddress;
        yield return PhoneNumber;
        yield return IanaTimeZone;
        yield return UserAppearance;
        yield return UserListPreference;
        yield return SystemStatus;
    }

    private static readonly Dictionary<Guid, SystemEntityType> _dictionaryById = All().ToDictionary(x => x.Id);
    private static readonly Dictionary<string, SystemEntityType> _dictionaryByName = All().ToDictionary(x => x.Name, comparer: StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, SystemEntityType> _dictionaryByKey = All().ToDictionary(x => x.Key, comparer: StringComparer.OrdinalIgnoreCase);
}
