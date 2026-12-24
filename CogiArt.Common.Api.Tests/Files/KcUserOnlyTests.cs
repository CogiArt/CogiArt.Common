// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CogiArt.Common.Api.Core.Files;
using NUnit.Framework;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Files;

[TestFixture]
public sealed class KcUserOnlyTests
{
    private string _folder = null!;

    [SetUp]
    public void SetUp() => _folder = Path.Combine(Path.GetTempPath(), "kc-user-only-" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void A_folder_made_for_this_account_is_its_own()
    {
        KcUserOnly.CreateFolder(_folder);

        KcUserOnly.OnlyThisAccountWrites(_folder).ShouldBeTrue();
    }

    [Test]
    [Platform(Exclude = "Win")]
    public void A_folder_of_another_account_is_refused_though_only_its_owner_writes_to_it()
    {
        var folder = "/usr";
        if (Environment.IsPrivilegedProcess)
        {
            KcUserOnly.CreateFolder(_folder);
            using var change = Process.Start("chown", ["65534", _folder]);
            change.WaitForExit();
            change.ExitCode.ShouldBe(0);
            folder = _folder;
        }

        KcUserOnly.OnlyThisAccountWrites(folder).ShouldBeFalse();
    }
}
