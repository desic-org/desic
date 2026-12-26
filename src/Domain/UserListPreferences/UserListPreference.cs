using Desic.Domain.Common.Entities;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;

namespace Desic.Domain.UserListPreferences;

// how a user wants to see one list of the frontend, as far as that differs from how the list is by default
// only the frontend knows which lists and columns there are, so names that don't exist (anymore) can be here, and are ignored there
public class UserListPreference : BaseEntity, ISavedWhileReadOnly, IStaticEntityType
{
    public static SystemEntityType ClassEntityType => SystemEntityTypes.UserListPreference;
    public override SystemEntityType SystemEntityType => ClassEntityType;

    public Guid UserId { get; set; }
    public required string List { get; set; } // e.g. people
    public int? PageSize { get; set; }
    public List<string> AddedColumns { get; set; } = []; // shown, although they aren't by default
    public List<string> HiddenColumns { get; set; } = []; // not shown, although they are by default

    public const int MaxLengthColumn = 50;
    public const int MaxLengthList = 50;
    public const int MaxColumns = 30; // of each kind
    public const int MaxPageSize = 1000;
    public const int MaxPerUser = 50; // anyone who can register can save these, so there has to be a limit
    // lowercase words with a hyphen between them; no backtracking problem since every group starts with a mandatory "-"
    public const string RegexList = @"^[a-z0-9]+(-[a-z0-9]+)*$(?!\n)";
}
