// Verifies the dependency groups of the given .nupkg files.
//
// Usage: dotnet run .github/scripts/VerifyPackageDependencies.cs -- <path/to/package.nupkg>...
//
// Rules:
// - A Microsoft.Extensions.* dependency must not have a higher major version than its target framework
//   (e.g. the net10.0 group must not depend on Microsoft.Extensions.* 11.x).
// - Since .NET 11, Microsoft.Extensions.Logging.Abstractions is part of the Microsoft.NETCore.App shared framework,
//   so the groups for net11.0 and later must not depend on it.

using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;

if (args.Length == 0)
{
    Console.Error.WriteLine("Usage: dotnet run VerifyPackageDependencies.cs -- <path/to/package.nupkg>...");
    return 1;
}

var errors = new List<string>();

foreach (var path in args)
{
    using var archive = ZipFile.OpenRead(path);

    var nuspecEntry = archive.Entries.Single(x => !x.FullName.Contains('/') && x.FullName.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));

    using var stream = nuspecEntry.Open();
    var nuspec = XDocument.Load(stream);

    var groups = nuspec.Descendants().Where(x => x.Name.LocalName == "group").ToArray();

    Console.WriteLine($"{Path.GetFileName(path)}");

    foreach (var group in groups)
    {
        var targetFramework = group.Attribute("targetFramework")?.Value ?? string.Empty;
        var frameworkMatch = Regex.Match(targetFramework, @"^net(\d+)\.\d+$");

        if (!frameworkMatch.Success)
        {
            continue;
        }

        var frameworkMajor = int.Parse(frameworkMatch.Groups[1].Value);

        foreach (var dependency in group.Elements().Where(x => x.Name.LocalName == "dependency"))
        {
            var id = dependency.Attribute("id")!.Value;
            var version = dependency.Attribute("version")!.Value;

            Console.WriteLine($"  {targetFramework}: {id} {version}");

            if (!id.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal))
            {
                continue;
            }

            if (frameworkMajor >= 11 && id == "Microsoft.Extensions.Logging.Abstractions")
            {
                errors.Add($"{Path.GetFileName(path)}: {targetFramework} must not depend on {id} because it is part of the shared framework.");
            }

            var versionMatch = Regex.Match(version, @"(\d+)\.");

            if (versionMatch.Success && int.Parse(versionMatch.Groups[1].Value) > frameworkMajor)
            {
                errors.Add($"{Path.GetFileName(path)}: {targetFramework} depends on {id} {version}, which is newer than the target framework.");
            }
        }
    }
}

foreach (var error in errors)
{
    Console.Error.WriteLine($"error: {error}");
}

return errors.Count == 0 ? 0 : 1;
