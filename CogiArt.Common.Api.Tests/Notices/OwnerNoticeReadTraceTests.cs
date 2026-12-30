// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.OwnerNotices;
using CogiArt.Common.Api.Tests.Architecture;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Notices;

/// <summary>Every kind of notice leaves a row in the sign-in log that stays after the notice was marked as seen.</summary>
[TestFixture]
[NonParallelizable]
public class OwnerNoticeReadTraceTests
{
    private const string Days = "30";
    private static readonly DateTime Happened = new(2026, 3, 1, 8, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// The row of every kind: written when the notice is marked as seen, or (false) where the change itself happens. A new kind has to be
    /// entered here.
    /// </summary>
    private static readonly IReadOnlyDictionary<OwnerSecurityNoticeKind, (int Row, bool WhenSeen)> Rows =
        new Dictionary<OwnerSecurityNoticeKind, (int, bool)>
        {
            [OwnerSecurityNoticeKind.AppConnected] = ((int)SignInEventKind.AppConnected, false),
            [OwnerSecurityNoticeKind.ConnectedToHouse] = (10_101, true),
            [OwnerSecurityNoticeKind.AiAddressChanged] = ((int)SignInEventKind.AiAddressChanged, false),
            [OwnerSecurityNoticeKind.HouseCredentialsChanged] = (10_103, true),
            [OwnerSecurityNoticeKind.HouseUnreachable] = (10_104, true),
            [OwnerSecurityNoticeKind.HouseReachableAgain] = (10_105, true),
            [OwnerSecurityNoticeKind.HouseLinkEnded] = (10_106, true),
            [OwnerSecurityNoticeKind.HouseCredentialsNotNamed] = (10_107, true),
            [OwnerSecurityNoticeKind.PasskeyAdded] = ((int)SignInEventKind.PasskeyAdded, false),
            [OwnerSecurityNoticeKind.PasskeyRemoved] = ((int)SignInEventKind.PasskeyRemoved, false),
            [OwnerSecurityNoticeKind.ConversationRetentionShortened] = (11_030, true),
            [OwnerSecurityNoticeKind.PasswordChanged] = ((int)SignInEventKind.PasswordChange, false),
            [OwnerSecurityNoticeKind.AuthenticatorChanged] = ((int)SignInEventKind.TotpEnabled, false),
            [OwnerSecurityNoticeKind.RecoveryCodesRenewed] = ((int)SignInEventKind.RecoveryCodesRenewed, false),
            [OwnerSecurityNoticeKind.EmergencyLinkCreated] = ((int)SignInEventKind.EmergencyLinkCreated, false),
            [OwnerSecurityNoticeKind.EmergencyLinkUsed] = ((int)SignInEventKind.EmergencyLinkUsed, false),
        };

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TestCaseSource(nameof(AllKinds))]
    public async Task Marking_a_notice_as_seen_leaves_a_row_of_the_kind_dated_when_it_happened(OwnerSecurityNoticeKind kind)
    {
        Rows.ContainsKey(kind).ShouldBeTrue($"{kind} has no row in the sign-in log: enter it in this table");
        var (row, whenSeen) = Rows[kind];
        var id = await TellAsync(kind, NameOf(kind));
        (await LogAsync()).ShouldBeEmpty();

        await SeenAsync(id);

        var log = await LogAsync();
        if (!whenSeen)
        {
            log.ShouldBeEmpty();
            return;
        }

        var entry = log.ShouldHaveSingleItem();
        ((int)entry.Kind).ShouldBe(row);
        entry.OccurredUtc.ShouldBe(Happened);
        (entry.Outcome, entry.Method, entry.Ip, entry.SessionId).ShouldBe((SignInEventOutcome.Succeeded, null, null, null));
    }

    [TestCase(OwnerSecurityNoticeKind.EmergencyLinkCreated)]
    [TestCase(OwnerSecurityNoticeKind.EmergencyLinkUsed)]
    public async Task An_app_with_sessions_of_its_own_writes_no_row_with_the_link_so_reading_writes_it(OwnerSecurityNoticeKind kind)
    {
        var id = await TellAsync(kind, "1");

        await SeenAsync(id, appSessions: true);

        ((int)(await LogAsync()).ShouldHaveSingleItem().Kind).ShouldBe(10_100 + (int)kind);
    }

