using Desic.Domain.Common.Entities;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;

namespace Desic.Domain.UserAppearances;

// how the frontend looks for a user; without a record they never chose anything, and the frontend decides
// not part of User: saving it there would change when the user was modified and their version
public class UserAppearance : BaseEntity, ISavedWhileReadOnly, IStaticEntityType
{
    public static SystemEntityType ClassEntityType => SystemEntityTypes.UserAppearance;
    public override SystemEntityType SystemEntityType => ClassEntityType;

    public Guid UserId { get; set; }
    public MainColor MainColor { get; set; }
    public Theme Theme { get; set; }
}
