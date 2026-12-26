using System.Text.RegularExpressions;

namespace Desic.Application.Tests.Unit;

// for tests with a list of every use of something that skips a check
internal static class SourceCode
{
    // the number of matches in each C# file of src that has any, by its path in src
    public static Dictionary<string, int> CountUses(string pattern)
    {
        var source = Path.Combine(GetSolutionFolder(), "src");
        return Directory.EnumerateDirectories(source).Where(x => Path.GetFileName(x) != "web").SelectMany(x => Directory.EnumerateFiles(x, "*.cs", SearchOption.AllDirectories))
            .Select(x => (Path: Path.GetRelativePath(source, x).Replace('\\', '/'), FullPath: x))
            .Where(x => !x.Path.Split('/').Any(part => part is "bin" or "obj"))
            .Select(x => (x.Path, Count: Regex.Count(File.ReadAllText(x.FullPath), pattern, RegexOptions.None, TimeSpan.FromSeconds(1))))
            .Where(x => x.Count > 0)
            .ToDictionary(x => x.Path, x => x.Count);
    }

    private static string GetSolutionFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Desic.slnx"))) folder = folder.Parent ?? throw new InvalidOperationException("The solution folder was not found");
        return folder.FullName;
    }
}
