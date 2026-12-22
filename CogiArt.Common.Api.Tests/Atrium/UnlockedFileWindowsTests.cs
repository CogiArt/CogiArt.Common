// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Atrium;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Atrium;

[TestFixture]
[Platform("Win")]
public class UnlockedFileWindowsTests
{
    private const string Content = "content";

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
    public void A_short_disturbance_is_waited_out()
    {
        var holder = LockedFile.Hold(FilePath);
        var pauses = 0;

        var text = UnlockedFile.ReadAllText(FilePath, _ =>
        {
            pauses++;
            holder.Dispose();
        });

        text.ShouldBe(Content);
        pauses.ShouldBe(1);
    }

    [Test]
    public void A_file_that_stays_locked_is_given_up_after_a_bounded_number_of_attempts()
    {
        using var holder = LockedFile.Hold(FilePath);
        var pauses = 0;

        Should.Throw<IOException>(() => UnlockedFile.ReadAllText(FilePath, _ => pauses++));

        pauses.ShouldBe(UnlockedFile.ReadAttempts - 1);
    }
}
