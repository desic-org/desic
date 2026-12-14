using Desic.Domain.People;
using FluentValidation;

namespace Desic.Application.People;

// null is valid for every value, except for a required name
// the rules for a locale and a time zone only check the shape, PersonValueChecks checks whether they exist
internal static class PersonValueRules
{
    internal static IRuleBuilderOptions<T, string> ValidRequiredName<T>(this IRuleBuilderInitial<T, string> ruleBuilder, int maxLength)
        => ruleBuilder
            .Cascade(CascadeMode.Stop) // a value that is too long is never matched
            .NotEmpty()
            .Length(1, maxLength)
            .Matches(Person.RegexName);

    internal static IRuleBuilderOptions<T, string?> ValidName<T>(this IRuleBuilderInitial<T, string?> ruleBuilder, int maxLength)
        => ruleBuilder
            .Cascade(CascadeMode.Stop) // a value that is too long is never matched
            .Length(1, maxLength)
            .Matches(Person.RegexName);

    internal static IRuleBuilderOptions<T, string?> ValidLocale<T>(this IRuleBuilderInitial<T, string?> ruleBuilder)
        => ruleBuilder
            .Cascade(CascadeMode.Stop) // a value that is too long is never matched
            .Length(1, Person.MaxLengthLocale)
            .Matches(Person.RegexLocale);

    internal static IRuleBuilderOptions<T, string?> ValidTimeZone<T>(this IRuleBuilderInitial<T, string?> ruleBuilder)
        => ruleBuilder
            .Cascade(CascadeMode.Stop) // a value that is too long is never matched
            .Length(1, Person.MaxLengthTimeZone)
            .Matches(Person.RegexTimeZone);
}
