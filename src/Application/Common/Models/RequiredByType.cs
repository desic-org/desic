namespace Desic.Application.Common.Models;

/// <summary>What kind of item did it.</summary>
public class RequiredByType
{
    /// <summary>The key of the entity type, e.g. <c>user</c>.</summary>
    public string Key { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}
