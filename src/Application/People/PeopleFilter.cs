using Desic.Application.Common.Infrastructure;
using Desic.Application.Common.Models;
using System.ComponentModel;
using System.Globalization;
using System.Text;

namespace Desic.Application.People;

public sealed record PeopleFilter : Filter
{
    [Description(Filters.DescriptionNonNullExact)]
    public Guid? Id { get; init; }

    [Description("If non-null a filter will be applied to the query for people who do (true) or do not (false) have a user")]
    public bool? HasUser { get; init; }

    [Description("If non-null a filter will be applied to the query for people whose display name, given name or family name contains the supplied value as a substring (not necessarily properly), ignoring case")]
    public string? NameContains { get; init; }

    // the generated ToString with NameContains reduced to set or not set: it is a name (personal data) and the list request is logged
    protected override bool PrintMembers(StringBuilder builder)
    {
        builder.Append(CultureInfo.InvariantCulture, $"Id = {Id}, HasUser = {HasUser}, NameContains = {(NameContains is null ? "not set" : "set")}");
        return true;
    }
}