    [TestCaseSource(nameof(AllKinds))]
    public void Every_row_written_on_reading_has_its_text_in_the_four_languages(OwnerSecurityNoticeKind kind)
    {
        var appSessionsOnly = kind is OwnerSecurityNoticeKind.EmergencyLinkCreated or OwnerSecurityNoticeKind.EmergencyLinkUsed;
        if (!Rows[kind].WhenSeen && !appSessionsOnly)
        {
            return;
        }

        var auth = Path.Combine(RepositoryPaths.RepositoryRoot(), "CogiArt.Common.Ui", "src", "auth");
        var key = "auth.log.kind.read-" + Regex.Replace(kind.ToString(), "(?<=.)[A-Z]", "-$0").ToLowerInvariant();
        var constants = File.ReadAllText(Path.Combine(auth, "shared", "sign-in-event-keys.constants.ts"));
        if (kind == OwnerSecurityNoticeKind.ConversationRetentionShortened)
        {
            constants.ShouldContain($"'{key}'");
        }
        else
        {
            constants.ShouldContain($"{10_100 + (int)kind}: '{key}'");
        }

        foreach (var language in new[] { "de", "en", "fr", "it" })
        {
            File.ReadAllText(Path.Combine(auth, "i18n", language + ".json")).ShouldContain($"\"{key}\"");
        }
    }

    [Test]
    public async Task A_notice_leaves_one_row_however_often_it_is_marked_and_none_when_a_newer_one_closed_it()
    {
        var older = await TellAsync(OwnerSecurityNoticeKind.HouseLinkEnded, "House", Happened.AddMinutes(-1));
        var newer = await TellAsync(OwnerSecurityNoticeKind.HouseLinkEnded, "House");

        await SeenAsync(older);
        (await LogAsync()).ShouldBeEmpty();
        await SeenAsync(newer);
        await SeenAsync(newer);
        await SeenAsync(Guid.NewGuid());

        (await LogAsync()).ShouldHaveSingleItem().OccurredUtc.ShouldBe(Happened);
    }

    [Test]
    public async Task An_app_without_the_sign_in_log_marks_a_notice_as_before()
    {
        var id = await TellAsync(OwnerSecurityNoticeKind.ConnectedToHouse, "House");
        await using var context = new OwnerNoticesTestDbContext(Options<OwnerNoticesTestDbContext>());

        await Store(context, appSessions: false).MarkSeenAsync([id]);

        (await context.Set<OwnerNotice>().SingleAsync()).SeenUtc.ShouldNotBeNull();
        (await LogAsync()).ShouldBeEmpty();
    }

    private static IEnumerable<OwnerSecurityNoticeKind> AllKinds() => Enum.GetValues<OwnerSecurityNoticeKind>();

    private static string NameOf(OwnerSecurityNoticeKind kind) =>
        kind == OwnerSecurityNoticeKind.ConversationRetentionShortened ? Days : "Example";

    private static DbContextOptions<TContext> Options<TContext>() where TContext : DbContext =>
        new DbContextOptionsBuilder<TContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options;

    private static OwnerNoticeStore<TContext> Store<TContext>(TContext context, bool appSessions) where TContext : DbContext =>
        new(context, TimeProvider.System, Microsoft.Extensions.Options.Options.Create(
            new CogiArtCommonOptions { AppLink = { SignInOnlyEnabled = appSessions } }));

    private static async Task<Guid> TellAsync(OwnerSecurityNoticeKind kind, string name, DateTime? happened = null)
    {
        var id = Guid.NewGuid();
        await using var context = new OwnerNoticeAuthTestDbContext(Options<OwnerNoticeAuthTestDbContext>());
        await Store(context, appSessions: false).NoticeAsync(id, kind, name, happened ?? Happened);
        return id;
    }

    private static async Task SeenAsync(Guid id, bool appSessions = false)
    {
        await using var context = new OwnerNoticeAuthTestDbContext(Options<OwnerNoticeAuthTestDbContext>());
        await Store(context, appSessions).MarkSeenAsync([id]);
    }

    private static async Task<List<SignInEvent>> LogAsync()
    {
        await using var context = new OwnerNoticeAuthTestDbContext(Options<OwnerNoticeAuthTestDbContext>());
        return await context.Set<SignInEvent>().AsNoTracking().ToListAsync();
    }
}
