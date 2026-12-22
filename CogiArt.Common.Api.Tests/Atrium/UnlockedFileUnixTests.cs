// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Atrium;
using CogiArt.Common.Api.Tests.Architecture;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Atrium;

[TestFixture]
[Platform("Linux")]
public class UnlockedFileUnixTests
{
    private const string Content = "first\nsecond\n";

    private string _directory = null!;

    private string FilePath => Path.Combine(_directory, "atrium.json");

    [SetUp]
    public void SetUp()
    {
        _directory = Directory.CreateTempSubdirectory().FullName;
        File.WriteAllText(FilePath, Content);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_directory, true);

    [Test]
    public void The_read_works_while_another_handle_holds_the_file_locked()
    {
        using var holder = LockedFile.Hold(FilePath);

        UnlockedFile.ReadAllText(FilePath).ShouldBe(Content);
    }

    [Test]
    public void The_registry_is_read_while_another_handle_holds_it_locked()
    {
        File.Copy(Path.Combine(RepositoryPaths.ApiRoot(), "Atrium", "Pinned", "samples", "registry-full.json"), FilePath, true);
        using var holder = LockedFile.Hold(FilePath);

        var result = AtriumRegistryReader.Read(FilePath);

        result.IsUsable.ShouldBeTrue(result.Problem);
    }

    [Test]
    public void A_missing_file_is_reported_as_not_found()
    {
        Should.Throw<FileNotFoundException>(() => UnlockedFile.ReadAllText(Path.Combine(_directory, "none")));
    }

    [Test]
    public void A_file_without_read_permission_is_reported_as_refused()
    {
        if (Environment.IsPrivilegedProcess)
        {
            Assert.Ignore("root reads every file.");
        }

        File.SetUnixFileMode(FilePath, UnixFileMode.None);

        Should.Throw<UnauthorizedAccessException>(() => UnlockedFile.ReadAllText(FilePath));
    }
}
