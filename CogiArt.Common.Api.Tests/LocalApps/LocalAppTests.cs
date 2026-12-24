// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Auth.Setup;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.LocalApps;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.LocalApps;

/// <summary>
/// The state file an app writes for the others of the same account, and <c>--setup-link --to-file</c> of the app that keeps the
/// password: the link only stands in the page, and there is none while another app has a password or its state is not known.
/// </summary>
[TestFixture]
public class LocalAppTests
{
    private const string Address = "http://127.0.0.1:5574";
    private const string OtherName = "notes";
    private const string OtherShown = "Notes";

    private string _root = null!;

    private string States => Path.Combine(_root, "apps");

    private string OwnState => Path.Combine(States, "home.json");

    private string OtherState => Path.Combine(States, OtherName + ".json");

    private string OtherData => Path.Combine(_root, "notes-data");

    private string Page => Path.Combine(_root, "house", "setup.html");

    private string CodeFile => Path.Combine(_root, "house", "setup-code.txt");

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _root = Path.Combine(Path.GetTempPath(), "kc-local-app-" + Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Test]
    public async Task The_state_follows_the_setup_and_the_reset()
    {
        await using var app = await StartAsync();
        HasOwner().ShouldBe(false);

        await SetUpOwnerAsync(app);
        HasOwner().ShouldBe(true);

        (await RunAsync(app, KcOwnerCommandLine.ResetSwitch, KcOwnerCommandLine.ConfirmSwitch)).ExitCode.ShouldBe(0);
        HasOwner().ShouldBe(false);
    }

    [Test]
    public async Task The_file_names_the_app_and_its_address_and_nothing_else()
    {
        await using var app = await StartAsync();

        using var state = JsonDocument.Parse(await File.ReadAllTextAsync(OwnState));

        state.RootElement.EnumerateObject().ToDictionary(field => field.Name, field => field.Value.ToString())
            .ShouldBe(new Dictionary<string, string> { ["version"] = "1", ["app"] = "home", ["address"] = Address, ["hasOwner"] = "False" }, ignoreOrder: true);
    }

    [Test]
    public async Task An_owner_who_signs_in_at_the_house_is_none_with_a_password_here()
    {
        await using var app = await StartAsync();
        await SetUpOwnerAsync(app);
        await using (var scope = app.App.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<CogiArt.Common.Api.Auth.Accounts.IOwnerAccountRepository>()
                .MarkSignInAtHouseAsync(DateTime.UtcNow);
        }

        await app.App.Services.GetRequiredService<LocalAppStateFile>().RefreshAsync();

        HasOwner().ShouldBe(false);
    }

    [Test]
    public async Task An_owner_that_cannot_be_read_takes_the_file_away()
    {
        await using var app = await StartAsync();
        await RenameOwnersAsync(app, "owner_account", "owner_account_aside");
        try
        {
            await app.App.Services.GetRequiredService<LocalAppStateFile>().RefreshAsync();
        }
        finally
        {
            await RenameOwnersAsync(app, "owner_account_aside", "owner_account");
        }

        File.Exists(OwnState).ShouldBeFalse();
    }

    [Test]
    public async Task On_a_server_there_is_neither_a_state_nor_a_page()
    {
        await using var app = await StartAsync(server: true);

        File.Exists(OwnState).ShouldBeFalse();
        (await RunAsync(app, KcOwnerCommandLine.SetupLinkSwitch, SetupLinkCommand.FileSwitch)).ExitCode.ShouldBe(SetupLinkCommand.UsageExitCode);
        File.Exists(Page).ShouldBeFalse();
    }

    [Test]
    public async Task The_link_stands_in_the_page_only_and_the_page_goes_with_the_setup()
    {
        await using var app = await StartAsync();

        var (exitCode, output, error) = await RunAsync(app, KcOwnerCommandLine.SetupLinkSwitch, SetupLinkCommand.FileSwitch);

        exitCode.ShouldBe(0, error);
        output.Trim().ShouldBe(Page);
        var code = SetupCodeFile.ReadCode(CodeFile)!;
        (output + error).ShouldNotContain(code);
        (await File.ReadAllTextAsync(Page)).ShouldContain($"url={Address}/setup#code={code}");

        await SetUpOwnerAsync(app);

        File.Exists(Page).ShouldBeFalse();
    }

    [Test]
    public async Task The_page_goes_at_the_next_start()
    {
        await using (var app = await StartAsync())
        {
            (await RunAsync(app, KcOwnerCommandLine.SetupLinkSwitch, SetupLinkCommand.FileSwitch)).ExitCode.ShouldBe(0);
            File.Exists(Page).ShouldBeTrue();
        }

        await using var restarted = await StartAsync();

        File.Exists(Page).ShouldBeFalse();
    }

