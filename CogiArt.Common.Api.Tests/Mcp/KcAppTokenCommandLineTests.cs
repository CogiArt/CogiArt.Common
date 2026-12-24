// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// The commands that issue, renew and deny the token for another app: a secret goes only into a pipe and never into a message; scope and
/// label come from the options; a no and a revocation last until <c>--again</c>, which makes a new row; an expired row is filled anew and
/// keeps its id; an active one is only renewed; there is never more than one row per app.
/// </summary>
[TestFixture]
[NonParallelizable]
public class KcAppTokenCommandLineTests
{
    private const string App = "partner";
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private ManualTimeProvider _time = null!;
    private ServiceProvider _provider = null!;
    private string _output = string.Empty;
    private string _error = string.Empty;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(Start);
        _provider = Provider();
    }

    [TearDown]
    public async Task TearDown() => await _provider.DisposeAsync();

    [Test]
    public void Only_the_first_argument_starts_a_command()
    {
        KcAppTokenCommandLine.IsRequested(["--app-token", "issue", App]).ShouldBeTrue();
        KcAppTokenCommandLine.IsRequested(["--urls", "x", "--app-token"]).ShouldBeFalse();
        KcAppTokenCommandLine.IsRequested([]).ShouldBeFalse();
    }

    [TestCase("--app-token")]
    [TestCase("--app-token issue")]
    [TestCase("--app-token other partner")]
    [TestCase("--app-token issue partner --unmasked")]
    [TestCase("--app-token renew partner --again")]
    [TestCase("--app-token issue partner --again more")]
    [TestCase("--app-token issue stranger")]
    [TestCase("--app-token renew stranger")]
    [TestCase("--app-token deny stranger")]
    [TestCase("--app-token status stranger")]
    public async Task An_unknown_word_or_app_changes_nothing(string line)
    {
        (await RunAsync(line.Split(' '))).ShouldBe(KcAppTokenCommandLine.UsageExitCode);

        _output.ShouldBeEmpty();
        _error.ShouldNotBeEmpty();
        (await RowsAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task Issuing_writes_one_line_into_the_pipe_and_the_row_has_what_the_options_say()
    {
        (await RunAsync("--app-token", "issue", App)).ShouldBe(0);

        var secret = await SecretAsync();
        var row = (await RowsAsync()).ShouldHaveSingleItem();
        row.Id.ShouldBe(secret.Id);
        row.TokenHash.ShouldBe(McpTokenGenerator.Hash(secret.Token));
        row.ExpiresUtc.ShouldBe(Start.UtcDateTime.AddDays(90));
        secret.ExpiresUtc.ShouldBe(row.ExpiresUtc);
        row.ShouldSatisfyAllConditions(
            stored => stored.IssuedFor.ShouldBe(App),
            stored => stored.Label.ShouldBe("Partner app"),
            stored => stored.Scope.ShouldBe("masked"),
            stored => stored.OwnerId.ShouldBe(1),
            stored => stored.RevokedUtc.ShouldBeNull());
        _error.ShouldNotContain(secret.Token);
    }

    [Test]
    public async Task Options_that_are_not_valid_end_the_command_with_a_message()
    {
        await _provider.DisposeAsync();
        _provider = Provider("not-declared");

        (await RunAsync("--app-token", "status", App)).ShouldBe(KcAppTokenCommandLine.FailedExitCode);

        _error.ShouldContain("OptionsValidationException");
    }

    [TestCase("issue")]
    [TestCase("renew")]
    public async Task Without_a_pipe_no_secret_is_made(string verb)
    {
        await RunAsync("--app-token", "issue", App);
        var before = (await RowsAsync()).Single();

        (await RunAsync(["--app-token", verb, App], pipe: false)).ShouldBe(KcAppTokenCommandLine.UsageExitCode);

        _output.ShouldBeEmpty();
        var row = (await RowsAsync()).ShouldHaveSingleItem();
        row.TokenHash.ShouldBe(before.TokenHash);
        row.RenewalHash.ShouldBeNull();
    }

    [Test]
    public async Task An_active_token_is_not_issued_again_even_with_again_but_renewed_in_its_row()
    {
        await RunAsync("--app-token", "issue", App);
        var first = await SecretAsync();
        await UseAsync();

        (await RunAsync("--app-token", "issue", App)).ShouldBe(KcAppTokenCommandLine.AlreadyActiveExitCode);
        (await RunAsync("--app-token", "issue", App, "--again")).ShouldBe(KcAppTokenCommandLine.AlreadyActiveExitCode);
        (await RunAsync("--app-token", "renew", App)).ShouldBe(0);

        var renewed = await SecretAsync();
        renewed.Id.ShouldBe(first.Id);
        var row = (await RowsAsync()).ShouldHaveSingleItem();
        row.TokenHash.ShouldBe(McpTokenGenerator.Hash(first.Token));
        row.RenewalHash.ShouldBe(McpTokenGenerator.Hash(renewed.Token));
    }

    [Test]
    public async Task A_token_nobody_ever_used_is_filled_anew_in_its_row_because_its_secret_may_be_lost()
    {
        await RunAsync("--app-token", "issue", App);
        var lost = await SecretAsync();
        _time.Advance(TimeSpan.FromDays(1));

        (await RunAsync("--app-token", "issue", App)).ShouldBe(0);

        var second = await SecretAsync();
        second.Id.ShouldBe(lost.Id);
        var row = (await RowsAsync()).ShouldHaveSingleItem();
        row.TokenHash.ShouldBe(McpTokenGenerator.Hash(second.Token));
        row.ExpiresUtc.ShouldBe(Start.UtcDateTime.AddDays(91));
    }

    [Test]
    public async Task A_refilled_expired_token_counts_as_unused_until_its_new_secret_is_used()
    {
        await RunAsync("--app-token", "issue", App);
        await UseAsync();
        _time.Advance(TimeSpan.FromDays(90));
        await RunAsync("--app-token", "issue", App);
        var lost = await SecretAsync();

        (await RunAsync("--app-token", "issue", App)).ShouldBe(0);
        (await SecretAsync()).Id.ShouldBe(lost.Id);
        await UseAsync();

        (await RunAsync("--app-token", "issue", App)).ShouldBe(KcAppTokenCommandLine.AlreadyActiveExitCode);
    }

    [Test]
    public async Task An_unused_token_with_another_scope_needs_a_new_yes()
    {
        await RunAsync("--app-token", "issue", App);
        await _provider.DisposeAsync();
        _provider = Provider(scope: "titles");

        (await RunAsync("--app-token", "issue", App)).ShouldBe(KcAppTokenCommandLine.ConsentNeededExitCode);
    }

    [Test]
    public async Task A_no_lasts_until_a_new_yes()
    {
        (await RunAsync("--app-token", "deny", App)).ShouldBe(0);
        _output.ShouldBeEmpty();
        var denied = (await RowsAsync()).ShouldHaveSingleItem();
        denied.RevokedUtc.ShouldBe(Start.UtcDateTime);
        _time.Advance(TimeSpan.FromDays(400));

        (await RunAsync("--app-token", "issue", App)).ShouldBe(KcAppTokenCommandLine.ConsentNeededExitCode);
        (await RunAsync("--app-token", "renew", App)).ShouldBe(KcAppTokenCommandLine.NotRenewableExitCode);
        (await RowsAsync()).ShouldHaveSingleItem().TokenHash.ShouldBe(denied.TokenHash);

        (await RunAsync("--app-token", "issue", App, "--again")).ShouldBe(0);
        var row = (await RowsAsync()).ShouldHaveSingleItem();
        row.Id.ShouldBe((await SecretAsync()).Id);
        row.Id.ShouldNotBe(denied.Id);
        row.RevokedUtc.ShouldBeNull();
    }

    [Test]
    public async Task Denying_revokes_an_active_token_and_its_waiting_secret_and_can_be_repeated()
    {
        await RunAsync("--app-token", "issue", App);
        await RunAsync("--app-token", "renew", App);

        (await RunAsync("--app-token", "deny", App)).ShouldBe(0);
        _time.Advance(TimeSpan.FromHours(1));
        (await RunAsync("--app-token", "deny", App)).ShouldBe(0);

        var row = (await RowsAsync()).ShouldHaveSingleItem();
        row.RevokedUtc.ShouldBe(Start.UtcDateTime);
        row.RenewalHash.ShouldBeNull();
    }

    [Test]
    public async Task An_expired_token_is_not_renewed_but_issuing_fills_the_same_row()
    {
        await RunAsync("--app-token", "issue", App);
        var first = await SecretAsync();
        _time.Advance(TimeSpan.FromDays(90));

        (await RunAsync("--app-token", "renew", App)).ShouldBe(KcAppTokenCommandLine.NotRenewableExitCode);
        (await RunAsync("--app-token", "issue", App)).ShouldBe(0);

        var second = await SecretAsync();
        second.Id.ShouldBe(first.Id);
        var row = (await RowsAsync()).ShouldHaveSingleItem();
        row.TokenHash.ShouldBe(McpTokenGenerator.Hash(second.Token));
        row.DisplaySuffix.ShouldBe(second.Token[^4..]);
        row.ExpiresUtc.ShouldBe(Start.UtcDateTime.AddDays(180));
        row.RenewedUtc.ShouldBe(Start.UtcDateTime.AddDays(90));
    }

    [Test]
    public async Task An_expired_token_with_another_scope_needs_a_new_yes()
    {
        await RunAsync("--app-token", "issue", App);
        var first = await SecretAsync();
        _time.Advance(TimeSpan.FromDays(90));
        await _provider.DisposeAsync();
        _provider = Provider(scope: "titles");

        (await RunAsync("--app-token", "issue", App)).ShouldBe(KcAppTokenCommandLine.ConsentNeededExitCode);
        (await RunAsync("--app-token", "issue", App, "--again")).ShouldBe(0);

        var row = (await RowsAsync()).ShouldHaveSingleItem();
        row.Scope.ShouldBe("titles");
        row.Id.ShouldNotBe(first.Id);
    }

    [Test]
    public async Task Several_commands_at_once_leave_one_row()
    {
        var exits = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => KcAppTokenCommandLine.RunAsync(
            _provider, ["--app-token", "issue", App], new StringWriter(), new StringWriter(), outputIsPipe: true)));

        exits.ShouldAllBe(exit => exit == 0);
        (await RowsAsync()).ShouldHaveSingleItem();
    }

    [Test]
    public async Task The_status_names_state_id_suffix_and_end_but_no_secret()
    {
        (await RunAsync(["--app-token", "status", App], pipe: false)).ShouldBe(0);
        _output.Trim().ShouldBe("state=none");
        await RunAsync("--app-token", "issue", App);
        var secret = await SecretAsync();

        (await RunAsync(["--app-token", "status", App], pipe: false)).ShouldBe(0);

        _output.Trim().ShouldBe($"state=active id={secret.Id} suffix={secret.Token[^4..]} expires=2027-03-18T09:00:00Z used=- renewed=-");
        await UseAsync();
        await RunAsync(["--app-token", "status", App], pipe: false);
        _output.ShouldContain("used=2026-12-18T09:00:00Z");
        _output.ShouldNotContain(McpTokenGenerator.Hash(secret.Token));
    }

    [Test]
    public async Task The_reader_passes_over_other_lines_and_refuses_none_two_or_a_broken_one()
    {
        var line = McpAppTokenLine.Write(Guid.NewGuid(), "test_mcp_secret", Start.UtcDateTime);

        (await ReadAsync($"info: a log line\n{line}\nmore\n")).ShouldNotBeNull().Token.ShouldBe("test_mcp_secret");
        (await ReadAsync("info: a log line\n")).ShouldBeNull();
        (await ReadAsync($"{line}\n{line}\n")).ShouldBeNull();
        (await ReadAsync(McpAppTokenLine.Mark + "{\"id\":")).ShouldBeNull();
        (await ReadAsync(McpAppTokenLine.Mark + "null")).ShouldBeNull();
        (await ReadAsync(McpAppTokenLine.Mark + "{}")).ShouldBeNull();
    }

    private static Task<McpTokenRenewal?> ReadAsync(string text) => McpAppTokenLine.ReadAsync(new StringReader(text), CancellationToken.None);

    private Task<int> RunAsync(params string[] args) => RunAsync(args, pipe: true);

    private async Task<int> RunAsync(string[] args, bool pipe)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exit = await KcAppTokenCommandLine.RunAsync(_provider, args, output, error, pipe);
        (_output, _error) = (output.ToString(), error.ToString());
        return exit;
    }

    private async Task<McpTokenRenewal> SecretAsync() => (await ReadAsync(_output)).ShouldNotBeNull();

    private async Task UseAsync()
    {
        await using var context = TestDatabase.CreateMcpContext();
        await context.Set<McpAccessToken>().ExecuteUpdateAsync(setters => setters.SetProperty(row => row.LastUsedUtc, _time.GetUtcNow().UtcDateTime));
    }

    private static async Task<List<McpAccessToken>> RowsAsync()
    {
        await using var context = TestDatabase.CreateMcpContext();
        return await context.Set<McpAccessToken>().AsNoTracking().ToListAsync();
    }

    private ServiceProvider Provider(string scope = "masked")
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<TimeProvider>(_time);
        services.AddDbContext<McpOnlyTestDbContext>(options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        services.AddCogiArtCommon<McpOnlyTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Mcp.Enabled = true;
            options.Mcp.SingleOwner = true;
            KcMcpOptionsTests.Valid(options.Mcp);
            options.Mcp.Scopes = ["masked", "titles", "real"];
            options.Mcp.DefaultScope = "masked";
            options.Mcp.ConfirmScopes = ["real"];
            options.Mcp.AppPartners = [new KcMcpAppPartner(App, "Partner app", scope)];
        });
        return services.BuildServiceProvider();
    }
}
