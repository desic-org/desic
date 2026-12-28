using Desic.Application.Common.Models;
using System.ComponentModel;
using System.Globalization;
using System.Text;

namespace Desic.Application.People;

public sealed record PeopleFilter : SoftDeletableFilter
{
    [Description("`true`: only people who have a user. `false`: only people who don't have a user.")]
    public bool? HasUser { get; init; }

    [Description("Only people with this text in their display name, given name or family name, at most 200 characters. Capitals don't make a difference. The complete text has to be in one of these names.")]
    public string? NameContains { get; init; }

    // the generated ToString with NameContains reduced to set or not set: it is a name (personal data) and the list request is logged
    protected override bool PrintMembers(StringBuilder builder)
    {
        base.PrintMembers(builder);
        builder.Append(CultureInfo.InvariantCulture, $", HasUser = {HasUser}, NameContains = {(NameContains is null ? "not set" : "set")}");
        return true;
    }
}
