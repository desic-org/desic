using Microsoft.Extensions.Configuration;

namespace Desic.Infrastructure.Tools.DbUpdater;

internal static class CommandLineArguments
{
    private const string TargetMigration = "target-migration";
    private const string TargetMigrationShort = "t";

    public static IConfigurationBuilder AddArguments(this IConfigurationBuilder config, string[] args) => config.AddCommandLine(args, new Dictionary<string, string>
    {
        { "-c", ConfigKeys.ConnectionStringMigrations },
        { "-ci", ConfigKeys.ConnectionStringInitialization },
        { "-p", ConfigKeys.DbProvider },
        { "--provider", ConfigKeys.DbProvider },
        { $"-{TargetMigrationShort}", TargetMigration },
    });

    // the migration to go back to; null: a normal run
    // only an argument counts: a setting or environment variable that stays behind would undo the next migration at every deployment
    public static string? GetTargetMigration(string[] args)
    {
        var target = new ConfigurationBuilder().AddArguments(args).Build()[TargetMigration];
        if (!string.IsNullOrWhiteSpace(target)) return target;

        // without a value it would be ignored, and a normal run would start instead
        var isGiven = args.Select(x => x.Split('=')[0].TrimStart('-', '/')).Any(x => x.Equals(TargetMigration, StringComparison.OrdinalIgnoreCase) || x.Equals(TargetMigrationShort, StringComparison.OrdinalIgnoreCase));
        return isGiven ? throw new InvalidOperationException($"--{TargetMigration} needs the name or id of a migration, or 0") : null;
    }
}
