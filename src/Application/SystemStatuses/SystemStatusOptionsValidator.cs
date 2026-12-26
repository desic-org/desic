using Desic.Domain.SystemStatuses;
using Microsoft.Extensions.Options;
using System.Text.RegularExpressions;

namespace Desic.Application.SystemStatuses;

// a number that isn't a mode is a valid value for the configuration binder, and any other text than a mode is already an error there
public sealed class SystemStatusOptionsValidator : IValidateOptions<SystemStatusOptions>
{
    public ValidateOptionsResult Validate(string? name, SystemStatusOptions options)
    {
        List<string> failures = [];
        if (!Enum.IsDefined(options.Mode)) failures.Add($"{SystemStatusOptions.SectionName}:{nameof(options.Mode)} has to be one of {string.Join(", ", Enum.GetNames<SystemMode>())}");
        if (options.Message is { } message && (message.Length > SystemStatus.MaxLengthMessage || !Regex.IsMatch(message, SystemStatus.RegexMessage, RegexOptions.None, TimeSpan.FromSeconds(1))))
        {
            failures.Add($"{SystemStatusOptions.SectionName}:{nameof(options.Message)} has to be one line with at most {SystemStatus.MaxLengthMessage} characters");
        }
        return failures.Count > 0 ? ValidateOptionsResult.Fail(failures) : ValidateOptionsResult.Success;
    }
}
