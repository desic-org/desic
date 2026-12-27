using System.Diagnostics;
using System.Reflection;

namespace Desic.Infrastructure.Tools.DbUpdater.Tests.Integration;

// runs the tool the way it is deployed: as a separate process, so its real configuration, startup and exit code are tested
internal static class DbUpdaterProcess
{
    private static readonly string _path = Path.GetFullPath(typeof(DbUpdaterProcess).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(x => x.Key == "DbUpdaterPath").Value!);
    private static readonly TimeSpan _timeout = TimeSpan.FromMinutes(2);

    public static Task<(int ExitCode, string Output)> Run(params string[] args) => Run([], args);

    public static async Task<(int ExitCode, string Output)> Run(Dictionary<string, string> environment, string[] args)
    {
        var startInfo = new ProcessStartInfo("dotnet", [_path, .. args])
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            WorkingDirectory = Path.GetTempPath(), // not the folder of the tool, which has to find its settings files itself
        };
        startInfo.Environment["DOTNET_ENVIRONMENT"] = "Production"; // no development settings or user secrets
        foreach (var name in startInfo.Environment.Keys.Where(x => x.StartsWith("ConnectionStrings__", StringComparison.OrdinalIgnoreCase) || x.EndsWith("__Password", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            startInfo.Environment.Remove(name); // the workflow sets the passwords for the other tests
        }
        foreach (var (name, value) in environment) startInfo.Environment[name] = value;

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(_timeout);
        using var process = Process.Start(startInfo)!;
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(cancellation.Token);
            var error = process.StandardError.ReadToEndAsync(cancellation.Token);
            await process.WaitForExitAsync(cancellation.Token);
            var result = $"{await output}{await error}";
            TestContext.Current.TestOutputHelper?.WriteLine(result);
            return (process.ExitCode, result);
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
    }
}
