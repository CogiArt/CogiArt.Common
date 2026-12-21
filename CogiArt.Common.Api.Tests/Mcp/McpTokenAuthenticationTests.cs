// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// The token sign-in on a route marked as the MCP route: a valid token signs in (the endpoint sees token, owner and scope), every kind of
/// failure gets the same 401 with the bearer challenge and no-store; the brake refuses a client whose failure window is full with 429
/// without a token lookup (also a valid token), counts IPv4-mapped addresses as IPv4 and an IPv6 /64 as one client and opens again after
/// the window; a full global window refuses only malformed tokens (a well-formed one still reaches the lookup, so a spray from many
/// addresses locks nobody out), a failing lookup above the lookup ceiling is 429 while a valid token still signs in, and a full address
/// tracker evicts its oldest below-limit client; the handler does nothing on other routes, even as the only (default) scheme; failures leave no
/// line of the handler in the log and never the token.
/// </summary>
[TestFixture]
[NonParallelizable]
public class McpTokenAuthenticationTests
{
    private const string Probe = "/probe";
    private const string Other = "/other";
    private const int Owner = 7;
    private const string Malformed = "Bearer test_mcp_short";
    private const string WellFormedWrong = "test_mcp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private WebApplication? _app;
    private HttpClient _client = null!;
    private ManualTimeProvider _time = null!;
    private LogCapture _logs = null!;
    private CountingTokenRepository.Counter _lookups = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(Start);
        _logs = new LogCapture();
        _lookups = new CountingTokenRepository.Counter();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client?.Dispose();
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    [Test]
    public async Task A_valid_token_signs_in_and_the_endpoint_reads_the_caller()
    {
        await StartAsync();
        var token = await CreateTokenAsync("all");

        using var response = await SendAsync(Probe, $"Bearer {token.Token}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var caller = (await response.Content.ReadFromJsonAsync<McpCaller>()).ShouldNotBeNull();
        caller.ShouldBe(new McpCaller(token.Id, Owner, "all"));
    }

    [Test]
    public async Task The_scheme_word_is_case_insensitive()
    {
        await StartAsync();
        var token = await CreateTokenAsync(null);

        using var response = await SendAsync(Probe, $"bEARER {token.Token}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_successful_sign_in_writes_the_last_use()
    {
        await StartAsync();
        var token = await CreateTokenAsync(null);

        using var response = await SendAsync(Probe, $"Bearer {token.Token}");

        (await Repository().IsActiveAsync(token.Id, Start.UtcDateTime, CancellationToken.None)).ShouldBeTrue();
        await using var context = TestDatabase.CreateMcpContext();
        context.Set<McpAccessToken>().Single().LastUsedUtc.ShouldBe(Start.UtcDateTime);
    }

    [TestCase(null)]
    [TestCase("Basic abc")]
    [TestCase("Bearer")]
    [TestCase("Bearer test_mcp_short")]
    [TestCase("Bearer test_mcp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [TestCase("Bearer other_mcp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task Every_failure_gets_the_same_401(string? authorization)
    {
        await StartAsync();

        using var response = await SendAsync(Probe, authorization);

        await ShouldBeTheChallengeAsync(response);
    }

    [Test]
    public async Task Two_authorization_headers_are_refused()
    {
        await StartAsync();
        var token = await CreateTokenAsync(null);
        using var request = new HttpRequestMessage(HttpMethod.Post, Probe);
        request.Headers.TryAddWithoutValidation("Authorization", [$"Bearer {token.Token}", $"Bearer {token.Token}"]);

        using var response = await _client.SendAsync(request);

        await ShouldBeTheChallengeAsync(response);
    }

    [Test]
    public async Task A_revoked_or_expired_token_gets_the_same_401()
    {
        await StartAsync();
        var revoked = await CreateTokenAsync(null);
        var expiring = await CreateTokenAsync(null);
        (await Service().RevokeAsync(revoked.Id, CancellationToken.None)).ShouldBeTrue();

        using var afterRevoke = await SendAsync(Probe, $"Bearer {revoked.Token}");
        await ShouldBeTheChallengeAsync(afterRevoke);

        _time.Advance(TimeSpan.FromDays(90));
        using var afterExpiry = await SendAsync(Probe, $"Bearer {expiring.Token}");
        await ShouldBeTheChallengeAsync(afterExpiry);
    }

    [Test]
    public async Task A_full_window_refuses_with_429_before_the_lookup_even_a_valid_token()
    {
        await StartAsync(limits => limits.FailedSignInsPerAddress = 3);
        var token = await CreateTokenAsync(null);
        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var failed = await SendAsync(Probe, "Bearer test_mcp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA");
            failed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var lookupsBefore = _lookups.Value;
        using var braked = await SendAsync(Probe, "Bearer test_mcp_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA");
        using var brakedValid = await SendAsync(Probe, $"Bearer {token.Token}");

        braked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        brakedValid.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        braked.Headers.CacheControl!.NoStore.ShouldBeTrue();
        _lookups.Value.ShouldBe(lookupsBefore);
        using var otherClient = await SendAsync(Probe, $"Bearer {token.Token}", "198.51.100.7");
        otherClient.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task The_window_opens_again_after_its_time()
    {
        await StartAsync(limits => limits.FailedSignInsPerAddress = 1);
        var token = await CreateTokenAsync(null);
        using var failed = await SendAsync(Probe, Malformed);
        using var braked = await SendAsync(Probe, $"Bearer {token.Token}");
        braked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);

        _time.Advance(TimeSpan.FromSeconds(60));

        using var again = await SendAsync(Probe, $"Bearer {token.Token}");
        again.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task An_ipv4_mapped_address_counts_as_the_ipv4_address()
    {
        await StartAsync(limits => limits.FailedSignInsPerAddress = 1);
        using var failed = await SendAsync(Probe, Malformed, "192.0.2.5");

        using var mapped = await SendAsync(Probe, Malformed, "::ffff:192.0.2.5");

        mapped.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public async Task Addresses_of_one_ipv6_network_count_as_one_client()
    {
        await StartAsync(limits => limits.FailedSignInsPerAddress = 1);
        using var failed = await SendAsync(Probe, Malformed, "2001:db8:1:2::1");

        using var sameNetwork = await SendAsync(Probe, Malformed, "2001:db8:1:2:ffff::9");
        using var otherNetwork = await SendAsync(Probe, Malformed, "2001:db8:1:3::1");

        sameNetwork.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        otherNetwork.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_full_global_window_refuses_only_malformed_tokens_and_lets_well_formed_ones_reach_the_lookup()
    {
        await StartAsync(limits => limits.FailedSignInsGlobal = 3);
        var token = await CreateTokenAsync(null);
        for (var client = 1; client <= 3; client++)
        {
            using var failed = await SendAsync(Probe, Malformed, $"192.0.2.{client}");
            failed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var malformed = await SendAsync(Probe, "Bearer test_mcp_short", "192.0.2.90");
        var lookupsBefore = _lookups.Value;
        using var wellFormedWrong = await SendAsync(Probe, $"Bearer {WellFormedWrong}", "192.0.2.91");
        using var valid = await SendAsync(Probe, $"Bearer {token.Token}", "192.0.2.92");

        malformed.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        wellFormedWrong.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        valid.StatusCode.ShouldBe(HttpStatusCode.OK);
        _lookups.Value.ShouldBe(lookupsBefore + 2);
    }

    [Test]
    public async Task A_spray_from_many_addresses_does_not_lock_out_a_valid_token_from_a_fresh_address()
    {
        await StartAsync(limits =>
        {
            limits.FailedSignInsGlobal = 5;
            limits.MaxTrackedAddresses = 8;
        });
        var token = await CreateTokenAsync(null);
        for (var client = 1; client <= 40; client++)
        {
            var authorization = client % 2 == 0 ? $"Bearer {WellFormedWrong}" : "Bearer test_mcp_short";
            using var sprayed = await SendAsync(Probe, authorization, $"198.18.0.{client}");
        }

        using var valid = await SendAsync(Probe, $"Bearer {token.Token}", "203.0.113.200");

        valid.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Above_the_failed_lookup_ceiling_a_failing_lookup_is_429_and_a_valid_token_still_signs_in()
    {
        await StartAsync(limits =>
        {
            limits.FailedLookupsGlobal = 2;
            limits.FailedLookupDelayMilliseconds = 0;
        });
        var token = await CreateTokenAsync(null);
        for (var client = 1; client <= 2; client++)
        {
            using var failed = await SendAsync(Probe, $"Bearer {WellFormedWrong}", $"192.0.2.{client}");
            failed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var overCeiling = await SendAsync(Probe, $"Bearer {WellFormedWrong}", "192.0.2.50");
        using var valid = await SendAsync(Probe, $"Bearer {token.Token}", "192.0.2.51");

        overCeiling.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        valid.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_request_aborted_during_the_delay_is_still_counted()
    {
        await StartAsync(limits =>
        {
            limits.FailedLookupsGlobal = 1;
            limits.FailedSignInsPerAddress = 2;
            limits.FailedLookupDelayMilliseconds = 60_000;
        });
        using var first = await SendAsync(Probe, $"Bearer {WellFormedWrong}");
        first.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        using var abort = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        await Should.ThrowAsync<OperationCanceledException>(() => SendAsync(Probe, $"Bearer {WellFormedWrong}", null, abort.Token));
        using var next = await SendAsync(Probe, null);

        next.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public async Task A_full_tracker_evicts_the_oldest_below_limit_client_instead_of_refusing_new_ones()
    {
        await StartAsync(limits =>
        {
            limits.MaxTrackedAddresses = 2;
            limits.FailedSignInsPerAddress = 2;
        });
        using var first = await SendAsync(Probe, Malformed, "192.0.2.1");
        _time.Advance(TimeSpan.FromSeconds(1));
        using var second = await SendAsync(Probe, Malformed, "192.0.2.2");
        _time.Advance(TimeSpan.FromSeconds(1));

        using var third = await SendAsync(Probe, Malformed, "192.0.2.3");
        using var thirdAgain = await SendAsync(Probe, Malformed, "192.0.2.3");
        using var thirdBlocked = await SendAsync(Probe, Malformed, "192.0.2.3");
        using var secondAgain = await SendAsync(Probe, Malformed, "192.0.2.2");
        using var secondBlocked = await SendAsync(Probe, Malformed, "192.0.2.2");

        third.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        thirdAgain.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        thirdBlocked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        secondAgain.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        secondBlocked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public async Task A_request_without_any_authorization_header_is_401_but_not_counted()
    {
        await StartAsync(limits =>
        {
            limits.FailedSignInsPerAddress = 3;
            limits.FailedSignInsGlobal = 3;
        });
        var token = await CreateTokenAsync(null);
        for (var attempt = 0; attempt < 10; attempt++)
        {
            using var headerless = await SendAsync(Probe, null);
            await ShouldBeTheChallengeAsync(headerless);
        }

        using var valid = await SendAsync(Probe, $"Bearer {token.Token}");
        using var malformed = await SendAsync(Probe, Malformed, "198.51.100.40");

        valid.StatusCode.ShouldBe(HttpStatusCode.OK);
        malformed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestCase("Basic abc")]
    [TestCase("Bearer")]
    [TestCase("Bearer  ")]
    public async Task A_present_but_unusable_header_is_counted(string authorization)
    {
        await StartAsync(limits => limits.FailedSignInsPerAddress = 2);
        var token = await CreateTokenAsync(null);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var failed = await SendAsync(Probe, authorization);
            failed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var braked = await SendAsync(Probe, $"Bearer {token.Token}");

        braked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public async Task A_refused_origin_is_403_before_anything_is_counted_or_looked_up()
    {
        await StartAsync(limits =>
        {
            limits.FailedSignInsPerAddress = 2;
            limits.FailedSignInsGlobal = 2;
        });
        var token = await CreateTokenAsync(null);
        var lookupsBefore = _lookups.Value;
        foreach (var authorization in new[] { Malformed, $"Bearer {WellFormedWrong}", Malformed, $"Bearer {WellFormedWrong}", null })
        {
            using var crossSite = await SendAsync(Probe, authorization, origin: "https://evil.example");
            crossSite.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            crossSite.Headers.WwwAuthenticate.ShouldBeEmpty();
            crossSite.Headers.CacheControl!.NoStore.ShouldBeTrue();
        }

        using var valid = await SendAsync(Probe, $"Bearer {token.Token}");
        using var malformed = await SendAsync(Probe, Malformed, "198.51.100.41");

        _lookups.Value.ShouldBe(lookupsBefore + 1);
        valid.StatusCode.ShouldBe(HttpStatusCode.OK);
        malformed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [TestCase("127.0.0.1")]
    [TestCase("::1")]
    [TestCase("::ffff:127.0.0.1")]
    public async Task On_loopback_a_tool_with_a_wrong_token_locks_out_only_itself(string loopback)
    {
        await StartAsync(limits => limits.FailedSignInsPerAddress = 2);
        var token = await CreateTokenAsync(null);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var failed = await SendAsync(Probe, $"Bearer {WellFormedWrong}", loopback);
            failed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var braked = await SendAsync(Probe, $"Bearer {WellFormedWrong}", loopback);
        using var otherTool = await SendAsync(Probe, $"Bearer {token.Token}", loopback);

        braked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        otherTool.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task On_loopback_malformed_tokens_share_one_window_that_does_not_block_well_formed_tokens()
    {
        await StartAsync(limits => limits.FailedSignInsPerAddress = 2);
        var token = await CreateTokenAsync(null);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var failed = await SendAsync(Probe, Malformed, "127.0.0.1");
        }

        using var malformed = await SendAsync(Probe, "Bearer test_mcp_other", "127.0.0.1");
        using var headerless = await SendAsync(Probe, null, "127.0.0.1");
        using var valid = await SendAsync(Probe, $"Bearer {token.Token}", "127.0.0.1");

        malformed.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        headerless.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        valid.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_remote_address_keeps_one_window_for_all_its_tokens()
    {
        await StartAsync(limits => limits.FailedSignInsPerAddress = 2);
        var token = await CreateTokenAsync(null);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var failed = await SendAsync(Probe, $"Bearer {WellFormedWrong}", "192.0.2.60");
        }

        using var valid = await SendAsync(Probe, $"Bearer {token.Token}", "192.0.2.60");

        valid.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public async Task Guesses_from_loopback_with_ever_new_tokens_stay_under_the_global_lookup_ceiling()
    {
        await StartAsync(limits =>
        {
            limits.FailedLookupsGlobal = 3;
            limits.FailedLookupDelayMilliseconds = 0;
        });
        var token = await CreateTokenAsync(null);
        for (var guess = 0; guess < 3; guess++)
        {
            using var failed = await SendAsync(Probe, $"Bearer {Guess(guess)}", "127.0.0.1");
            failed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var overCeiling = await SendAsync(Probe, $"Bearer {Guess(9)}", "127.0.0.1");
        using var valid = await SendAsync(Probe, $"Bearer {token.Token}", "127.0.0.1");

        overCeiling.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        valid.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Guesses_from_loopback_with_ever_new_tokens_never_evict_a_full_window()
    {
        await StartAsync(limits =>
        {
            limits.MaxTrackedAddresses = 3;
            limits.FailedSignInsPerAddress = 1;
            limits.FailedLookupDelayMilliseconds = 0;
        });
        using var filled = await SendAsync(Probe, Malformed, "192.0.2.70");
        for (var guess = 0; guess < 10; guess++)
        {
            using var sprayed = await SendAsync(Probe, $"Bearer {Guess(guess)}", "127.0.0.1");
        }

        using var stillBlocked = await SendAsync(Probe, Malformed, "192.0.2.70");

        stillBlocked.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public async Task A_token_of_an_owner_the_app_disabled_signs_in_nothing()
    {
        var gate = new SwitchableOwnerGate();
        await StartAsync(services: services => services.AddSingleton<IMcpOwnerGate>(gate));
        var token = await CreateTokenAsync(null);
        using var before = await SendAsync(Probe, $"Bearer {token.Token}");
        before.StatusCode.ShouldBe(HttpStatusCode.OK);

        gate.Disable(Owner);
        using var after = await SendAsync(Probe, $"Bearer {token.Token}");

        await ShouldBeTheChallengeAsync(after);
    }

    [Test]
    public async Task By_default_every_owner_is_active()
    {
        await StartAsync();

        using var scope = _app!.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<IMcpOwnerGate>().ShouldBeOfType<AlwaysActiveMcpOwnerGate>();
    }

    [Test]
    public async Task Off_the_mcp_route_a_token_signs_in_nothing_and_counts_nothing_even_as_the_only_scheme()
    {
        await StartAsync(limits => limits.FailedSignInsPerAddress = 1);
        var token = await CreateTokenAsync(null);

        using var withToken = await SendAsync(Other, $"Bearer {token.Token}");
        using var withoutToken = await SendAsync(Other, null);
        using var probe = await SendAsync(Probe, $"Bearer {token.Token}");

        withToken.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        withoutToken.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        probe.StatusCode.ShouldBe(HttpStatusCode.OK);
        _lookups.Value.ShouldBe(1);
    }

    [Test]
    public async Task Failures_leave_no_line_of_the_handler_and_never_the_token()
    {
        await StartAsync();
        var token = await CreateTokenAsync(null);
        (await Service().RevokeAsync(token.Id, CancellationToken.None)).ShouldBeTrue();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var failed = await SendAsync(Probe, $"Bearer {token.Token}");
        }

        _logs.Entries.ShouldNotContain(entry => entry.Category == typeof(McpTokenAuthenticationHandler).FullName);
        _logs.AllText.ShouldNotContain(text => text.Contains(token.Token, StringComparison.Ordinal));
        _logs.AllText.ShouldNotContain(text => text.Contains(McpTokenGenerator.Hash(token.Token), StringComparison.Ordinal));
    }

    [Test]
    public void The_reader_refuses_a_principal_of_another_scheme()
    {
        var foreign = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            [new System.Security.Claims.Claim(McpClaimTypes.TokenId, Guid.NewGuid().ToString()), new System.Security.Claims.Claim(McpClaimTypes.OwnerId, "1")],
            "Cookies"));

        McpCallerReader.Read(foreign).ShouldBeNull();
        McpCallerReader.Read(null).ShouldBeNull();
    }

    private async Task StartAsync(Action<KcMcpLimits>? limits = null, Action<IServiceCollection>? services = null)
    {
        _app = await McpTestHost.StartAsync(
            app =>
            {
                app.MapPost(Probe, (HttpContext context) => Results.Ok(McpCallerReader.Read(context.User)))
                    .WithMetadata(new McpEndpointMetadata())
                    .RequireAuthorization(KcMcpAuthentication.PolicyName);
                app.MapPost(Other, () => Results.Ok()).RequireAuthorization();
            },
            options =>
            {
                options.Scopes = ["work", "all"];
                options.Route = Probe;
                limits?.Invoke(options.Limits);
            },
            services,
            _logs,
            _time,
            services => services.AddScoped<IMcpTokenRepository>(provider =>
                new CountingTokenRepository(new McpTokenRepository<McpOnlyTestDbContext>(provider.GetRequiredService<McpOnlyTestDbContext>()), _lookups)),
            withOwnerScheme: false);
        _client = _app.GetTestClient();
    }

    private static string Guess(int number) => "test_mcp_" + number.ToString("D43", System.Globalization.CultureInfo.InvariantCulture);

    private async Task<McpTokenCreated> CreateTokenAsync(string? scope) =>
        (await Service().CreateAsync("probe", scope, CancellationToken.None)).Token.ShouldNotBeNull();

    private McpTokenService Service()
    {
        var scope = _app!.Services.CreateScope();
        return new McpTokenService(
            Repository(), new OwnMcpTokenVisibility(new FixedOwner(Owner)), new FixedOwner(Owner),
            scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<CogiArtCommonOptions>>(), _time);
    }

    private static McpTokenRepository<McpTestDbContext> Repository() => new(TestDatabase.CreateMcpContext());

    private async Task<HttpResponseMessage> SendAsync(
        string path, string? authorization, string? address = null, CancellationToken cancellationToken = default, string? origin = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (origin is not null)
        {
            request.Headers.TryAddWithoutValidation("Origin", origin);
        }

        if (authorization is not null)
        {
            request.Headers.TryAddWithoutValidation("Authorization", authorization);
        }

        if (address is not null)
        {
            request.Headers.TryAddWithoutValidation(McpTestHost.AddressHeader, address);
        }

        return await _client.SendAsync(request, cancellationToken);
    }

    private static async Task ShouldBeTheChallengeAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().ShouldBe("Bearer");
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
    }

    private sealed class FixedOwner(int value) : ICurrentOwnerId
    {
        public int Value => value;
    }
}
