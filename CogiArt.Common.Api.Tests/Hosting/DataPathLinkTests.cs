// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CogiArt.Common.Api.Hosting;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The data-path check resolves links (a symbolic link, on Windows a junction, which needs no privilege) in every component, also below a
/// path that does not exist yet, and checks both directions: a data path or key ring that leads into the app's folders through a link,
/// and a data path or key ring that contains an app folder (e.g. its parent), stop the start.
/// </summary>
[TestFixture]
public class DataPathLinkTests
{
    private const string Name = "Files";

    private string _folder = null!;
    private string _app = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"kc-data-links-{Guid.NewGuid():N}");
        _app = Path.Combine(_folder, "app");
        Directory.CreateDirectory(_app);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            foreach (var link in Directory.EnumerateDirectories(_folder).Where(path => new DirectoryInfo(path).LinkTarget is not null))
            {
                Directory.Delete(link);
            }

            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void A_data_path_through_a_link_into_the_app_folder_stops_the_start()
    {
        var link = CreateDirectoryLink(Path.Combine(_folder, "outside"), _app);

        Problems(Path.Combine(link, "data")).ShouldBe([KcDataPathCheck.Problem(KcDataPathCheck.DataPathInsideAppProblemFormat, Name)]);
        Problems(Path.Combine(link, "not", "yet", "there")).ShouldBe([KcDataPathCheck.Problem(KcDataPathCheck.DataPathInsideAppProblemFormat, Name)]);
    }

    [Test]
    public void A_key_ring_through_a_link_into_the_app_folder_stops_the_start()
    {
        var link = CreateDirectoryLink(Path.Combine(_folder, "ring-link"), _app);
        var hosting = new KcHostingOptions { Mode = KcHostingMode.Server, KeyRingPath = Path.Combine(link, "keyring") };

        KcDataPathCheck.FindProblems(hosting, [_app]).ShouldBe([KcDataPathCheck.KeyRingInsideAppProblem]);
    }

    [Test]
    public void A_data_path_or_key_ring_that_contains_an_app_folder_stops_the_start()
    {
        Problems(_folder).ShouldBe([KcDataPathCheck.Problem(KcDataPathCheck.DataPathInsideAppProblemFormat, Name)]);
        KcDataPathCheck.FindProblems(new KcHostingOptions { Mode = KcHostingMode.Server, KeyRingPath = _folder }, [_app])
            .ShouldBe([KcDataPathCheck.KeyRingInsideAppProblem]);
    }

    [Test]
    public void An_app_folder_reached_through_a_link_below_the_data_path_stops_the_start()
    {
        var data = Path.Combine(_folder, "data");
        Directory.CreateDirectory(data);
        var appLink = CreateDirectoryLink(Path.Combine(_folder, "app-link"), Path.Combine(data));

        Problems(data, appFolder: Path.Combine(appLink, "bin")).ShouldBe([KcDataPathCheck.Problem(KcDataPathCheck.DataPathInsideAppProblemFormat, Name)]);
    }

    [Test]
    public void A_separate_data_path_beside_the_app_passes()
    {
        Problems(Path.Combine(_folder, "app-data")).ShouldBeEmpty();
    }

    private IReadOnlyList<string> Problems(string dataPath, string? appFolder = null)
    {
        var hosting = new KcHostingOptions { Mode = KcHostingMode.Server };
        hosting.DataPaths[Name] = dataPath;
        return KcDataPathCheck.FindProblems(hosting, [appFolder ?? _app]);
    }

    private static string CreateDirectoryLink(string link, string target)
    {
        if (OperatingSystem.IsWindows())
        {
            using var process = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, target])
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            })!;
            process.WaitForExit();
            process.ExitCode.ShouldBe(0);
        }
        else
        {
            Directory.CreateSymbolicLink(link, target);
        }

        return link;
    }
}
