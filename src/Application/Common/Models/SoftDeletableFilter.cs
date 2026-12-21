using Desic.Application.Common.Infrastructure;
using System.ComponentModel;
using System.Globalization;
using System.Text;

namespace Desic.Application.Common.Models;

// for entities that derive from SoftDeletableEntity and whose deleted records can be requested, see BaseFilter
public abstract record SoftDeletableFilter : ModifiableFilter
{
    // not applied by ApplyCommonFilters but by WithDeleted, which also checks the permission
    [Description(Filters.DescriptionDeleted)]
    [DefaultValue(DeletedItems.Exclude)]
    public DeletedItems Deleted { get; init; }

    [Description(Filters.DescriptionDeletedById)]
    public IReadOnlyList<Guid>? DeletedById { get; init; }

    [Description(Filters.DescriptionDeletedByTypeKey)]
    public IReadOnlyList<string>? DeletedByTypeKey { get; init; }

    [Description(Filters.DescriptionDeletedOnMax)]
    public DateTime? DeletedOnMax { get; init; }

    [Description(Filters.DescriptionDeletedOnMin)]
    public DateTime? DeletedOnMin { get; init; }

    protected override bool PrintMembers(StringBuilder builder)
    {
        base.PrintMembers(builder);
        builder.Append(CultureInfo.InvariantCulture, $", Deleted = {Deleted}, DeletedById = {Print(DeletedById)}, DeletedByTypeKey = {Print(DeletedByTypeKey)}, DeletedOnMax = {DeletedOnMax:O}, DeletedOnMin = {DeletedOnMin:O}");
        return true;
    }
}
