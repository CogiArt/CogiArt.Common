// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient.Endpoints;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.Tests.Devices;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.McpClient;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// An access that outlives its session is stored only while the session that asks for it and the owner's credential version hold, so a
/// request already under way leaves nothing behind an owner reset. What is already stored stays valid after a sign-out.
/// </summary>
[TestFixture]
[NonParallelizable]
[Category("Integration")]
public sealed class DurableAccessSessionTests
{
    private const string TokensPath = "/api/mcp/tokens";
    private const string ConnectionsPath = "/api/mcp-client/connections";
    private const string FirstAddress = "http://127.0.0.1:5998/mcp";
    private const string OtherAddress = "http://127.0.0.1:5999/mcp";
    private const string FirstSecret = "first_token_long_1234";
    private const string OtherSecret = "other_token_long_5678";
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(20);

    private ManualTimeProvider _time = null!;
    private AuthTestHost _host = null!;
    private string _cookie = null!;
    private Func<Task>? _beforeHandler;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _beforeHandler = null;
        _time = new ManualTimeProvider(DateTimeOffset.UtcNow);
        _host = await AuthTestHost.StartAsync<OwnProofAreasTestDbContext>(
            time: _time,
            common: options =>
            {
                options.Mcp.Enabled = true;
                KcMcpOptionsTests.Valid(options.Mcp);
                options.Mcp.MaxActiveTokensPerOwner = 1;
                options.McpClient.Enabled = true;
                KcMcpClientOptionsTests.Valid(options.McpClient);
                options.Devices.Enabled = true;
                KcDevicesOptionsTests.Valid(options.Devices);
                options.Devices.Scopes = [KcDevicesOptionsTests.ValidScope];
            },
            map: app =>
            {
                app.MapCogiArtCommonMcp(KcAuthOptions.DefaultSchemeName, (endpoint, _) => RunsStepBeforeHandler(endpoint));
                app.MapCogiArtCommonMcpClient((endpoint, _) => RunsStepBeforeHandler(endpoint));
            },
            services: services => services.WithoutModelInstaller());
        _cookie = await _host.SetUpOwnerAsync();
    }

    [TearDown]
    public ValueTask TearDown() => _host.DisposeAsync();

    [Test]
    public async Task A_session_that_holds_creates_it([Values] DurableAccess access)
    {
        using var created = await CreateAsync(access);

        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await CountAsync(access)).ShouldBe(1);
    }

    [Test]
    public async Task An_owner_reset_after_the_request_was_let_in_leaves_nothing([Values] DurableAccess access)
    {
        _beforeHandler = ResetOwnerAsync;

        using var created = await CreateAsync(access);

        (await CountAsync(access)).ShouldBe(0);
        created.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task An_owner_reset_waits_for_an_access_being_stored_and_deletes_it([Values] DurableAccess access)
    {
        var session = await SessionIdAsync();
        var number = await NumberAsync();
        var resetting = Task.CompletedTask;
        await using (var scope = _host.App.Services.CreateAsyncScope())
        {
            var services = scope.ServiceProvider;
            var stored = await services.GetRequiredService<IOwnerSessionWrite>().StoreAsync(session, number, async () =>
            {
                await CreateInScopeAsync(access, services);
                resetting = ResetOwnerAsync();
                await WaitForWaiterAsync(resetting);
                resetting.IsCompleted.ShouldBeFalse();
            });
            stored.ShouldBeTrue();
        }

        await resetting;

        (await CountAsync(access)).ShouldBe(0);
    }

    [Test]
    public async Task It_waits_for_a_sign_out_under_way_and_is_not_stored_after_it([Values] DurableAccess access)
    {
        using var created = await SendWhileLockedAsync(() => CreateAsync(access), SignOutEverywhereAsync);

        (await CountAsync(access)).ShouldBe(0);
        created.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Only_a_moved_number_answers_that_the_access_data_moved_and_the_next_try_works([Values] DurableAccess access)
    {
        using var refused = await SendWhileLockedAsync(() => CreateAsync(access), OwnerCredentials.RaiseAsync);

        (await CountAsync(access)).ShouldBe(0);
        await ShouldSayMovedAsync(refused);

        using var again = await CreateAsync(access);
        again.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task Signing_out_keeps_what_is_already_stored([Values] DurableAccess access)
    {
        using var created = await CreateAsync(access);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);

        using var signedOut = await _host.PostAsync("/" + AuthRoutes.Logout, cookie: _cookie);

        signedOut.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await CountAsync(access)).ShouldBe(1);
    }

    [Test]
    public async Task Too_many_tokens_stay_a_conflict_without_the_code()
    {
        using var first = await CreateAsync(DurableAccess.McpToken);
        first.StatusCode.ShouldBe(HttpStatusCode.Created);

        using var second = await CreateAsync(DurableAccess.McpToken);

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonDocument.Parse(await second.Content.ReadAsStringAsync()).RootElement.TryGetProperty("code", out _).ShouldBeFalse();
        (await CountAsync(DurableAccess.McpToken)).ShouldBe(1);
    }

    [Test]
    public async Task A_connection_keeps_its_address_and_token_when_the_session_ends_meanwhile([Values] bool withAddress)
    {
        var before = await ConnectAsync();

        using var changed = await SendWhileLockedAsync(() => ChangeAsync(before.Id, withAddress), SignOutEverywhereAsync);

        ShouldBeUnchanged(await ConnectionAsync(), before);
        changed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_connection_keeps_its_address_and_token_when_only_the_number_moves([Values] bool withAddress)
    {
        var before = await ConnectAsync();

        using var refused = await SendWhileLockedAsync(() => ChangeAsync(before.Id, withAddress), OwnerCredentials.RaiseAsync);

        ShouldBeUnchanged(await ConnectionAsync(), before);
        await ShouldSayMovedAsync(refused);

        using var again = await ChangeAsync(before.Id, withAddress);
        again.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ConnectionAsync()).TokenProtected.ShouldNotBe(before.TokenProtected);
    }

    private void RunsStepBeforeHandler(RouteHandlerBuilder endpoint) => endpoint.AddEndpointFilter(async (context, next) =>
    {
        if (_beforeHandler is { } step)
        {
            _beforeHandler = null;
            await step();
        }

        return await next(context);
    });

    private Task<HttpResponseMessage> CreateAsync(DurableAccess access) => access switch
    {
        DurableAccess.McpToken => _host.PostAsync(TokensPath, new { label = "tool" }, _cookie),
        DurableAccess.ToolConnection => _host.PostAsync(
            ConnectionsPath, new { key = "peer", name = "Peer app", baseUrl = FirstAddress, token = FirstSecret }, _cookie),
        _ => throw new ArgumentOutOfRangeException(nameof(access)),
    };

    private static async Task CreateInScopeAsync(DurableAccess access, IServiceProvider services)
    {
        switch (access)
        {
            case DurableAccess.McpToken:
                (await services.GetRequiredService<McpTokenService>().CreateAsync("tool", null, CancellationToken.None))
                    .Outcome.ShouldBe(McpTokenCreateOutcome.Created);
                break;
            case DurableAccess.ToolConnection:
                (await services.GetRequiredService<McpClientConnectionService>().AddAsync("peer", "Peer app", FirstAddress, FirstSecret))
                    .Outcome.ShouldBe(McpClientConnectionOutcome.Saved);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(access));
        }
    }

    private async Task<McpClientConnection> ConnectAsync()
    {
        using var created = await CreateAsync(DurableAccess.ToolConnection);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await ConnectionAsync();
    }

    private Task<HttpResponseMessage> ChangeAsync(Guid id, bool withAddress) => withAddress
        ? _host.SendAsync(HttpMethod.Put, $"{ConnectionsPath}/{id}/endpoint", new { baseUrl = OtherAddress, token = OtherSecret }, _cookie)
        : _host.SendAsync(HttpMethod.Put, $"{ConnectionsPath}/{id}/token", new { token = OtherSecret }, _cookie);

    /// <summary>Sends the request while another transaction holds the owner row, which then makes its change and commits.</summary>
    private static async Task<HttpResponseMessage> SendWhileLockedAsync(Func<Task<HttpResponseMessage>> send, Func<AuthTestDbContext, Task> change)
    {
        await using var context = TestDatabase.CreateAuthContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Database.SqlQueryRaw<string>(AuthTables.OwnerRowLockSql, 1).ToListAsync();
        var sending = send();
        await WaitForWaiterAsync(sending);
        await change(context);
        await transaction.CommitAsync();
        return await sending;
    }

    private Task SignOutEverywhereAsync(AuthTestDbContext context) =>
        new OwnerSessionRepository<AuthTestDbContext>(context).RevokeOthersAsync(null, _time.GetUtcNow().UtcDateTime);

    private async Task ResetOwnerAsync()
    {
        await using var scope = _host.App.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<IOwnerReset>().ResetAsync(_time.GetUtcNow().UtcDateTime)).ShouldBeTrue();
    }

    private async Task<int> CountAsync(DurableAccess access)
    {
        await using var scope = _host.App.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<OwnProofAreasTestDbContext>();
        return access == DurableAccess.McpToken
            ? await context.Set<McpAccessToken>().CountAsync(token => token.RevokedUtc == null)
            : await context.Set<McpClientConnection>().CountAsync();
    }

    private async Task<McpClientConnection> ConnectionAsync()
    {
        await using var scope = _host.App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<OwnProofAreasTestDbContext>().Set<McpClientConnection>().AsNoTracking().SingleAsync();
    }

    private static void ShouldBeUnchanged(McpClientConnection stored, McpClientConnection before)
    {
        stored.BaseUrl.ShouldBe(before.BaseUrl);
        stored.TokenProtected.ShouldBe(before.TokenProtected);
    }

    private static async Task ShouldSayMovedAsync(HttpResponseMessage refused)
    {
        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        JsonDocument.Parse(await refused.Content.ReadAsStringAsync()).RootElement.GetProperty("code").GetString().ShouldBe("access-data-moved");
    }

    private static async Task<Guid> SessionIdAsync()
    {
        await using var context = TestDatabase.CreateAuthContext();
        return await context.Set<OwnerSession>().Select(session => session.Id).SingleAsync();
    }

    private static async Task<long> NumberAsync()
    {
        await using var context = TestDatabase.CreateAuthContext();
        return await context.Set<OwnerAccount>().Select(owner => owner.CredentialVersion).SingleAsync();
    }

    /// <summary>Returns when something waits for a lock, or when <paramref name="running"/> ended without waiting.</summary>
    private static async Task WaitForWaiterAsync(Task running)
    {
        await using var context = TestDatabase.CreateAuthContext();
        var watch = Stopwatch.StartNew();
        while (!running.IsCompleted
               && await context.Database.SqlQueryRaw<int>(
                       "SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
                   .SingleAsync() == 0)
        {
            watch.Elapsed.ShouldBeLessThan(WaitLimit, "Nothing waits for the owner row.");
            await Task.Delay(20);
        }
    }
}
