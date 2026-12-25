// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography.X509Certificates;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.AppLink.SignIn;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// <c>--emergency-link revoke-all</c> is the one command without the key ring check (<see cref="CommandSwitches.VerbExceptions"/>): in
/// the server mode, with a wrong certificate and with an empty key folder, it ends links and sessions and writes no key, also when the
/// app's own session code asks Data Protection for one.
/// </summary>
[TestFixture]
[Category("Integration")]
[NonParallelizable]
public class EmergencyRevokeAllKeyRingTests
{
    private const string Purpose = "CogiArt.Common.Tests.EmergencyRevokeAll";

    private string _folder = null!;
    private string _ring = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"kc-revoke-all-keyring-{Guid.NewGuid():N}");
        _ring = Path.Combine(_folder, "ring");
        Directory.CreateDirectory(_ring);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [TestCase(false)]
    [TestCase(true)]
    public async Task The_library_sessions_and_links_end_and_no_key_is_written(bool emptyFolder)
    {
        await PrepareRingAsync(emptyFolder);
        await using var services = Services<SignInLinkedTestDbContext>(LinkedSide, collection =>
            collection.AddCogiArtCommonSignInLinked<SignInLinkedTestDbContext>());
        var session = await SeedLinksAsync(services);
        await WithContextAsync(services, async context =>
        {
            context.Add(new OwnerAccount
            {
                Id = 1, SignInAtHouse = true, CreatedUtc = DateTime.UtcNow, PasswordChangedUtc = DateTime.UtcNow,
            });
            context.Add(new OwnerSession
            {
                Id = session, OwnerId = 1, TokenHash = new string('a', 64), AuthMethod = OwnerAuthMethod.EmergencyLink,
                CreatedUtc = DateTime.UtcNow, LastSeenUtc = DateTime.UtcNow, AuthenticatedUtc = DateTime.UtcNow,
                IdleExpiresUtc = DateTime.UtcNow.AddHours(1), AbsoluteExpiresUtc = DateTime.UtcNow.AddHours(1),
            });
            await context.SaveChangesAsync();
        });
        var keys = KeyFolder();

        var (exitCode, error) = await RevokeAllAsync(services);

        exitCode.ShouldBe(KcOwnerCommandLine.SucceededExitCode, error);
        KeyFolder().ShouldBe(keys);
        await WithContextAsync(services, async context =>
        {
            (await context.Set<OwnerSession>().SingleAsync()).RevokedUtc.ShouldNotBeNull();
            (await context.Set<EmergencyLink>().SingleAsync(link => link.UsedUtc == null)).InvalidatedUtc.ShouldNotBeNull();
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task The_sessions_and_links_of_an_app_with_its_own_sessions_end_and_no_key_is_written(bool emptyFolder)
    {
        await PrepareRingAsync(emptyFolder);
        var app = new FakeAppSessions { AcceptsEmergencyLink = true };
        await using var services = AppSessionsServices(app);
        var session = await SeedLinksAsync(services);
        app.Rows.Add(new FakeAppSession(session, false, DateTime.UtcNow, DateTime.UtcNow.AddHours(1), emergency: true));
        var keys = KeyFolder();

        var (exitCode, error) = await RevokeAllAsync(services);

        exitCode.ShouldBe(KcOwnerCommandLine.SucceededExitCode, error);
        KeyFolder().ShouldBe(keys);
        app.Rows.ShouldHaveSingleItem().Ended.ShouldBeTrue();
        await WithContextAsync(services, async context =>
            (await context.Set<EmergencyLink>().ToListAsync()).ShouldAllBe(link => link.InvalidatedUtc != null));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task An_app_that_protects_something_on_ending_gets_no_key_and_the_command_fails(bool emptyFolder)
    {
        await PrepareRingAsync(emptyFolder);
        var app = new FakeAppSessions { AcceptsEmergencyLink = true };
        await using var services = AppSessionsServices(app);
        var session = await SeedLinksAsync(services);
        app.Rows.Add(new FakeAppSession(session, false, DateTime.UtcNow, DateTime.UtcNow.AddHours(1), emergency: true));
        var asked = false;
        app.OnEmergencyEnd = () =>
        {
            asked = true;
            services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Protect(Purpose);
        };
        var keys = KeyFolder();

        var (exitCode, error) = await RevokeAllAsync(services);

        asked.ShouldBeTrue();
        KeyFolder().ShouldBe(keys);
        exitCode.ShouldBe(KcOwnerCommandLine.FailedExitCode, error);
        error.ShouldStartWith("The command failed");
    }

    // The control of the test above: without the command the same call writes a key into the empty folder.
    [Test]
    public async Task Without_the_command_the_same_protection_writes_a_key()
    {
        await using var services = AppSessionsServices(new FakeAppSessions());
        var keys = KeyFolder();

        services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Protect(Purpose);

        KeyFolder().ShouldNotBe(keys);
    }

    // The limit of KcCommandKeyRingCheck.AllowNoNewKey: the framework has copied the setting once Data Protection is built.
    [Test]
    public async Task Data_protection_built_before_the_command_can_still_write_a_key()
    {
        var app = new FakeAppSessions { AcceptsEmergencyLink = true };
        await using var services = AppSessionsServices(app);
        var session = await SeedLinksAsync(services);
        app.Rows.Add(new FakeAppSession(session, false, DateTime.UtcNow, DateTime.UtcNow.AddHours(1), emergency: true));
        var protector = services.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);
        app.OnEmergencyEnd = () => protector.Protect(Purpose);
        var keys = KeyFolder();

        var (exitCode, error) = await RevokeAllAsync(services);

        exitCode.ShouldBe(KcOwnerCommandLine.SucceededExitCode, error);
        KeyFolder().ShouldNotBe(keys);
    }

    private static void LinkedSide(CogiArtCommonOptions options)
    {
        options.Llm.Enabled = true;
        options.Llm.SecretPurpose = "tests.llm.v1";
        options.AppLink.LinkedEnabled = true;
    }

    private ServiceProvider AppSessionsServices(FakeAppSessions app) =>
        Services<SignInOnlyTestDbContext>(
            options => options.AppLink.SignInOnlyEnabled = true,
            before: collection => collection.AddSingleton<ISignInAppSessions>(app).AddSingleton<IAppSessionRestriction>(app));

    private ServiceProvider Services<TContext>(
        Action<CogiArtCommonOptions> side, Action<IServiceCollection>? after = null, Action<IServiceCollection>? before = null)
        where TContext : DbContext
    {
        var services = new ServiceCollection().AddLogging();
        services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(_ring)).ProtectKeysWithCertificate(Certificate("wrong"));
        services.AddDbContext<TContext>(options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        before?.Invoke(services);
        services.AddCogiArtCommon<TContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Auth.Enabled = true;
            KcAuthOptionsTests.Valid(options.Auth);
            options.Auth.SetupCodeFile = Path.Combine(_folder, "setup-code.txt");
            options.Hosting.Mode = KcHostingMode.Server;
            options.Hosting.KeyRingPath = _ring;
            options.Hosting.PublicOrigin = "https://app.example.test";
            options.AppLink.SecretPurpose = "tests.app-link.v1";
            options.AppLink.AppName = "notes";
            side(options);
        });
        after?.Invoke(services);
        return services.BuildServiceProvider();
    }

    private async Task PrepareRingAsync(bool emptyFolder)
    {
        if (emptyFolder)
        {
            return;
        }

        var services = new ServiceCollection().AddLogging();
        services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(_ring)).ProtectKeysWithCertificate(Certificate("right"));
        await using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose).Protect(Purpose);
    }

    private X509Certificate2 Certificate(string name) =>
        TestKeyRingCertificate.Load(TestKeyRingCertificate.Write(Path.Combine(_folder, name)));

    /// <summary>A used link with its session and an open one.</summary>
    /// <returns>The id of the used link's session</returns>
    private static async Task<Guid> SeedLinksAsync(IServiceProvider services)
    {
        var session = Guid.NewGuid();
        var now = DateTime.UtcNow;
        await WithContextAsync(services, async context =>
        {
            context.Add(new EmergencyLink
            {
                Id = Guid.NewGuid(), ValueHash = new string('b', 64), CreatedUtc = now.AddMinutes(-1), ExpiresUtc = now.AddMinutes(9),
                UsedUtc = now, SessionId = session,
            });
            context.Add(new EmergencyLink
            {
                Id = Guid.NewGuid(), ValueHash = new string('c', 64), CreatedUtc = now, ExpiresUtc = now.AddMinutes(10),
            });
            await context.SaveChangesAsync();
        });
        return session;
    }

    private static async Task WithContextAsync(IServiceProvider services, Func<DbContext, Task> action)
    {
        await using var scope = services.CreateAsyncScope();
        DbContext context = scope.ServiceProvider.GetService<SignInLinkedTestDbContext>() is { } linked
            ? linked
            : scope.ServiceProvider.GetRequiredService<SignInOnlyTestDbContext>();
        await action(context);
    }

    private static async Task<(int ExitCode, string Error)> RevokeAllAsync(IServiceProvider services)
    {
        using var error = new StringWriter();
        var exitCode = await KcOwnerCommandLine.RunAsync(
            services, [KcOwnerCommandLine.EmergencyLinkSwitch, EmergencyLinkCommand.RevokeAllVerb], TextWriter.Null, error,
            outputIsTerminal: false);
        return (exitCode, error.ToString());
    }

    private List<string> KeyFolder() =>
        Directory.EnumerateFiles(_ring, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(file => Path.GetRelativePath(_ring, file) + "|" + Convert.ToBase64String(File.ReadAllBytes(file)))
            .ToList();
}