    [Test]
    public async Task With_a_page_the_link_alone_goes_to_a_terminal_only()
    {
        await using var app = await StartAsync();

        var (piped, output, _) = await RunAsync(app, KcOwnerCommandLine.SetupLinkSwitch);
        var (shown, link, _) = await RunAsync(app, terminal: true, KcOwnerCommandLine.SetupLinkSwitch);

        piped.ShouldBe(SetupLinkCommand.UsageExitCode);
        output.ShouldBeEmpty();
        shown.ShouldBe(0);
        link.ShouldStartWith(Address + "/setup#code=");
    }

    [Test]
    public async Task A_folder_another_account_may_write_to_gets_no_page()
    {
        await using var app = await StartAsync();
        OpenToOthers(Path.GetDirectoryName(Page)!);

        var (exitCode, output, _) = await RunAsync(app, KcOwnerCommandLine.SetupLinkSwitch, SetupLinkCommand.FileSwitch);

        exitCode.ShouldBe(SetupLinkCommand.NotPossibleExitCode);
        output.ShouldBeEmpty();
        File.Exists(Page).ShouldBeFalse();
    }

    [TestCase("--other")]
    [TestCase(SetupLinkCommand.FileSwitch, SetupLinkCommand.FileSwitch)]
    public async Task Anything_else_gets_the_usage(params string[] arguments)
    {
        await using var app = await StartAsync();

        (await RunAsync(app, [KcOwnerCommandLine.SetupLinkSwitch, .. arguments])).ExitCode.ShouldBe(SetupLinkCommand.UsageExitCode);
    }

    [TestCase(null, false, null)]
    [TestCase("""{"version":1,"app":"notes","address":"http://127.0.0.1:5100","hasOwner":false}""", true, null)]
    [TestCase("""{"version":1,"app":"notes","address":"http://127.0.0.1:5100","hasOwner":true}""", true, "already has your password")]
    [TestCase(null, true, "not known")]
    [TestCase("not json", true, "not known")]
    [TestCase("", false, "not known")]
    [TestCase("null", false, "not known")]
    [TestCase("""{"version":2,"app":"notes","address":"http://127.0.0.1:5100","hasOwner":false}""", true, "not known")]
    [TestCase("""{"version":1,"app":"notes","address":"http://127.0.0.1:5100"}""", true, "not known")]
    [TestCase("""{"version":1,"app":"calendar","address":"http://127.0.0.1:5100","hasOwner":false}""", true, "not known")]
    public async Task What_the_other_app_says_decides(string? state, bool hasData, string? refusal)
    {
        await using var app = await StartAsync();
        if (state is not null)
        {
            await File.WriteAllTextAsync(OtherState, state);
        }

        if (hasData)
        {
            Directory.CreateDirectory(OtherData);
        }

        var (exitCode, output, error) = await RunAsync(app, KcOwnerCommandLine.SetupLinkSwitch, SetupLinkCommand.FileSwitch);

        File.Exists(Page).ShouldBe(refusal is null);
        exitCode.ShouldBe(refusal is null ? 0 : SetupLinkCommand.NotPossibleExitCode, error);
        if (refusal is not null)
        {
            output.ShouldBeEmpty();
            error.ShouldContain(refusal);
            error.ShouldContain(OtherShown);
            (await RunAsync(app, KcOwnerCommandLine.SetupLinkSwitch, SetupLinkCommand.FileSwitch, SetupLinkCommand.AnywaySwitch)).ExitCode.ShouldBe(0);
        }
    }

    [TestCase("true", SetupLinkCommand.NotPossibleExitCode)]
    [TestCase("false", 0)]
    public async Task An_app_that_runs_as_a_service_is_asked_in_the_folder_of_its_installer(string hasOwner, int expected)
    {
        var folder = Path.Combine(_root, "service-state");
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory(OtherData);
        await File.WriteAllTextAsync(
            Path.Combine(folder, OtherName + ".json"), $$"""{"version":1,"app":"notes","address":"http://127.0.0.1:5100","hasOwner":{{hasOwner}}}""");
        await using var app = await StartAsync(otherStateFolder: folder);

        (await RunAsync(app, KcOwnerCommandLine.SetupLinkSwitch, SetupLinkCommand.FileSwitch)).ExitCode.ShouldBe(expected);
    }

    [Test]
    public async Task A_state_folder_another_account_may_write_to_says_nothing()
    {
        await using var app = await StartAsync();
        await File.WriteAllTextAsync(OtherState, """{"version":1,"app":"notes","address":"http://127.0.0.1:5100","hasOwner":false}""");
        OpenToOthers(States);

        (await RunAsync(app, KcOwnerCommandLine.SetupLinkSwitch, SetupLinkCommand.FileSwitch)).Error.ShouldContain("not known");

        await app.App.Services.GetRequiredService<LocalAppStateFile>().RefreshAsync();
        File.Exists(OwnState).ShouldBeFalse();
    }

