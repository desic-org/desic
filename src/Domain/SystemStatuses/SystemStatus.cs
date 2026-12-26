using Desic.Domain.Common.Entities;
using Desic.Domain.Common.Interfaces;
using Desic.Domain.EntityTypes;

namespace Desic.Domain.SystemStatuses;

// whether the system can be used and changed; there is at most one record, and without it the mode is normal
// can be saved in every mode, also while the system is down, otherwise nobody could switch back (see SystemModeInterceptor in Infrastructure)
public class SystemStatus : ModifiableEntity, ISavedWhileReadOnly, IStaticEntityType
{
    public static readonly Guid SingleId = new("00000019-0000-0000-0000-000000000001"); // of the only record

    public static SystemEntityType ClassEntityType => SystemEntityTypes.SystemStatus;
    public override SystemEntityType SystemEntityType => ClassEntityType;

    public SystemMode Mode { get; set; }
    public string? Message { get; set; } // for everyone who can sign in, e.g. why and until when

    public const int MaxLengthMessage = 500;
    // one line, without any control characters: the message is also in the log, where a line break could make it look like another entry
    public const string RegexMessage = @"^[^\u0000-\u001F\u007F-\u009F\u2028\u2029]*$(?!\n)";
}
