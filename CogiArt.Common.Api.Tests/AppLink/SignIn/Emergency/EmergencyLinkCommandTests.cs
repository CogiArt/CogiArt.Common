// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Security.AccessControl;
using System.Security.Principal;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn.Emergency;

/// <summary>The command that gives an emergency link: where it writes it, when it refuses, and the page on this computer.</summary>
[TestFixture]
[Category("Integration")]
public sealed class EmergencyLinkCommandTests
{
    private string _folder = null!;
    private string _file = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _folder = Path.Combine(Path.GetTempPath(), "kc-emergency-" + Guid.NewGuid().ToString("N"));
        _file = Path.Combine(_folder, "open.html");
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void The_switch_is_an_owner_command() =>
        KcOwnerCommandLine.IsRequested([KcOwnerCommandLine.EmergencyLinkSwitch]).ShouldBeTrue();

    [Test]
    public async Task Into_a_pipe_or_a_file_nothing_is_created()
    {
        await using var app = await EmergencyLinkTestApp.StartAsync();

        var (exitCode, output, error) = await app.CommandAsync(terminal: false);

        exitCode.ShouldBe(EmergencyLinkCommand.UsageExitCode);
        output.ShouldBeEmpty();
        error.ShouldContain("terminal");
        (await app.LinksAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task An_app_that_signs_its_owner_in_itself_gives_no_link()
    {
        await using var app = await EmergencyLinkTestApp.StartAsync(atHouse: false);
        await app.Host.SetUpOwnerAsync();

        await ShouldRefuseAsync(app, EmergencyLinkCreation.NotAtHouse);
    }

    [Test]
    public async Task Without_an_owner_row_there_is_no_link()
    {
        await using var app = await EmergencyLinkTestApp.StartAsync(atHouse: false, atHouseBySetting: true);

        await ShouldRefuseAsync(app, EmergencyLinkCreation.NoOwner);
    }

    [Test]
    public async Task Without_a_return_origin_there_is_no_link()
    {
        await using var app = await EmergencyLinkTestApp.StartAsync(returnOrigin: null);

        await ShouldRefuseAsync(app, EmergencyLinkCreation.NoReturnOrigin);
    }

    private static async Task ShouldRefuseAsync(EmergencyLinkTestApp app, string reason)
    {
        var (exitCode, output, error) = await app.CommandAsync(terminal: true);

        exitCode.ShouldBe(EmergencyLinkCommand.NotPossibleExitCode);
        output.ShouldBeEmpty();
        error.ShouldContain(reason);
        (await app.LinksAsync()).ShouldBeEmpty();
    }

    [TestCase("--other")]
    [TestCase(EmergencyLinkCommand.RevokeAllVerb, "more")]
    public async Task Anything_else_gets_the_usage(params string[] arguments)
    {
        await using var app = await EmergencyLinkTestApp.StartAsync();

        var (exitCode, _, error) = await app.CommandAsync(terminal: true, arguments);

        exitCode.ShouldBe(EmergencyLinkCommand.UsageExitCode);
        error.ShouldContain("Usage:");
    }

    [Test]
    public async Task Revoke_all_ends_the_session_and_the_open_link_also_without_a_terminal()
    {
        await using var app = await EmergencyLinkTestApp.StartAsync();
        var cookie = await app.UseAsync(await app.CreateAsync());
        var open = await app.CreateAsync();

        var (exitCode, _, error) = await app.CommandAsync(terminal: false, EmergencyLinkCommand.RevokeAllVerb);

        exitCode.ShouldBe(KcOwnerCommandLine.SucceededExitCode, error);
        error.ShouldStartWith("2 ");
        (await app.IsSignedInAsync(cookie)).ShouldBeFalse();
        (await app.StatusOfAsync(open)).ShouldBe(HttpStatusCode.Conflict);
    }

    [Test]
    public async Task A_database_from_before_the_table_gets_its_own_exit_code()
    {
        await using var app = await EmergencyLinkTestApp.StartAsync();
        await app.ReadAsync(context => context.Database.ExecuteSqlRawAsync("ALTER TABLE emergency_link RENAME TO emergency_link_away"));
        try
        {
            (await app.CommandAsync(terminal: false, EmergencyLinkCommand.RevokeAllVerb)).ExitCode.ShouldBe(8);
            (await app.CommandAsync(terminal: true)).ExitCode.ShouldBe(8);
        }
        finally
        {
            await app.ReadAsync(context => context.Database.ExecuteSqlRawAsync("ALTER TABLE emergency_link_away RENAME TO emergency_link"));
        }
    }

    [Test]
    public async Task The_page_is_written_anew_for_this_account_alone_and_only_its_path_is_printed()
    {
        await using var app = await EmergencyLinkTestApp.StartAsync(file: _file);
        Directory.CreateDirectory(_folder);
        await File.WriteAllTextAsync(_file, "left by someone else");

        var (exitCode, output, error) = await app.CommandAsync(terminal: false, EmergencyLinkCommand.FileSwitch);

        exitCode.ShouldBe(KcOwnerCommandLine.SucceededExitCode, error);
        output.Trim().ShouldBe(_file);
        var page = await File.ReadAllTextAsync(_file);
        page.ShouldNotContain("left by someone else");
        page.ShouldContain($"url={EmergencyLinkTestApp.Origin}{EmergencyLinkRules.PagePath}{EmergencyLinkRules.Fragment}");
        var value = ValueOf(page);
        error.ShouldNotContain(value);
        ShouldBelongToThisAccountAlone(_file);

        (await app.StatusOfAsync(value)).ShouldBe(HttpStatusCode.NoContent);

        File.Exists(_file).ShouldBeFalse();
    }

    [Test]
    public async Task A_folder_another_account_may_write_to_gets_no_page()
    {
        await using var app = await EmergencyLinkTestApp.StartAsync(file: _file);
        var folder = Directory.CreateDirectory(_folder);
        if (OperatingSystem.IsWindows())
        {
            var security = folder.GetAccessControl();
            security.AddAccessRule(new FileSystemAccessRule(
                new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.CreateFiles, AccessControlType.Allow));
            folder.SetAccessControl(security);
        }
        else
        {
            folder.UnixFileMode |= UnixFileMode.OtherWrite;
        }

        var (exitCode, output, error) = await app.CommandAsync(terminal: false, EmergencyLinkCommand.FileSwitch);

        exitCode.ShouldBe(EmergencyLinkCommand.NotPossibleExitCode);
        output.ShouldBeEmpty();
        error.ShouldContain("folder");
        File.Exists(_file).ShouldBeFalse();
        (await app.LinksAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task The_page_goes_after_the_lifetime_of_the_link_and_at_the_next_start()
    {
        await using (var app = await EmergencyLinkTestApp.StartAsync(file: _file))
        {
            await app.CommandAsync(terminal: false, EmergencyLinkCommand.FileSwitch);
            var file = (EmergencyLinkFile)app.Host.App.Services.GetService(typeof(EmergencyLinkFile))!;
            file.Remove(onlyExpired: true);
            File.Exists(_file).ShouldBeTrue();
            app.Time.Advance(EmergencyLinkRules.LinkLifetime + SignInLimits.StatusInterval);
            await GoneAsync();
            await app.CommandAsync(terminal: false, EmergencyLinkCommand.FileSwitch);
            File.Exists(_file).ShouldBeTrue();
        }

        await using var restarted = await EmergencyLinkTestApp.StartAsync(file: _file);
        await GoneAsync();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Without_a_file_in_the_settings_or_on_a_server_no_page_is_written(bool server)
    {
        await using var app = await EmergencyLinkTestApp.StartAsync(file: server ? _file : null, serverMode: server);

        var (exitCode, output, _) = await app.CommandAsync(terminal: true, EmergencyLinkCommand.FileSwitch);

        exitCode.ShouldBe(EmergencyLinkCommand.UsageExitCode);
        output.ShouldBeEmpty();
        File.Exists(_file).ShouldBeFalse();
        (await app.LinksAsync()).ShouldBeEmpty();
    }

    private async Task GoneAsync()
    {
        for (var round = 0; round < 100 && File.Exists(_file); round++)
        {
            await Task.Delay(50);
        }

        File.Exists(_file).ShouldBeFalse();
    }

    private static string ValueOf(string page)
    {
        var start = page.IndexOf(EmergencyLinkRules.Fragment, StringComparison.Ordinal) + EmergencyLinkRules.Fragment.Length;
        return page[start..page.IndexOf('"', start)];
    }

    private static void ShouldBelongToThisAccountAlone(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.GetUnixFileMode(path).ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite);
            return;
        }

        var rule = new FileInfo(path).GetAccessControl().GetAccessRules(true, true, typeof(SecurityIdentifier))
            .Cast<FileSystemAccessRule>().ShouldHaveSingleItem();
        rule.IdentityReference.ShouldBe(WindowsIdentity.GetCurrent().User);
    }
}
