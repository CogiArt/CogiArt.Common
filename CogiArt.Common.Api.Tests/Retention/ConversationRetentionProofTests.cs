// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.OwnerNotices;
using CogiArt.Common.Api.Retention;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Retention;

/// <summary>
/// A shorter time deletes conversations for good, so it takes password and code of its own; a longer time and taking a waiting value
/// back are free. The notice is stored with the value.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ConversationRetentionProofTests
{
    private const string Path = "/" + ConversationRetentionRoutes.Retention;
    private static readonly DateTimeOffset Start = new(2026, 3, 1, 8, 0, 15, TimeSpan.Zero);
    private AuthTestHost _host = null!;
    private ManualTimeProvider _time = null!;
    private string _cookie = string.Empty;
    private byte[] _secret = [];

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _time = new ManualTimeProvider(Start);
        _host = await AuthTestHost.StartAsync<ConversationRetentionProofTestDbContext>(
            configure: auth => auth.OwnProofPerAction = true,
            time: _time,
            common: options =>
            {
                options.OwnerNotices.Enabled = true;
                options.ConversationRetention.Enabled = true;
            },
            map: app => app.MapCogiArtCommonConversationRetention(
                (route, _) => route.RequireScheme(KcAuthOptions.DefaultSchemeName)));
        _cookie = await _host.SetUpOwnerAsync();
        _secret = await EnrolAsync();
    }

    [TearDown]
    public async Task TearDown() => await _host.DisposeAsync();

    [Test]
    public async Task A_shorter_time_is_refused_without_proof_and_nothing_changes()
    {
        using var response = await PutAsync(30, proof: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([OwnProofTexts.HeaderValue]);
        (await ViewAsync()).PendingDays.ShouldBeNull();
        (await NoticesAsync()).ShouldNotContain(notice => notice.Kind == OwnerSecurityNoticeKind.ConversationRetentionShortened);
    }

    [Test]
    public async Task The_setting_says_that_a_change_here_takes_its_own_proof() =>
        (await ViewAsync()).ProofPerChange.ShouldBeTrue();

    [Test]
    public async Task A_wrong_password_shortens_nothing()
    {
        using var response = await PutAsync(30, Proof("not the password at all", NextCode()));

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await ViewAsync()).PendingDays.ShouldBeNull();
    }

    [Test]
    public async Task With_password_and_code_the_shorter_time_waits_and_is_told_in_the_same_transaction()
    {
        using var response = await PutAsync(30, Proof(AuthTestHost.Password, NextCode()));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        (await ViewAsync()).PendingDays.ShouldBe(30);
        var notice = (await NoticesAsync()).Single(notice => notice.Kind == OwnerSecurityNoticeKind.ConversationRetentionShortened);
        notice.Name.ShouldBe("30");
        (await TransactionOfAsync("owner_notice WHERE kind = 10")).ShouldBe(await TransactionOfAsync("owner_conversation_retention"));
    }

    [Test]
    public async Task A_longer_time_and_taking_back_need_no_proof()
    {
        using (var shortened = await PutAsync(30, Proof(AuthTestHost.Password, NextCode())))
        {
            shortened.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        using var back = await _host.SendAsync(HttpMethod.Delete, "/" + ConversationRetentionRoutes.Pending, cookie: _cookie);
        back.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var longer = await PutAsync(365, proof: null);
        longer.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await ViewAsync()).Days.ShouldBe(365);
    }

    private async Task<HttpResponseMessage> PutAsync(int days, string? proof)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, Path) { Content = JsonContent.Create(new { days }) };
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        request.Headers.Add("Cookie", _cookie);
        if (proof is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue(OwnProofTexts.Scheme, proof);
        }

        return await _host.Client.SendAsync(request);
    }

    private static string Proof(string password, string code) =>
        Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(new { password, code }));

    private async Task<byte[]> EnrolAsync()
    {
        // The first authenticator is begun with the password alone.
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/session/totp/enrolment") { Content = JsonContent.Create(new { }) };
        request.Headers.Add("Sec-Fetch-Site", "same-origin");
        request.Headers.Add("Cookie", _cookie);
        request.Headers.Authorization = new AuthenticationHeaderValue(
            OwnProofTexts.Scheme, Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(new { password = AuthTestHost.Password })));
        using var started = await _host.Client.SendAsync(request);
        started.StatusCode.ShouldBe(HttpStatusCode.OK, await started.Content.ReadAsStringAsync());
        var text = JsonDocument.Parse(await started.Content.ReadAsStringAsync()).RootElement.GetProperty("secret").GetString()!;
        Base32.TryDecode(text, out var secret).ShouldBeTrue();
        _secret = secret;
        (await _host.PostAsync("/api/session/totp", new { code = NextCode() }, _cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
        return secret;
    }

    // A code works once.
    private string NextCode()
    {
        _time.Advance(TimeSpan.FromSeconds(30));
        return Totp.Code(_secret, Totp.StepAt(_time.GetUtcNow().UtcDateTime));
    }

    private async Task<ConversationRetentionView> ViewAsync()
    {
        using var response = await _host.GetAsync(Path, _cookie);
        return (await response.Content.ReadFromJsonAsync<ConversationRetentionView>())!;
    }

    private static FullTestDbContext Context() => new(
        new DbContextOptionsBuilder<FullTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);

    private static async Task<List<OwnerNotice>> NoticesAsync()
    {
        await using var context = Context();
        return await context.Set<OwnerNotice>().AsNoTracking().Where(notice => notice.SeenUtc == null).ToListAsync();
    }

    private static async Task<long> TransactionOfAsync(string rows)
    {
        await using var context = Context();
        var sql = $"SELECT max(xmin::text::bigint) AS \"Value\" FROM {rows}";
        return await context.Database.SqlQueryRaw<long>(sql).SingleAsync();
    }
}
