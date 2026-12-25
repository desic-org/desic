using Desic.Application.Users.Preferences.UpdateAppearance;
using Desic.Application.Users.Preferences.UpdateList;
using Desic.Domain.UserAppearances;
using Desic.Domain.UserListPreferences;
using FluentValidation.TestHelper;

namespace Desic.Application.Tests.Unit.Users.Preferences;

public class UserPreferencesRequestValidatorTests
{
    private readonly UpdateUserAppearanceRequestValidator _appearanceValidator = new();
    private readonly UpdateUserListPreferenceRequestValidator _listValidator = new();

    [Fact]
    public void ValidateAppearance_EveryThemeAndMainColor_NoValidationErrors()
    {
        foreach (var theme in Enum.GetValues<Theme>())
        {
            foreach (var mainColor in Enum.GetValues<MainColor>()) _appearanceValidator.TestValidate(Appearance(mainColor, theme)).ShouldNotHaveAnyValidationErrors();
        }
    }

    // the api accepts the number of a value too
    [Fact]
    public void ValidateAppearance_NumbersThatDoNotExist_ValidationErrorsKeyedByProperty()
    {
        var result = _appearanceValidator.TestValidate(Appearance((MainColor)99, (Theme)(-1)));

        result.ShouldHaveValidationErrorFor("MainColor");
        result.ShouldHaveValidationErrorFor("Theme");
    }

    [Theory]
    [InlineData("people")]
    [InlineData("iso3166-countries")]
    [InlineData("a")]
    [InlineData("01234567890123456789012345678901234567890123456789")] // 50
    public void ValidateList_Name_NoValidationErrors(string list) => _listValidator.TestValidate(List(list: list)).ShouldNotHaveAnyValidationErrors();

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("People")]
    [InlineData("people\n")]
    [InlineData("people-")]
    [InlineData("-people")]
    [InlineData("purchase--orders")]
    [InlineData("people/1")]
    [InlineData("<script>")]
    [InlineData("éclair")]
    [InlineData("012345678901234567890123456789012345678901234567890")] // 51
    public void ValidateList_NotAName_ValidationErrorKeyedByList(string list) => _listValidator.TestValidate(List(list: list)).ShouldHaveValidationErrorFor("List");

    [Theory]
    [InlineData(null, true)]
    [InlineData(1, true)]
    [InlineData(UserListPreference.MaxPageSize, true)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(UserListPreference.MaxPageSize + 1, false)]
    public void ValidateList_PageSize_BetweenOneAndMaximumOrNone(int? pageSize, bool isValid)
    {
        var result = _listValidator.TestValidate(List(pageSize: pageSize));

        if (isValid) result.ShouldNotHaveAnyValidationErrors();
        else result.ShouldHaveValidationErrorFor("PageSize");
    }

    [Fact]
    public void ValidateList_AsManyAndAsLongColumnsAsPossible_NoValidationErrors()
    {
        var columns = Enumerable.Repeat(new string('é', UserListPreference.MaxLengthColumn), UserListPreference.MaxColumns).ToList();

        _listValidator.TestValidate(List(added: columns, hidden: columns)).ShouldNotHaveAnyValidationErrors();
    }

    public static TheoryData<string?[]> InvalidColumns => new(
        [null],
        [""],
        ["Id", new string('a', UserListPreference.MaxLengthColumn + 1)],
        [.. Enumerable.Repeat("Id", UserListPreference.MaxColumns + 1)]);

    [Theory]
    [MemberData(nameof(InvalidColumns))]
    public void ValidateList_InvalidColumns_ValidationErrorKeyedByKind(string?[] columns)
    {
        var added = _listValidator.TestValidate(List(added: columns!));
        added.ShouldHaveValidationErrorFor("AddedColumns");
        added.ShouldNotHaveValidationErrorFor("HiddenColumns");

        var hidden = _listValidator.TestValidate(List(hidden: columns!));
        hidden.ShouldHaveValidationErrorFor("HiddenColumns");
        hidden.ShouldNotHaveValidationErrorFor("AddedColumns");
    }

    private static UpdateUserAppearanceRequest Appearance(MainColor mainColor, Theme theme) => new() { CurrentUser = TestCallers.Nobody, Model = new() { MainColor = mainColor, Theme = theme } };

    private static UpdateUserListPreferenceRequest List(string list = "people", int? pageSize = null, IReadOnlyList<string>? added = null, IReadOnlyList<string>? hidden = null)
        => new() { CurrentUser = TestCallers.Nobody, List = list, Model = new() { AddedColumns = added ?? [], HiddenColumns = hidden ?? [], PageSize = pageSize } };
}
