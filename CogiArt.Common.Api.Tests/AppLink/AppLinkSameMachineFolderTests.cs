// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Security.Cryptography;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.SameMachine;
using CogiArt.Common.Api.AppLink.Source;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

[TestFixture]
public class AppLinkSameMachineFolderTests
{
    private const string AppName = "Example Linked App";

    private static readonly Guid Link = Guid.NewGuid();

    private DirectoryInfo _root = null!;
    private AppLinkSameMachineFolder _folder = null!;

    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("kc-same-machine-folder");
        _folder = new AppLinkSameMachineFolder(Path.Combine(_root.FullName, "same-machine"));
    }

    [TearDown]
    public void TearDown() => _root.Delete(recursive: true);

    [Test]
    public void The_proof_counts_only_for_the_link_and_the_request_it_was_made_for()
    {
        using var challenge = _folder.Create(AppName, Link).ShouldNotBeNull();
        using var other = _folder.Create(AppName, Link).ShouldNotBeNull();
        var proof = AppLinkSameMachineProof.Of(_folder.Read(challenge.Id, Link)!, Link, challenge.Id);

        challenge.Accepts(Link, proof).ShouldBeTrue();
        challenge.Accepts(Guid.NewGuid(), proof).ShouldBeFalse();
        other.Accepts(Link, proof).ShouldBeFalse();
        challenge.Accepts(Link, null).ShouldBeFalse();
        challenge.Accepts(Link, "not a proof").ShouldBeFalse();
    }

    [Test]
    public void The_file_goes_with_the_fetch()
    {
        string id;
        using (var challenge = _folder.Create(AppName, Link)!)
        {
            id = challenge.Id;
        }

        _folder.Read(id, Link).ShouldBeNull();
    }

    [TestCase("../secret")]
    [TestCase("abc")]
    [TestCase("")]
    public void Only_an_id_of_the_fixed_form_is_read(string id) => _folder.Read(id, Link).ShouldBeNull();

    [Test]
    public void Only_a_plain_file_of_the_fixed_length_is_read()
    {
        using var challenge = _folder.Create(AppName, Link)!;
        var directory = Path.Combine(_root.FullName, "same-machine");
        var shortId = Id();
        File.WriteAllBytes(Path.Combine(directory, shortId), new byte[8]);
        var longId = Id();
        File.WriteAllBytes(Path.Combine(directory, longId), new byte[4096]);
        var folderId = Id();
        Directory.CreateDirectory(Path.Combine(directory, folderId));

        _folder.Read(shortId, Link).ShouldBeNull();
        _folder.Read(longId, Link).ShouldBeNull();
        _folder.Read(folderId, Link).ShouldBeNull();
    }

    [Test]
    public void Old_leftovers_of_this_app_are_removed_and_nothing_else()
    {
        var own = Leftover(AppName, TimeSpan.FromMinutes(30));
        var recent = Leftover(AppName, TimeSpan.FromSeconds(5));
        var foreign = Leftover("Another App", TimeSpan.FromMinutes(30));

        using var next = _folder.Create(AppName, Link);

        _folder.Read(own, Link).ShouldBeNull();
        _folder.Read(recent, Link).ShouldNotBeNull();
        _folder.Read(foreign, Link).ShouldNotBeNull();
    }

    [Test]
    public void A_folder_without_a_full_path_gives_neither_a_file_nor_a_secret()
    {
        var folder = new AppLinkSameMachineFolder(string.Empty);

        folder.Create(AppName, Link).ShouldBeNull();
        folder.Read(Id(), Link).ShouldBeNull();
    }

    [TestCase("http://127.0.0.1:11434/v1/", true)]
    [TestCase("http://localhost:11434/v1/", true)]
    [TestCase("http://[::1]:11434/v1/", true)]
    [TestCase("http://192.168.1.20:11434/v1/", false)]
    [TestCase("http://nas.local/v1/", false)]
    [TestCase("https://api.example.com/v1/", false)]
    [TestCase(null, false)]
    public void Only_loopback_is_this_computer(string? address, bool expected) =>
        AppLinkHostRule.IsThisMachine(address).ShouldBe(expected);

    [TestCase(false, "http://127.0.0.1:5999/", true)]
    [TestCase(true, "http://127.0.0.1:5999/", false)]
    [TestCase(false, "https://source.example.com/", false)]
    public void Only_an_app_outside_the_server_mode_asks_a_source_of_this_computer(bool server, string source, bool asks) =>
        AppLinkSameMachineRule.MayAsk(server, source).ShouldBe(asks);

    [TestCase(false, null, true)]
    [TestCase(true, null, false)]
    [TestCase(false, "X-Forwarded-For", false)]
    [TestCase(false, "Forwarded", false)]
    [TestCase(false, "X-Real-IP", false)]
    public void Only_a_direct_request_to_a_source_outside_the_server_mode_is_answered(bool server, string? header, bool answered)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        if (header is not null)
        {
            context.Request.Headers[header] = "192.0.2.7";
        }

        AppLinkSameMachineRule.MayAnswer(server, context).ShouldBe(answered);
    }

    [Test]
    public void A_request_from_another_computer_is_not_answered()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.7");

        AppLinkSameMachineRule.MayAnswer(serverMode: false, context).ShouldBeFalse();
    }

    [Test]
    public void The_proof_lets_loopback_travel_and_nothing_else_of_the_own_network()
    {
        var set = new SharedAiProviderSet
        {
            Providers =
            [
                FakeSharedProviders.Provider("loop", null, "http://127.0.0.1:11434/v1/", requiresApiKey: false),
                FakeSharedProviders.Provider("lan", null, "http://192.168.1.20:11434/v1/", requiresApiKey: false),
            ],
        };

        var content = AppLinkTravelRule.Select(set, allowKeyOverPlainHttp: false, includeThisMachine: true);

        content.Providers.ShouldHaveSingleItem().ProviderId.ShouldBe("loop");
        content.OnlyAtSource.ShouldBe(["lan name"]);
    }

    [Test]
    public void A_file_written_for_one_link_gives_no_secret_to_another()
    {
        using var challenge = _folder.Create(AppName, Link)!;

        _folder.Read(challenge.Id, Guid.NewGuid()).ShouldBeNull();
        _folder.Read(challenge.Id, Link).ShouldNotBeNull();
    }

    [Test]
    public void A_file_that_cannot_be_written_to_the_end_is_removed_again()
    {
        var directory = Path.Combine(_root.FullName, "same-machine");
        var folder = new AppLinkSameMachineFolder(directory, path => new FullDiskStream(File.Create(path)));

        folder.Create(AppName, Link).ShouldBeNull();

        Directory.GetFiles(directory).ShouldBeEmpty();
    }

    [Test]
    public void A_folder_that_is_a_link_is_not_used()
    {
        using var challenge = _folder.Create(AppName, Link)!;
        var alias = Path.Combine(_root.FullName, "alias");
        DirectoryLink.Create(alias, Path.Combine(_root.FullName, "same-machine"));
        var through = new AppLinkSameMachineFolder(alias);

        through.Read(challenge.Id, Link).ShouldBeNull();
        through.Create(AppName, Link).ShouldBeNull();

        Directory.Delete(alias);
    }

    [Test]
    public void A_file_that_is_a_link_is_not_read()
    {
        using var challenge = _folder.Create(AppName, Link)!;
        var directory = Path.Combine(_root.FullName, "same-machine");
        var alias = Id();
        try
        {
            File.CreateSymbolicLink(Path.Combine(directory, alias), Path.Combine(directory, challenge.Id));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Assert.Ignore("This account may not create symbolic links.");
        }

        _folder.Read(alias, Link).ShouldBeNull();
    }

    [Test]
    public void A_folder_others_may_enter_is_not_used()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Ignore("Unix file modes.");
            return;
        }

        using var challenge = _folder.Create(AppName, Link)!;
        var directory = Path.Combine(_root.FullName, "same-machine");
        File.SetUnixFileMode(directory, File.GetUnixFileMode(directory) | UnixFileMode.GroupRead);

        _folder.Read(challenge.Id, Link).ShouldBeNull();
        _folder.Create(AppName, Link).ShouldBeNull();
    }

    private string Leftover(string appName, TimeSpan age)
    {
        var challenge = _folder.Create(appName, Link)!;
        var path = Path.Combine(_root.FullName, "same-machine", challenge.Id);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow - age);
        return challenge.Id;
    }

    private static string Id() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
}
