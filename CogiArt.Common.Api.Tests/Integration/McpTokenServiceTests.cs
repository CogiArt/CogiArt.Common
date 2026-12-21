// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The token store: a created token is returned once and only its hash is stored; it expires after the configured days; an owner has at
/// most the configured number of active tokens (also under parallel creation); labels and scopes are checked; the list holds no token
/// and no hash and shows only what the visibility hook lets the caller see; revoking is idempotent, refused for an invisible token (which
/// stays active) and takes effect at once for the lookup; the last use is written at most once per interval.
/// </summary>
[TestFixture]
[NonParallelizable]
public class McpTokenServiceTests
{
    private const int Owner = 7;
    private const int OtherOwner = 8;
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private ManualTimeProvider _time = null!;
    private CogiArtCommonOptions _options = null!;
    private readonly List<IDisposable> _contexts = [];

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(Start);
        _options = new CogiArtCommonOptions();
        _options.Mcp.Enabled = true;
        _options.Mcp.TokenPrefix = "test_mcp_";
        _options.Mcp.ServerName = "test-server";
        _options.Mcp.MaxActiveTokensPerOwner = 2;
        _options.Mcp.Scopes = ["work", "all"];
        _options.Mcp.DefaultScope = "work";
    }

    [TearDown]
    public void TearDown()
    {
        _contexts.ForEach(context => context.Dispose());
        _contexts.Clear();
    }

    [Test]
    public async Task A_created_token_is_returned_once_and_only_its_hash_is_stored()
    {
        var result = await Service(Owner).CreateAsync("Laptop", null, CancellationToken.None);

        result.Outcome.ShouldBe(McpTokenCreateOutcome.Created);
        var created = result.Token.ShouldNotBeNull();
        created.Token.ShouldStartWith("test_mcp_");
        created.Scope.ShouldBe("work");
        created.ExpiresUtc.ShouldBe(Start.UtcDateTime.AddDays(90));
        created.ToString().ShouldNotContain(created.Token);
        var stored = (await Rows()).ShouldHaveSingleItem();
        stored.TokenHash.ShouldBe(McpTokenGenerator.Hash(created.Token));
        stored.TokenHash.ShouldNotContain(created.Token);
        stored.OwnerId.ShouldBe(Owner);
        stored.DisplaySuffix.ShouldBe(created.Token[^4..]);
        stored.Label.ShouldBe("Laptop");
    }

    [Test]
    public async Task The_list_shows_prefix_and_suffix_but_never_the_token_or_its_hash()
    {
        var created = (await Service(Owner).CreateAsync("Laptop", "all", CancellationToken.None)).Token!;

        var summary = (await Service(Owner).ListAsync(CancellationToken.None)).ShouldHaveSingleItem();

        summary.Id.ShouldBe(created.Id);
        summary.Prefix.ShouldBe("test_mcp_");
        summary.DisplaySuffix.ShouldBe(created.Token[^4..]);
        summary.Scope.ShouldBe("all");
        summary.State.ShouldBe(McpTokenState.Active);
        summary.ToString().ShouldNotContain(created.Token);
        typeof(McpTokenSummary).GetProperties().Select(property => property.Name).ShouldNotContain(nameof(McpAccessToken.TokenHash));
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("bad\u0001label")]
    [TestCase("line\nbreak")]
    [TestCase("evil\u202Etxt.exe")]
    [TestCase("zero\u200Bwidth")]
    [TestCase("joiner\u200Dlabel")]
    [TestCase("tag\U000E0041char")]
    [TestCase("\uFEFFbom")]
    public async Task A_bad_label_is_refused(string label) =>
        (await Service(Owner).CreateAsync(label, null, CancellationToken.None)).Outcome.ShouldBe(McpTokenCreateOutcome.InvalidLabel);

    [Test]
    public async Task A_label_over_60_characters_is_refused() =>
        (await Service(Owner).CreateAsync(new string('a', 61), null, CancellationToken.None)).Outcome.ShouldBe(McpTokenCreateOutcome.InvalidLabel);

    [TestCase("Café Laptop")]
    [TestCase("Claude Code 🙂")]
    public async Task A_label_with_letters_of_any_script_and_spaces_is_accepted(string label) =>
        (await Service(Owner).CreateAsync(label, null, CancellationToken.None)).Token!.Label.ShouldBe(label);

    [Test]
    public async Task A_label_is_trimmed() =>
        (await Service(Owner).CreateAsync("  Laptop  ", null, CancellationToken.None)).Token!.Label.ShouldBe("Laptop");

    [Test]
    public async Task An_undeclared_scope_is_refused() =>
        (await Service(Owner).CreateAsync("Laptop", "private", CancellationToken.None)).Outcome.ShouldBe(McpTokenCreateOutcome.InvalidScope);

    [Test]
    public async Task Without_declared_scopes_any_scope_is_refused_and_none_is_stored()
    {
        _options.Mcp.Scopes = [];
        _options.Mcp.DefaultScope = null;

        (await Service(Owner).CreateAsync("Laptop", "work", CancellationToken.None)).Outcome.ShouldBe(McpTokenCreateOutcome.InvalidScope);
        (await Service(Owner).CreateAsync("Laptop", null, CancellationToken.None)).Token!.Scope.ShouldBeNull();
    }

    [Test]
    public async Task An_owner_has_at_most_the_configured_active_tokens_and_another_owner_is_not_counted()
    {
        (await Service(Owner).CreateAsync("a", null, CancellationToken.None)).Outcome.ShouldBe(McpTokenCreateOutcome.Created);
        (await Service(Owner).CreateAsync("b", null, CancellationToken.None)).Outcome.ShouldBe(McpTokenCreateOutcome.Created);

        (await Service(Owner).CreateAsync("c", null, CancellationToken.None)).Outcome.ShouldBe(McpTokenCreateOutcome.TooManyTokens);
        (await Service(OtherOwner).CreateAsync("d", null, CancellationToken.None)).Outcome.ShouldBe(McpTokenCreateOutcome.Created);
    }

    [Test]
    public async Task Revoked_and_expired_tokens_free_their_place()
    {
        var first = (await Service(Owner).CreateAsync("a", null, CancellationToken.None)).Token!;
        await Service(Owner).CreateAsync("b", null, CancellationToken.None);
        (await Service(Owner).RevokeAsync(first.Id, CancellationToken.None)).ShouldBeTrue();

        (await Service(Owner).CreateAsync("c", null, CancellationToken.None)).Outcome.ShouldBe(McpTokenCreateOutcome.Created);
        _time.Advance(TimeSpan.FromDays(91));
        (await Service(Owner).CreateAsync("d", null, CancellationToken.None)).Outcome.ShouldBe(McpTokenCreateOutcome.Created);
        (await Service(Owner).CreateAsync("e", null, CancellationToken.None)).Outcome.ShouldBe(McpTokenCreateOutcome.Created);
    }

    [Test]
    public async Task Parallel_creations_never_pass_the_limit()
    {
        _options.Mcp.MaxActiveTokensPerOwner = 3;

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(index => Service(Owner).CreateAsync($"t{index}", null, CancellationToken.None)));

        results.Count(result => result.Outcome == McpTokenCreateOutcome.Created).ShouldBe(3);
        (await Rows()).Count.ShouldBe(3);
    }

    [Test]
    public async Task The_list_shows_only_tokens_of_the_caller_by_default()
    {
        await Service(Owner).CreateAsync("mine", null, CancellationToken.None);
        await Service(OtherOwner).CreateAsync("theirs", null, CancellationToken.None);

        (await Service(Owner).ListAsync(CancellationToken.None)).Select(token => token.Label).ShouldBe(["mine"]);
    }

    [Test]
    public async Task An_app_visibility_hook_decides_what_is_listed()
    {
        await Service(Owner).CreateAsync("mine", null, CancellationToken.None);
        await Service(OtherOwner).CreateAsync("theirs", null, CancellationToken.None);

        var all = await Service(Owner, new SeeAll()).ListAsync(CancellationToken.None);

        all.Select(token => token.Label).ShouldBe(["mine", "theirs"], ignoreOrder: true);
    }

    [Test]
    public async Task Revoking_a_token_the_caller_cannot_see_is_refused_and_it_stays_active()
    {
        var theirs = (await Service(OtherOwner).CreateAsync("theirs", null, CancellationToken.None)).Token!;

        (await Service(Owner).RevokeAsync(theirs.Id, CancellationToken.None)).ShouldBeFalse();

        (await Repository().FindActiveByHashAsync(McpTokenGenerator.Hash(theirs.Token), Start.UtcDateTime, CancellationToken.None)).ShouldNotBeNull();
    }

    [Test]
    public async Task Revoking_is_idempotent_and_ends_the_lookup_at_once()
    {
        var created = (await Service(Owner).CreateAsync("a", null, CancellationToken.None)).Token!;
        var hash = McpTokenGenerator.Hash(created.Token);
        (await Repository().FindActiveByHashAsync(hash, Start.UtcDateTime, CancellationToken.None)).ShouldNotBeNull();

        (await Service(Owner).RevokeAsync(created.Id, CancellationToken.None)).ShouldBeTrue();
        _time.Advance(TimeSpan.FromMinutes(1));
        (await Service(Owner).RevokeAsync(created.Id, CancellationToken.None)).ShouldBeTrue();

        (await Repository().FindActiveByHashAsync(hash, Start.UtcDateTime, CancellationToken.None)).ShouldBeNull();
        var row = (await Rows()).ShouldHaveSingleItem();
        row.RevokedUtc.ShouldBe(Start.UtcDateTime);
        (await Service(Owner).ListAsync(CancellationToken.None)).ShouldHaveSingleItem().State.ShouldBe(McpTokenState.Revoked);
    }

    [Test]
    public async Task Revoking_an_unknown_token_is_refused() =>
        (await Service(Owner).RevokeAsync(Guid.NewGuid(), CancellationToken.None)).ShouldBeFalse();

    [Test]
    public async Task An_expired_token_is_not_found_and_is_listed_as_expired()
    {
        var created = (await Service(Owner).CreateAsync("a", null, CancellationToken.None)).Token!;
        var expiry = Start.UtcDateTime.AddDays(90);

        (await Repository().FindActiveByHashAsync(McpTokenGenerator.Hash(created.Token), expiry, CancellationToken.None)).ShouldBeNull();
        _time.Advance(TimeSpan.FromDays(90));
        (await Service(Owner).ListAsync(CancellationToken.None)).ShouldHaveSingleItem().State.ShouldBe(McpTokenState.Expired);
    }

    [Test]
    public async Task The_last_use_is_written_only_when_older_than_the_interval()
    {
        var created = (await Service(Owner).CreateAsync("a", null, CancellationToken.None)).Token!;
        var first = Start.UtcDateTime.AddMinutes(1);

        await Repository().TouchLastUsedAsync(created.Id, first, first.AddSeconds(-60), CancellationToken.None);
        await Repository().TouchLastUsedAsync(created.Id, first.AddSeconds(30), first.AddSeconds(-30), CancellationToken.None);
        (await Rows()).Single().LastUsedUtc.ShouldBe(first);

        await Repository().TouchLastUsedAsync(created.Id, first.AddSeconds(61), first.AddSeconds(1), CancellationToken.None);
        (await Rows()).Single().LastUsedUtc.ShouldBe(first.AddSeconds(61));
    }

    [Test]
    public async Task Revoking_every_token_of_an_owner_ignores_visibility_and_spares_other_owners()
    {
        await Service(Owner).CreateAsync("one", null, CancellationToken.None);
        await Service(Owner).CreateAsync("two", null, CancellationToken.None);
        await Service(OtherOwner).CreateAsync("other", null, CancellationToken.None);

        var revoked = await Service(OtherOwner).RevokeAllForOwnerAsync(Owner, CancellationToken.None);

        revoked.ShouldBe(2);
        var rows = await Rows();
        rows.Where(row => row.OwnerId == Owner).ShouldAllBe(row => row.RevokedUtc == Start.UtcDateTime);
        rows.Single(row => row.OwnerId == OtherOwner).RevokedUtc.ShouldBeNull();
        (await Service(OtherOwner).RevokeAllForOwnerAsync(Owner, CancellationToken.None)).ShouldBe(0);
    }

    private McpTokenService Service(int owner, IMcpTokenVisibility? visibility = null)
    {
        var ownerId = new FixedOwner(owner);
        return new McpTokenService(
            Repository(), visibility ?? new OwnMcpTokenVisibility(ownerId), ownerId, Options.Create(_options), _time);
    }

    private McpTokenRepository<McpTestDbContext> Repository()
    {
        var context = TestDatabase.CreateMcpContext();
        _contexts.Add(context);
        return new McpTokenRepository<McpTestDbContext>(context);
    }

    private static async Task<List<McpAccessToken>> Rows()
    {
        await using var context = TestDatabase.CreateMcpContext();
        return await context.Set<McpAccessToken>().AsNoTracking().ToListAsync();
    }

    private sealed class FixedOwner(int value) : ICurrentOwnerId
    {
        public int Value => value;
    }

    private sealed class SeeAll : IMcpTokenVisibility
    {
        public Expression<Func<McpAccessToken, bool>> Visible() => _ => true;
    }
}
