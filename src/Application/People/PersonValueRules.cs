using Desic.Domain.People;
using FluentValidation;

namespace Desic.Application.People;

// null is valid for every value: a contact can have no name yet
internal static class PersonValueRules
{
    internal static IRuleBuilderOptions<T, string?> ValidName<T>(this IRuleBuilder<T, string?> ruleBuilder, int maxLength)
        => ruleBuilder
            .Length(1, maxLength)
            .Matches(Person.RegexName);

    internal static IRuleBuilderOptions<T, string?> ValidLocale<T>(this IRuleBuilder<T, string?> ruleBuilder)
        => ruleBuilder
            .Length(1, Person.MaxLengthLocale)
            .Matches(Person.RegexLocale);

    internal static IRuleBuilderOptions<T, string?> ValidTimeZone<T>(this IRuleBuilder<T, string?> ruleBuilder)
        => ruleBuilder
            .Length(1, Person.MaxLengthTimeZone)
            .Matches(Person.RegexTimeZone);
}
