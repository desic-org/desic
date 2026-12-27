using Microsoft.Extensions.Configuration;

namespace Desic.Infrastructure.Tools.DbUpdater;

internal static class CommandLineArguments
{
    private const string TargetMigration = "target-migration";

    private static readonly Dictionary<string, string> _names = new(StringComparer.OrdinalIgnoreCase)
    {
        { "-c", ConfigKeys.ConnectionStringMigrations },
        { $"--{ConfigKeys.ConnectionStringMigrations}", ConfigKeys.ConnectionStringMigrations },
        { "-ci", ConfigKeys.ConnectionStringInitialization },
        { $"--{ConfigKeys.ConnectionStringInitialization}", ConfigKeys.ConnectionStringInitialization },
        { "-p", ConfigKeys.DbProvider },
        { "--provider", ConfigKeys.DbProvider },
        { $"--{ConfigKeys.DbProvider}", ConfigKeys.DbProvider },
        { "-t", TargetMigration },
        { $"--{TargetMigration}", TargetMigration },
    };

    public static IConfigurationBuilder AddArguments(this IConfigurationBuilder config, string[] args)
    {
        Check(args);
        return config.AddCommandLine(args, _names);
    }

    // the migration to go back to; null: a normal run
    // only an argument counts: a setting or environment variable that stays behind would undo the next migration at every deployment
    public static string? GetTargetMigration(string[] args)
    {
        var target = new ConfigurationBuilder().AddArguments(args).Build()[TargetMigration];
        return target == null || !string.IsNullOrWhiteSpace(target) ? target : throw new InvalidOperationException($"--{TargetMigration} needs the name or id of a migration, or 0");
    }

    // the configuration ignores what it doesn't understand, so with a misspelled --target-migration a normal run would start, and succeed
    // never put the argument itself in the error: it can be a part of a connection string or password without quotes
    private static void Check(string[] args)
    {
        var i = 0;
        while (i < args.Length)
        {
            var name = args[i].Split('=')[0];
            var isSetting = name.StartsWith("--", StringComparison.Ordinal) && name.Contains(':');
            if (!isSetting && !_names.ContainsKey(name)) throw new InvalidOperationException($"Argument {i + 1} is not known. These are: {string.Join(", ", _names.Keys)}, and any setting with a colon in its name, e.g. --Databases:Application:Seeding:Enabled");
            var hasValue = args[i].Contains('=');
            if (!hasValue && i + 1 == args.Length) throw new InvalidOperationException($"Argument {i + 1} has no value");
            i += hasValue ? 1 : 2;
        }
    }
}
