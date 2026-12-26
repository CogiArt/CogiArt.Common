// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.SignIn.Source;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Tests.AppLink.SignIn;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>
/// The waiting link code of a source with the library's sessions: it is stored only while the session that asks for it holds, and it
/// goes with every change that raises the owner's credential version and when a single session is ended on purpose.
/// </summary>
[TestFixture]
[NonParallelizable]
[Category("Integration")]
public sealed class AppLinkWaitingCodeTests
{
    private const string NewPassword = "another horse battery";
    private const string PairedOrigin = "http://127.0.0.1:5100";
    private const string CodesLeft = "the waiting link codes could not be deleted";
    private const string CodesPath = "/" + AppLinkRoutes.Codes;
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(20);

    private readonly FakeSharedProviders _providers = new();
    private LogCapture _logs = null!;
    private ManualTimeProvider _time = null!;
    private AuthTestHost _host = null!;
    private string _cookie = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _providers.WhileCreating = null;
        _time = new ManualTimeProvider(DateTimeOffset.UtcNow);
        _logs = new LogCapture();
        _host = await AuthTestHost.StartAsync<SignInAuthSourceTestDbContext>(
            time: _time,
            logs: _logs,
            common: options =>
            {
                options.AppLink.SourceEnabled = true;
                AppLinkSourceHost.Valid(options.AppLink);
            },
            services: services =>
            {
                services.AddSingleton<ISharedAiProviderReader>(_providers);
                services.AddSingleton<IAppLinkEvents>(new FakeAppLinkEvents());
                services.AddCogiArtCommonSignInSource<SignInAuthSourceTestDbContext>();
            },
            map: app => app.MapCogiArtCommonAppLinkSource(
                KcAuthOptions.DefaultSchemeName, KcAppLinkFreshSignIn.LibraryAuth, (_, _) => { }));
        _cookie = await _host.SetUpOwnerAsync();
    }

    [TearDown]
    public ValueTask TearDown() => _host.DisposeAsync();

    [Test]
    public async Task A_session_that_holds_gets_its_code()
    {
        using var created = await CreateCodeAsync();

        created.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await StatesAsync()).ShouldBe([AppLinkClientState.Waiting]);
    }

    [Test]
    public async Task Signing_out_everywhere_between_reading_and_storing_leaves_no_code()
    {
        _providers.WhileCreating = SignOutEverywhereAsync;

        using var created = await CreateCodeAsync();

        created.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await StatesAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task Signing_out_this_session_between_reading_and_storing_leaves_no_code()
    {
        var session = await SessionIdAsync();
        _providers.WhileCreating = () => WithAsync<IOwnerSessionRepository>(
            async sessions => (await sessions.RevokeAsync(session, Now())).ShouldBeTrue());

        using var created = await CreateCodeAsync();

        created.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await StatesAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_password_change_in_another_session_between_reading_and_storing_leaves_no_code()
    {
        var first = await SessionIdAsync();
        await _host.SignInAsync();
        var other = await SessionIdAsync(except: first);
        _providers.WhileCreating = () => ChangePasswordAsync(other);

        using var created = await CreateCodeAsync();

        created.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await StatesAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_password_change_in_the_same_session_between_reading_and_storing_leaves_no_code()
    {
        var session = await SessionIdAsync();
        _providers.WhileCreating = () => ChangePasswordAsync(session);

        using var created = await CreateCodeAsync();

        created.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString().ShouldBe("access-data-moved");
        (await StatesAsync()).ShouldBeEmpty();

        _providers.WhileCreating = null;
        using var again = await CreateCodeAsync();
        again.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_code_waits_for_a_sign_out_under_way_and_is_not_stored_after_it()
    {
        await using var context = TestDatabase.CreateAuthContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Database.SqlQueryRaw<string>(AuthTables.OwnerRowLockSql, 1).ToListAsync();
        var creating = CreateCodeAsync();
        await WaitForWaiterAsync();
        await new OwnerSessionRepository<AuthTestDbContext>(context).RevokeOthersAsync(null, Now());
        await transaction.CommitAsync();

        using var created = await creating;

        created.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await StatesAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_refused_code_leaves_the_one_that_waits()
    {
        await OfferByRootAsync();
        // Straight in the table: ending the session the usual way would delete the code itself.
        _providers.WhileCreating = async () =>
        {
            await using var context = TestDatabase.CreateAuthContext();
            await context.Set<OwnerSession>().ExecuteUpdateAsync(set => set.SetProperty(session => session.RevokedUtc, Now()));
        };

        using var created = await CreateCodeAsync();

        created.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await WaitingByRootAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Root_offers_a_code_without_any_session()
    {
        await SignOutEverywhereAsync();

        await OfferByRootAsync();

        (await WaitingByRootAsync()).ShouldBe(1);
    }

    [Test]
    public async Task Every_change_that_raises_the_number_ends_the_waiting_code_and_keeps_the_connected_app(
        [Values] CredentialChange change, [Values] bool byRoot)
    {
        var session = await SessionIdAsync();
        if (change is CredentialChange.AuthenticatorRemoved or CredentialChange.NewRecoveryCodes)
        {
            await EnrolAsync(session);
        }

        var connected = await AddConnectedAppAsync();
        await PutCodeAsync(byRoot);
        (await StatesAsync()).ShouldBe([AppLinkClientState.Waiting, AppLinkClientState.Active], ignoreOrder: true);
        var before = await NumberAsync();

        await ApplyAsync(change, session);

        (await NumberAsync()).ShouldBe(before + 1);
        await using var context = TestDatabase.CreateAppLinkSourceContext();
        var left = await context.Set<AppLinkClient>().AsNoTracking().SingleAsync();
        left.Id.ShouldBe(connected.Id);
        left.State.ShouldBe(AppLinkClientState.Active);
        left.TokenHash.ShouldBe(connected.TokenHash);
        left.ProtectedLinkKey.ShouldBe(connected.ProtectedLinkKey);
        left.RevokedUtc.ShouldBeNull();
    }

    [Test]
    public async Task The_end_of_one_session_ends_the_waiting_code_and_keeps_the_connected_app_and_the_number(
        [Values] SingleSessionEnd end, [Values] bool byRoot)
    {
        var session = await SessionIdAsync();
        var connected = await AddConnectedAppAsync();
        await PutCodeAsync(byRoot);
        (await StatesAsync()).ShouldBe([AppLinkClientState.Waiting, AppLinkClientState.Active], ignoreOrder: true);
        var before = await NumberAsync();

        await EndOneAsync(end, session);

        (await IsRevokedAsync(session)).ShouldBeTrue();
        (await NumberAsync()).ShouldBe(before);
        await using var context = TestDatabase.CreateAppLinkSourceContext();
        var left = await context.Set<AppLinkClient>().AsNoTracking().SingleAsync();
        left.Id.ShouldBe(connected.Id);
        left.State.ShouldBe(AppLinkClientState.Active);
        left.TokenHash.ShouldBe(connected.TokenHash);
        left.RevokedUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_sign_in_on_a_second_device_keeps_the_waiting_code()
    {
        var session = await SessionIdAsync();
        await PutCodeAsync(byRoot: false);

        await _host.SignInAsync();

        (await IsRevokedAsync(session)).ShouldBeFalse();
        (await StatesAsync()).ShouldBe([AppLinkClientState.Waiting]);
    }

    [Test]
    public async Task A_sign_in_that_replaces_the_session_keeps_the_waiting_code()
    {
        var session = await SessionIdAsync();
        await PutCodeAsync(byRoot: false);

        using var replaced = await _host.PostAsync("/" + AuthRoutes.Login, new { password = AuthTestHost.Password }, _cookie);

        replaced.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await IsRevokedAsync(session)).ShouldBeTrue();
        (await StatesAsync()).ShouldBe([AppLinkClientState.Waiting]);
    }

    [Test]
    public async Task A_sign_in_that_pushes_out_the_session_keeps_the_waiting_code()
    {
        var session = await SessionIdAsync();
        await PutCodeAsync(byRoot: false);

        await WithAsync<IOwnerSessionRepository>(async sessions =>
            (await sessions.AddAsync(NewSession(), await NumberAsync(), maxActive: 1, replacedSessionId: null)).ShouldBeTrue());

        (await IsRevokedAsync(session)).ShouldBeTrue();
        (await StatesAsync()).ShouldBe([AppLinkClientState.Waiting]);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_sign_in_with_a_recovery_code_deletes_the_waiting_code_and_keeps_connected_apps(bool byRoot)
    {
        var connected = await AddConnectedAppAsync();
        await PutCodeAsync(byRoot);
        var recoveryCode = await AddRecoveryCodeAsync();

        (await SignInWithRecoveryCodeAsync(recoveryCode)).ShouldBeTrue();

        await using var context = TestDatabase.CreateAppLinkSourceContext();
        var left = await context.Set<AppLinkClient>().AsNoTracking().SingleAsync();
        left.Id.ShouldBe(connected.Id);
        left.State.ShouldBe(AppLinkClientState.Active);
    }

    [Test]
    public async Task A_recovery_code_that_was_used_meanwhile_keeps_the_waiting_code()
    {
        var session = await SessionIdAsync();
        await PutCodeAsync(byRoot: false);

        (await SignInWithRecoveryCodeAsync(Guid.NewGuid())).ShouldBeFalse();

        (await IsRevokedAsync(session)).ShouldBeFalse();
        (await StatesAsync()).ShouldBe([AppLinkClientState.Waiting]);
    }

    [Test]
    public async Task Signing_out_before_the_code_is_stored_leaves_no_code()
    {
        _providers.WhileCreating = SignOutAsync;

        using var created = await CreateCodeAsync();

        created.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await StatesAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task Signing_out_while_the_code_is_being_stored_waits_for_it_and_deletes_it()
    {
        var session = await SessionIdAsync();
        var number = await NumberAsync();
        var signingOut = Task.CompletedTask;
        await using (var scope = _host.App.Services.CreateAsyncScope())
        {
            var clients = scope.ServiceProvider.GetRequiredService<IAppLinkClientRepository>();
            var stored = await scope.ServiceProvider.GetRequiredService<IOwnerSessionWrite>().StoreAsync(session, number, async () =>
            {
                await clients.ReplaceWaitingAsync(WaitingCode(), CancellationToken.None);
                signingOut = SignOutAsync();
                await WaitForWaiterAsync();
            });
            stored.ShouldBeTrue();
        }

        await signingOut;

        (await IsRevokedAsync(session)).ShouldBeTrue();
        (await StatesAsync()).ShouldBeEmpty();
        _logs.Messages.ShouldNotContain(message => message.Contains(CodesLeft));
    }

    [Test]
    public async Task Signing_out_works_while_the_owner_row_stays_locked()
    {
        var session = await SessionIdAsync();
        await PutCodeAsync(byRoot: false);
        await using var context = TestDatabase.CreateAuthContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Database.SqlQueryRaw<string>(AuthTables.OwnerRowLockSql, 1).ToListAsync();

        await SignOutAsync().WaitAsync(WaitLimit);

        (await IsRevokedAsync(session)).ShouldBeTrue();
        (await StatesAsync()).ShouldBe([AppLinkClientState.Waiting]);
        _logs.Messages.ShouldContain(message => message.Contains(CodesLeft));
    }

    [Test]
    public async Task A_session_revoked_in_a_transaction_of_the_caller_comes_back_with_its_code_when_that_is_rolled_back()
    {
        var session = await SessionIdAsync();
        await PutCodeAsync(byRoot: false);
        await using (var scope = _host.App.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<SignInAuthSourceTestDbContext>();
            await using var transaction = await context.Database.BeginTransactionAsync();
            (await scope.ServiceProvider.GetRequiredService<IOwnerSessionRepository>().RevokeAsync(session, Now())).ShouldBeTrue();
            (await context.Set<AppLinkClient>().CountAsync()).ShouldBe(0);
            await transaction.RollbackAsync();
        }

        (await IsRevokedAsync(session)).ShouldBeFalse();
        (await StatesAsync()).ShouldBe([AppLinkClientState.Waiting]);
    }

    [Test]
    public async Task An_app_that_is_no_source_signs_out_without_the_table()
    {
        await _host.DisposeAsync();
        await TestDatabase.ResetAsync();
        _logs = new LogCapture();
        _host = await AuthTestHost.StartAsync(time: _time, logs: _logs);
        _cookie = await _host.SetUpOwnerAsync();
        var session = await SessionIdAsync();
        await using var context = TestDatabase.CreateAppLinkSourceContext();
        await context.Database.ExecuteSqlRawAsync("ALTER TABLE app_link_client RENAME TO app_link_client_aside");
        try
        {
            await SignOutAsync();
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync("ALTER TABLE app_link_client_aside RENAME TO app_link_client");
        }

        (await IsRevokedAsync(session)).ShouldBeTrue();
        _logs.Messages.ShouldNotContain(message => message.Contains(CodesLeft));
    }

    [Test]
    public async Task An_app_that_is_no_source_changes_its_password_without_the_table()
    {
        await _host.DisposeAsync();
        await TestDatabase.ResetAsync();
        _host = await AuthTestHost.StartAsync(time: _time);
        var cookie = await _host.SetUpOwnerAsync();
        await using var context = TestDatabase.CreateAppLinkSourceContext();
        await context.Database.ExecuteSqlRawAsync("ALTER TABLE app_link_client RENAME TO app_link_client_aside");
        try
        {
            using var changed = await _host.PostAsync(
                "/" + AuthRoutes.Password, new { currentPassword = AuthTestHost.Password, newPassword = NewPassword }, cookie);

            changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync("ALTER TABLE app_link_client_aside RENAME TO app_link_client");
        }
    }

    private async Task EndOneAsync(SingleSessionEnd end, Guid session)
    {
        switch (end)
        {
            case SingleSessionEnd.SignedOut:
                await SignOutAsync();
                break;
            case SingleSessionEnd.EndedFromLinkedApp:
                await WithAsync<ISignInSourceSessions>(sessions => sessions.EndAsync(session.ToString("N"), CancellationToken.None));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(end));
        }
    }

    private async Task SignOutAsync()
    {
        using var signedOut = await _host.PostAsync("/" + AuthRoutes.Logout, cookie: _cookie);
        signedOut.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private OwnerSession NewSession() => new()
    {
        Id = Guid.NewGuid(), OwnerId = 1, TokenHash = new string('b', 64), AuthMethod = OwnerAuthMethod.Password, CreatedUtc = Now(),
        LastSeenUtc = Now(), AuthenticatedUtc = Now(), IdleExpiresUtc = Now().AddHours(1), AbsoluteExpiresUtc = Now().AddDays(1),
    };

    private AppLinkClient WaitingCode() => new()
    {
        Id = Guid.NewGuid(), State = AppLinkClientState.Waiting, CreatedUtc = Now(), AllowedSections = "ai-providers",
        CodeHash = new string('c', 64), ProtectedCodeSecret = "secret", CodeExpiresUtc = Now().AddMinutes(10),
    };

    private async Task ApplyAsync(CredentialChange change, Guid session)
    {
        switch (change)
        {
            case CredentialChange.SignedOutEverywhere:
                await SignOutEverywhereAsync();
                break;
            case CredentialChange.OtherSessionsEnded:
                await WithAsync<IOwnerSessionRepository>(sessions => sessions.RevokeOthersAsync(session, Now()));
                break;
            case CredentialChange.SignedOutEverywhereAtHouse:
                await using (var full = new FullTestDbContext(
                    new DbContextOptionsBuilder<FullTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options))
                {
                    await new SignInLinkedRepository<FullTestDbContext>(full).EndOpenedUntilAsync(Now().AddMinutes(1), Now());
                }

                break;
            case CredentialChange.NewPassword:
                await ChangePasswordAsync(session);
                break;
            case CredentialChange.AuthenticatorSetUp:
                await EnrolAsync(session);
                break;
            case CredentialChange.AuthenticatorRemoved:
                var enrolled = await NumberAsync();
                await WithAsync<IOwnerSecondFactorRepository>(
                    async factors => (await factors.DisableTotpAsync(enrolled, Now(), session)).ShouldBeTrue());
                break;
            case CredentialChange.NewRecoveryCodes:
                var current = await NumberAsync();
                await WithAsync<IOwnerSecondFactorRepository>(
                    async factors => (await factors.ReplaceRecoveryCodesAsync(current, [], Now(), session)).ShouldBeTrue());
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(change));
        }
    }

    private Task SignOutEverywhereAsync() => WithAsync<ISignInSourceSessions>(
        sessions => ((KcOwnerSignInSessions<SignInAuthSourceTestDbContext>)sessions).SignOutEverywhereAsync(CancellationToken.None));

    private async Task ChangePasswordAsync(Guid keptSession)
    {
        var number = await NumberAsync();
        await WithAsync<IOwnerAccountRepository>(
            async owners => (await owners.SavePasswordAsync(number, "new hash", Now(), keptSession)).ShouldBeTrue());
    }

    private async Task EnrolAsync(Guid session)
    {
        var number = await NumberAsync();
        await WithAsync<IOwnerSecondFactorRepository>(
            async factors => (await factors.EnableTotpAsync(number, "protected", 1, Now(), [], session)).ShouldBeTrue());
    }

    private async Task PutCodeAsync(bool byRoot)
    {
        if (byRoot)
        {
            await OfferByRootAsync();
            return;
        }

        using var created = await CreateCodeAsync();
        created.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task<Guid> AddRecoveryCodeAsync()
    {
        var code = new OwnerRecoveryCode { Id = Guid.NewGuid(), OwnerId = 1, CodeHash = "hash" };
        await using var context = TestDatabase.CreateAuthContext();
        context.Add(code);
        await context.SaveChangesAsync();
        return code.Id;
    }

    private async Task<bool> SignInWithRecoveryCodeAsync(Guid recoveryCodeId)
    {
        var number = await NumberAsync();
        var opened = false;
        await WithAsync<IOwnerSessionRepository>(async sessions => opened = await sessions.AddAsync(
            NewSession(), number, OwnerSessionDefaults.MaxActive, replacedSessionId: null, recoveryCodeId: recoveryCodeId));
        return opened;
    }

    private Task OfferByRootAsync() => WithAsync<AppLinkSourceService>(
        async source => (await source.OfferPairingAsync(LinkedAppProbe.AppName, PairedOrigin, CancellationToken.None))
            .Outcome.ShouldBe(AppLinkPairingOfferOutcome.Created));

    private Task<HttpResponseMessage> CreateCodeAsync() => _host.PostAsync(CodesPath, cookie: _cookie);

    private async Task WithAsync<TService>(Func<TService, Task> use)
        where TService : notnull
    {
        await using var scope = _host.App.Services.CreateAsyncScope();
        await use(scope.ServiceProvider.GetRequiredService<TService>());
    }

    private DateTime Now() => _time.GetUtcNow().UtcDateTime;

    private static async Task<AppLinkClient> AddConnectedAppAsync()
    {
        var client = new AppLinkClient
        {
            Id = Guid.NewGuid(), State = AppLinkClientState.Active, Label = LinkedAppProbe.AppName, CreatedUtc = DateTime.UtcNow,
            AllowedSections = "ai-providers", ProtectedLinkKey = "key", TokenHash = new string('a', 64),
        };
        await using var context = TestDatabase.CreateAppLinkSourceContext();
        context.Add(client);
        await context.SaveChangesAsync();
        return client;
    }

    private static async Task<List<AppLinkClientState>> StatesAsync()
    {
        await using var context = TestDatabase.CreateAppLinkSourceContext();
        return await context.Set<AppLinkClient>().Select(client => client.State).ToListAsync();
    }

    private static async Task<int> WaitingByRootAsync()
    {
        await using var context = TestDatabase.CreateAppLinkSourceContext();
        return await context.Set<AppLinkClient>().CountAsync(client => client.State == AppLinkClientState.Waiting && client.PairedByRoot);
    }

    private static async Task<Guid> SessionIdAsync(Guid? except = null)
    {
        await using var context = TestDatabase.CreateAuthContext();
        return await context.Set<OwnerSession>().Where(session => session.Id != except).Select(session => session.Id).SingleAsync();
    }

    private static async Task<bool> IsRevokedAsync(Guid id)
    {
        await using var context = TestDatabase.CreateAuthContext();
        return await context.Set<OwnerSession>().Where(session => session.Id == id).Select(session => session.RevokedUtc != null).SingleAsync();
    }

    private static async Task<long> NumberAsync()
    {
        await using var context = TestDatabase.CreateAuthContext();
        return await context.Set<OwnerAccount>().Select(owner => owner.CredentialVersion).SingleAsync();
    }

    private static async Task WaitForWaiterAsync()
    {
        await using var context = TestDatabase.CreateAuthContext();
        var watch = Stopwatch.StartNew();
        while (await context.Database.SqlQueryRaw<int>(
                   "SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
                   .SingleAsync() == 0)
        {
            watch.Elapsed.ShouldBeLessThan(WaitLimit, "No request waits for the owner row.");
            await Task.Delay(20);
        }
    }
}
