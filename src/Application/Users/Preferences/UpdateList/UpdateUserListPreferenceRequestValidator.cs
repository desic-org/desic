using Desic.Domain.UserListPreferences;
using FluentValidation;

namespace Desic.Application.Users.Preferences.UpdateList;

public class UpdateUserListPreferenceRequestValidator : AbstractValidator<UpdateUserListPreferenceRequest>
{
    public UpdateUserListPreferenceRequestValidator()
    {
        RuleFor(x => x.List).MaximumLength(UserListPreference.MaxLengthList).Matches(UserListPreference.RegexList);
        RuleFor(x => x.Model).SetValidator(new UpdateUserListPreferenceValidator()).OverridePropertyName(string.Empty);
    }
}

public class UpdateUserListPreferenceValidator : AbstractValidator<UpdateUserListPreference>
{
    public UpdateUserListPreferenceValidator()
    {
        RuleFor(x => x.PageSize).InclusiveBetween(1, UserListPreference.MaxPageSize);
        RuleFor(x => x.AddedColumns).Must(AreColumns).WithMessage(ColumnsMessage);
        RuleFor(x => x.HiddenColumns).Must(AreColumns).WithMessage(ColumnsMessage);
    }

    private static readonly string ColumnsMessage = $"At most {UserListPreference.MaxColumns} names, each with 1 to {UserListPreference.MaxLengthColumn} characters";

    private static bool AreColumns(IReadOnlyList<string> names) => names.Count <= UserListPreference.MaxColumns && names.All(x => x is { Length: > 0 and <= UserListPreference.MaxLengthColumn });
}
