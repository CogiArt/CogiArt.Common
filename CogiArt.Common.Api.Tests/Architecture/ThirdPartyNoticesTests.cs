// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

/// <summary>
/// The notices name every package the passkeys bring into an app, hold the licence texts those packages carry, and are among the files
/// an app of the library publishes.
/// </summary>
[TestFixture]
public partial class ThirdPartyNoticesTests
{
    private const string Notices = "THIRD-PARTY-NOTICES.txt";
    private const string Published = "CogiArt.Common." + Notices;
    private const string FirstPackage = "Fido2";
    private const int PackageCount = 10;
    private static readonly string[] LicenceFiles = ["LICENSE*", "NOTICE*", "THIRD-PARTY-NOTICES*"];

    [Test]
    public void Every_package_is_named_with_its_version_and_its_licence_texts()
    {
        var notices = Text(Path.Combine(RepositoryPaths.RepositoryRoot(), Notices));
        var (folder, packages) = PackagesOfPasskeys();

        packages.Count.ShouldBe(PackageCount);
        foreach (var (name, version) in packages)
        {
            notices.ShouldContain($"{name} {version}", customMessage: name);
            var package = Path.Combine(folder, name.ToLowerInvariant(), version);
            foreach (var file in LicenceFiles.SelectMany(pattern => Directory.EnumerateFiles(package, pattern)))
            {
                notices.Contains(Text(file), StringComparison.Ordinal).ShouldBeTrue($"{name}: {Path.GetFileName(file)}");
            }
        }
    }

    [Test]
    public async Task An_app_of_the_library_publishes_the_notices()
    {
        var project = Path.Combine(RepositoryPaths.RepositoryRoot(), "demo", "CogiArt.Common.Demo.Api", "CogiArt.Common.Demo.Api.csproj");
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in new[]
                 {
                     "msbuild", project, "-nologo", "-p:NoBuild=true", "-p:Configuration=" + Configuration(),
                     "-t:AssignProjectConfiguration;ComputeResolvedFilesToPublishList", "-getItem:ResolvedFileToPublish",
                 })
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();

        process.ExitCode.ShouldBe(0, output + await error);
        using var answer = JsonDocument.Parse(output);
        answer.RootElement.GetProperty("Items").GetProperty("ResolvedFileToPublish").EnumerateArray()
            .Select(file => file.GetProperty("RelativePath").GetString()).ShouldContain(Published);
    }

    private static string Configuration() => new DirectoryInfo(TestContext.CurrentContext.TestDirectory).Parent!.Name;

    private static (string Folder, IReadOnlyDictionary<string, string> Packages) PackagesOfPasskeys()
    {
        using var assets = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), "obj", "project.assets.json")));
        var target = assets.RootElement.GetProperty("targets").EnumerateObject().First().Value.EnumerateObject()
            .ToDictionary(package => package.Name.Split('/')[0], package => (Version: package.Name.Split('/')[1], package.Value));
        var found = new Dictionary<string, string>();
        var open = new Stack<string>([FirstPackage]);
        while (open.TryPop(out var name))
        {
            if (!target.TryGetValue(name, out var package) || !found.TryAdd(name, package.Version))
            {
                continue;
            }

            if (package.Value.TryGetProperty("dependencies", out var dependencies))
            {
                foreach (var dependency in dependencies.EnumerateObject())
                {
                    open.Push(dependency.Name);
                }
            }
        }

        return (assets.RootElement.GetProperty("packageFolders").EnumerateObject().First().Name, found);
    }

    private static string Text(string path) => Space().Replace(File.ReadAllText(path), " ").Trim();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();
}