    [Test]
    public async Task A_state_folder_that_cannot_be_read_has_a_sentence_of_its_own()
    {
        await using var app = await StartAsync();
        var give = Shut(States);
        try
        {
            var (exitCode, _, error) = await RunAsync(app, KcOwnerCommandLine.SetupLinkSwitch, SetupLinkCommand.FileSwitch);

            exitCode.ShouldBe(SetupLinkCommand.NotPossibleExitCode);
            error.ShouldContain("cannot be read");
            error.ShouldNotContain(States);
        }
        finally
        {
            give();
        }
    }

    /// <returns>Opens the folder again</returns>
    private static Action Shut(string folder)
    {
        if (!OperatingSystem.IsWindows())
        {
            var mode = File.GetUnixFileMode(folder);
            File.SetUnixFileMode(folder, UnixFileMode.None);
            return () => File.SetUnixFileMode(folder, mode);
        }

        var info = new DirectoryInfo(folder);
        var rule = new FileSystemAccessRule(
            WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny);
        var rights = info.GetAccessControl();
        rights.AddAccessRule(rule);
        info.SetAccessControl(rights);
        return () =>
        {
            rights.RemoveAccessRule(rule);
            info.SetAccessControl(rights);
        };
    }

    [TestCase("Home", Address, null, KcLocalAppOptions.InvalidNameMessage)]
    [TestCase("../home", Address, null, KcLocalAppOptions.InvalidNameMessage)]
    [TestCase("home", null, null, KcLocalAppOptions.InvalidAddressMessage)]
    [TestCase("home", "https://app.example.test", null, KcLocalAppOptions.InvalidAddressMessage)]
    [TestCase("home", Address, "http://localhost:5574", KcLocalAppOptions.TwoAddressesMessage)]
    [TestCase("home", Address, null, KcLocalAppOptions.MissingOwnerMessage)]
    public void Settings_that_do_not_fit_stop_the_start(string name, string? address, string? returnOrigin, string message)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddDbContext<AuthOnlyTestDbContext>();
        services.AddCogiArtCommon<AuthOnlyTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.LocalApp.Name = name;
            options.LocalApp.Address = address;
            options.AppLink.ReturnOrigin = returnOrigin;
        });
        using var provider = services.BuildServiceProvider();

        Should.Throw<OptionsValidationException>(() => provider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value)
            .Failures.ShouldContain(message);
    }

    private Task<AuthTestHost> StartAsync(bool server = false, string? otherStateFolder = null) =>
        AuthTestHost.StartAsync<AuthOnlyTestDbContext>(
            auth =>
            {
                auth.RequireSetupCode = true;
                auth.SetupCodeFile = CodeFile;
            },
            serverMode: server,
            common: options =>
            {
                if (server)
                {
                    options.Hosting.Mode = KcHostingMode.Server;
                    options.Hosting.PublicOrigin = "https://app.example.test";
                }

                options.LocalApp.Name = "home";
                options.LocalApp.Address = Address;
                options.LocalApp.StateFolder = States;
                options.LocalApp.SetupLinkFile = Page;
                options.LocalApp.KnownApps = [new KcLocalKnownApp(OtherName, OtherShown, OtherData, otherStateFolder)];
            });

    private async Task SetUpOwnerAsync(AuthTestHost app)
    {
        using var response = await app.PostAsync("/api/session/setup", new { password = AuthTestHost.Password, setupCode = SetupCodeFile.ReadCode(CodeFile) });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static Task<(int ExitCode, string Output, string Error)> RunAsync(AuthTestHost app, params string[] arguments) =>
        RunAsync(app, terminal: false, arguments);

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(AuthTestHost app, bool terminal, params string[] arguments)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exitCode = await KcOwnerCommandLine.RunAsync(app.App.Services, arguments, output, error, terminal);
        return (exitCode, output.ToString(), error.ToString());
    }

    private bool? HasOwner()
    {
        using var state = JsonDocument.Parse(File.ReadAllText(OwnState));
        return state.RootElement.GetProperty("hasOwner").GetBoolean();
    }

    private static async Task RenameOwnersAsync(AuthTestHost app, string from, string to)
    {
        await using var scope = app.App.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AuthOnlyTestDbContext>().Database.ExecuteSqlRawAsync("ALTER TABLE " + from + " RENAME TO " + to);
    }

    private static void OpenToOthers(string path)
    {
        var folder = Directory.CreateDirectory(path);
        if (!OperatingSystem.IsWindows())
        {
            folder.UnixFileMode |= UnixFileMode.OtherWrite;
            return;
        }

        var security = folder.GetAccessControl();
        security.AddAccessRule(new FileSystemAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.CreateFiles, AccessControlType.Allow));
        folder.SetAccessControl(security);
    }
}
