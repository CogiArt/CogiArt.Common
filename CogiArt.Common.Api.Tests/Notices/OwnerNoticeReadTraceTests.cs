// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.OwnerNotices;
using CogiArt.Common.Api.Retention;
using CogiArt.Common.Api.Tests.Architecture;
using CogiArt.Common.Api.Tests.Auth;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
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
    /// The rows of every kind, one of two ways: <c>Happen</c> produces the event, which writes them itself, or it is null and marking the
    /// notice as seen writes the one row. A new kind has to be entered here with one of the two.
    /// </summary>
    private static readonly IReadOnlyDictionary<OwnerSecurityNoticeKind, (int[] Rows, Func<OwnerNoticeRealEvents, Task>? Happen)> Traces =
        new Dictionary<OwnerSecurityNoticeKind, (int[], Func<OwnerNoticeRealEvents, Task>?)>
        {
            [OwnerSecurityNoticeKind.AppConnected] = ([10_000], events => events.ConnectAppAsync()),
            [OwnerSecurityNoticeKind.ConnectedToHouse] = ([10_101], null),
            [OwnerSecurityNoticeKind.AiAddressChanged] = ([10_004], events => events.MoveAiAddressAsync()),
            [OwnerSecurityNoticeKind.HouseCredentialsChanged] = ([10_103], null),
            [OwnerSecurityNoticeKind.HouseUnreachable] = ([10_104], null),
            [OwnerSecurityNoticeKind.HouseReachableAgain] = ([10_105], null),
            [OwnerSecurityNoticeKind.HouseLinkEnded] = ([10_106], null),
            [OwnerSecurityNoticeKind.HouseCredentialsNotNamed] = ([10_107], null),
            [OwnerSecurityNoticeKind.PasskeyAdded] = ([17], events => events.AddPasskeyAsync()),
            [OwnerSecurityNoticeKind.PasskeyRemoved] = ([18], events => events.RemovePasskeyAsync()),
            [OwnerSecurityNoticeKind.ConversationRetentionShortened] = ([11_030], null),
            [OwnerSecurityNoticeKind.PasswordChanged] = ([2], events => events.ChangePasswordAsync()),
            [OwnerSecurityNoticeKind.AuthenticatorChanged] = ([11, 12], events => events.SwitchAuthenticatorOnAndOffAsync()),
            [OwnerSecurityNoticeKind.RecoveryCodesRenewed] = ([13], events => events.RenewRecoveryCodesAsync()),
            [OwnerSecurityNoticeKind.EmergencyLinkCreated] = ([10_005], events => events.CreateEmergencyLinkAsync()),
            [OwnerSecurityNoticeKind.EmergencyLinkUsed] = ([10_006], events => events.UseEmergencyLinkAsync()),
        };

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TestCaseSource(nameof(AllKinds))]
    public async Task Every_kind_leaves_its_row_from_the_event_itself_or_from_marking_the_notice_as_seen(OwnerSecurityNoticeKind kind)
    {
        Traces.ContainsKey(kind).ShouldBeTrue($"{kind} has no row in the sign-in log: enter it in this table");
        var (rows, happen) = Traces[kind];
        if (happen is null)
        {
            await ShouldBeWrittenWhenSeenAsync(kind, rows.ShouldHaveSingleItem());
            return;
        }

        await using var events = new OwnerNoticeRealEvents();
        await happen(events);

        var written = await events.NewRowsAsync();
        foreach (var row in rows)
        {
            written.Count(entry => (int)entry.Kind == row && entry.Outcome == SignInEventOutcome.Succeeded)
                .ShouldBe(1, $"{kind}: row {row}");
        }

        var open = await OpenIdsAsync(kind);
        open.ShouldNotBeEmpty($"{kind}: the event told nothing, so marking it as seen proves nothing");
        await SeenAsync([.. open]);
        (await events.NewRowsAsync()).Count.ShouldBe(written.Count, $"{kind}: a second row on marking as seen");
    }

    [Test]
    public async Task Two_marks_at_the_same_moment_write_one_row_for_each_notice()
    {
        Guid[] ids =
        [
            await TellAsync(OwnerSecurityNoticeKind.ConnectedToHouse, "House"),
            await TellAsync(OwnerSecurityNoticeKind.HouseLinkEnded, "House"),
        ];
        var interceptor = new AfterReadInterceptor();
        await using var first = new OwnerNoticeAuthTestDbContext(new DbContextOptionsBuilder<OwnerNoticeAuthTestDbContext>(
            Options<OwnerNoticeAuthTestDbContext>()).AddInterceptors(interceptor).Options);
        await using var second = new OwnerNoticeAuthTestDbContext(Options<OwnerNoticeAuthTestDbContext>());
        Task? other = null;
        // The first has closed both rows and not committed yet: the second has to wait for them.
        interceptor.Once("UPDATE owner_notice", async () =>
        {
            other = Task.Run(() => Store(second, appSessions: false).MarkSeenAsync(ids));
            await OwnerRowLock.WaitForWaiterAsync(other);
            other.IsCompleted.ShouldBeFalse("the second mark did not overlap the first");
        });

        await Store(first, appSessions: false).MarkSeenAsync(ids);

        interceptor.Done.ShouldBeTrue();
        await other.ShouldNotBeNull();
        (await LogAsync()).Select(entry => (int)entry.Kind).ShouldBe([10_101, 10_106], ignoreOrder: true);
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
        if (Traces[kind].Happen is not null && !appSessionsOnly)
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
    public void Every_code_the_library_writes_has_its_name_in_the_four_languages()
    {
        SignInEventKind[] markers = [SignInEventKind.FirstAppKind, SignInEventKind.NoticeRead, SignInEventKind.ShorterRetentionRead];
        var codes = Enum.GetValues<SignInEventKind>().Except(markers).Select(kind => (int)kind)
            .Concat(AllKinds()
                .Where(kind => Traces[kind].Happen is null
                    || kind is OwnerSecurityNoticeKind.EmergencyLinkCreated or OwnerSecurityNoticeKind.EmergencyLinkUsed)
                .Select(kind => (int)SignInEventKind.NoticeRead + (int)kind))
            .Concat(KcConversationRetention.Choices.Select(days => (int)SignInEventKind.ShorterRetentionRead + days));
        var auth = Path.Combine(RepositoryPaths.RepositoryRoot(), "CogiArt.Common.Ui", "src", "auth");
        var names = NamesByCode(File.ReadAllText(Path.Combine(auth, "shared", "sign-in-event-keys.constants.ts")));

        codes.Where(code => !names.ContainsKey(code)).ShouldBeEmpty("codes without a name of their own");
        foreach (var language in new[] { "de", "en", "fr", "it" })
        {
            var texts = File.ReadAllText(Path.Combine(auth, "i18n", language + ".json"));
            codes.Select(code => names[code]).Where(key => !texts.Contains($"\"{key}\":", StringComparison.Ordinal))
                .ShouldBeEmpty(language);
        }
    }

    private static Dictionary<int, string> NamesByCode(string constants)
    {
        var list = Regex.Match(constants, @"SIGN_IN_EVENT_KIND_KEYS[^=]*= \[([^\]]*)\]").Groups[1].Value;
        var names = Regex.Matches(list, "'([^']+)'").Select((match, code) => (code, key: match.Groups[1].Value))
            .ToDictionary(entry => entry.code, entry => entry.key);
        foreach (Match match in Regex.Matches(constants, @"(?:_KIND = (\d+);\s+export const \w+_KEY = |^\s+(\d+): )'([^']+)'", RegexOptions.Multiline))
        {
            names.Add(int.Parse(match.Groups[1].Value + match.Groups[2].Value, CultureInfo.InvariantCulture), match.Groups[3].Value);
        }

        var shorter = Regex.Match(constants, @"SHORTER_RETENTION_READ_KEY = '([^']+)'").Groups[1].Value;
        foreach (var days in KcConversationRetention.Choices)
        {
            names.Add((int)SignInEventKind.ShorterRetentionRead + days, shorter);
        }

        return names;
    }

    [Test]
    public async Task A_notice_leaves_one_row_however_often_it_is_marked_and_no_second_one_after_a_newer_one_closed_it()
    {
        var older = await TellAsync(OwnerSecurityNoticeKind.HouseLinkEnded, "House", Happened.AddMinutes(-1));
        var newer = await TellAsync(OwnerSecurityNoticeKind.HouseLinkEnded, "House");

        (await LogAsync()).ShouldHaveSingleItem().OccurredUtc.ShouldBe(Happened.AddMinutes(-1));
        await SeenAsync(older);
        await SeenAsync(newer);
        await SeenAsync(newer);
        await SeenAsync(Guid.NewGuid());

        (await LogAsync()).Select(entry => entry.OccurredUtc).ShouldBe([Happened.AddMinutes(-1), Happened], ignoreOrder: true);
    }

    [TestCase(OwnerSecurityNoticeKind.ConnectedToHouse, false, 10_101)]
    [TestCase(OwnerSecurityNoticeKind.HouseCredentialsChanged, false, 10_103)]
    [TestCase(OwnerSecurityNoticeKind.HouseLinkEnded, false, 10_106)]
    [TestCase(OwnerSecurityNoticeKind.ConversationRetentionShortened, false, 11_030)]
    [TestCase(OwnerSecurityNoticeKind.EmergencyLinkCreated, true, 10_114)]
    [TestCase(OwnerSecurityNoticeKind.EmergencyLinkUsed, true, 10_115)]
    public async Task A_notice_closed_for_a_newer_one_of_its_name_has_its_row(
        OwnerSecurityNoticeKind kind, bool appSessions, int row)
    {
        var older = Guid.NewGuid();
        await TellAsync(older, kind, NameOf(kind), Happened.AddMinutes(-1), appSessions);
        (await LogAsync()).ShouldBeEmpty();

        await TellAsync(Guid.NewGuid(), kind, NameOf(kind), Happened, appSessions);
        await TellAsync(older, kind, NameOf(kind), Happened.AddMinutes(-1), appSessions);
        await SeenAsync(older, appSessions);

        var entry = (await LogAsync()).ShouldHaveSingleItem();
        ((int)entry.Kind).ShouldBe(row);
        entry.OccurredUtc.ShouldBe(Happened.AddMinutes(-1));
        (entry.Outcome, entry.Method, entry.Ip, entry.SessionId).ShouldBe((SignInEventOutcome.Succeeded, null, null, null));
    }

    [Test]
    public async Task A_notice_closed_to_keep_the_bound_of_open_ones_has_its_row()
    {
        for (var index = 0; index <= OwnerNoticeStore<OwnerNoticeAuthTestDbContext>.MaxOpenPerKind; index++)
        {
            await TellAsync(OwnerSecurityNoticeKind.ConnectedToHouse, "House " + index, Happened.AddMinutes(index));
        }

        var entry = (await LogAsync()).ShouldHaveSingleItem();
        ((int)entry.Kind).ShouldBe(10_101);
        entry.OccurredUtc.ShouldBe(Happened.AddMinutes(OwnerNoticeStore<OwnerNoticeAuthTestDbContext>.MaxOpenPerKind - 1));
    }

    [TestCaseSource(nameof(KindsWithoutARowOnReplacing))]
    public async Task A_notice_of_another_kind_that_is_closed_for_a_newer_one_writes_no_row(
        OwnerSecurityNoticeKind kind, bool appSessions)
    {
        await TellAsync(Guid.NewGuid(), kind, "Example", Happened.AddMinutes(-1), appSessions);
        await TellAsync(Guid.NewGuid(), kind, "Example", Happened, appSessions);

        (await OpenIdsAsync(kind)).Count.ShouldBe(1);
        (await LogAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_notice_marked_while_a_newer_one_closes_it_has_one_row()
    {
        var older = await TellAsync(OwnerSecurityNoticeKind.ConnectedToHouse, "House", Happened.AddMinutes(-1));
        var interceptor = new AfterReadInterceptor();
        await using var first = new OwnerNoticeAuthTestDbContext(new DbContextOptionsBuilder<OwnerNoticeAuthTestDbContext>(
            Options<OwnerNoticeAuthTestDbContext>()).AddInterceptors(interceptor).Options);
        await using var second = new OwnerNoticeAuthTestDbContext(Options<OwnerNoticeAuthTestDbContext>());
        Task? other = null;
        // The first has closed the row and not committed yet: the newer notice has to wait for it.
        interceptor.Once("UPDATE owner_notice", async () =>
        {
            other = Task.Run(() => Store(second, appSessions: false)
                .NoticeAsync(Guid.NewGuid(), OwnerSecurityNoticeKind.ConnectedToHouse, "House", Happened));
            await OwnerRowLock.WaitForWaiterAsync(other);
            other.IsCompleted.ShouldBeFalse("the newer notice did not overlap the mark");
        });

        await Store(first, appSessions: false).MarkSeenAsync([older]);

        interceptor.Done.ShouldBeTrue();
        await other.ShouldNotBeNull();
        (await LogAsync()).ShouldHaveSingleItem().OccurredUtc.ShouldBe(Happened.AddMinutes(-1));
    }

    [Test]
    public async Task Every_shorter_keeping_time_chosen_is_in_the_log()
    {
        await using var context = FullContext();
        var store = new OwnerConversationRetentionStore<FullTestDbContext>(context, TimeProvider.System);
        // From a year both of the following are shorter; a longer time counts at once and is no notice.
        await store.SetAsync(365, proven: true, CancellationToken.None);

        await store.SetAsync(5, proven: true, CancellationToken.None);
        (await LogAsync()).ShouldBeEmpty();
        await store.SetAsync(180, proven: true, CancellationToken.None);

        var replaced = (await LogAsync()).ShouldHaveSingleItem();
        ((int)replaced.Kind).ShouldBe(11_005);
        await SeenAsync([.. await OpenIdsAsync(OwnerSecurityNoticeKind.ConversationRetentionShortened)]);
        (await LogAsync()).Select(entry => (int)entry.Kind).ShouldBe([11_005, 11_180], ignoreOrder: true);
    }

    [Test]
    public async Task The_row_written_with_a_change_is_undone_with_it()
    {
        await WriteAsync(OwnerSecurityNoticeKind.ConversationRetentionShortened, "5", commit: true);

        await WriteAsync(OwnerSecurityNoticeKind.ConversationRetentionShortened, "30", commit: false);

        (await LogAsync()).ShouldBeEmpty();
        (await OpenIdsAsync(OwnerSecurityNoticeKind.ConversationRetentionShortened)).Count.ShouldBe(1);
    }

    [TestCase(OwnerSecurityNoticeKind.PasswordChanged)]
    [TestCase(OwnerSecurityNoticeKind.AuthenticatorChanged)]
    [TestCase(OwnerSecurityNoticeKind.RecoveryCodesRenewed)]
    [TestCase(OwnerSecurityNoticeKind.EmergencyLinkCreated)]
    [TestCase(OwnerSecurityNoticeKind.EmergencyLinkUsed)]
    public async Task A_counting_notice_that_is_replaced_writes_no_row(OwnerSecurityNoticeKind kind)
    {
        await WriteAsync(kind, value: null, commit: true);

        await WriteAsync(kind, value: null, commit: true);

        (await LogAsync()).ShouldBeEmpty();
        await using var context = new OwnerNoticeAuthTestDbContext(Options<OwnerNoticeAuthTestDbContext>());
        (await context.Set<OwnerNotice>().AsNoTracking().SingleAsync(notice => notice.SeenUtc == null)).Name.ShouldBe("2");
    }

    [Test]
    public async Task An_app_without_the_sign_in_log_replaces_a_notice_as_before()
    {
        await using var context = new OwnerNoticesTestDbContext(Options<OwnerNoticesTestDbContext>());
        foreach (var days in new[] { "5", "30" })
        {
            await using var transaction = await context.Database.BeginTransactionAsync();
            await OwnerNoticeWriter.WriteAsync(context, OwnerSecurityNoticeKind.ConversationRetentionShortened, Happened, days);
            await transaction.CommitAsync();
        }

        (await context.Set<OwnerNotice>().AsNoTracking().Where(notice => notice.SeenUtc == null).SingleAsync()).Name.ShouldBe("30");
        (await LogAsync()).ShouldBeEmpty();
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

    private static async Task ShouldBeWrittenWhenSeenAsync(OwnerSecurityNoticeKind kind, int row)
    {
        var id = await TellAsync(kind, NameOf(kind));
        (await LogAsync()).ShouldBeEmpty();

        await SeenAsync(id);

        var entry = (await LogAsync()).ShouldHaveSingleItem();
        ((int)entry.Kind).ShouldBe(row);
        entry.OccurredUtc.ShouldBe(Happened);
        (entry.Outcome, entry.Method, entry.Ip, entry.SessionId).ShouldBe((SignInEventOutcome.Succeeded, null, null, null));
    }

    private static async Task<List<Guid>> OpenIdsAsync(OwnerSecurityNoticeKind kind)
    {
        await using var context = new OwnerNoticeAuthTestDbContext(Options<OwnerNoticeAuthTestDbContext>());
        return await context.Set<OwnerNotice>().Where(notice => notice.Kind == kind && notice.SeenUtc == null)
            .Select(notice => notice.Id).ToListAsync();
    }

    /// <summary>One change as the library's own stores write it: the notice inside their transaction.</summary>
    private static async Task WriteAsync(OwnerSecurityNoticeKind kind, string? value, bool commit)
    {
        await using var context = new OwnerNoticeAuthTestDbContext(Options<OwnerNoticeAuthTestDbContext>());
        await using var transaction = await context.Database.BeginTransactionAsync();
        (await OwnerNoticeWriter.WriteAsync(context, kind, Happened, value)).ShouldBeTrue();
        if (commit)
        {
            await transaction.CommitAsync();
        }
    }

    private static FullTestDbContext FullContext() => new(Options<FullTestDbContext>());

    private static IEnumerable<OwnerSecurityNoticeKind> AllKinds() => Enum.GetValues<OwnerSecurityNoticeKind>();

    private static IEnumerable<TestCaseData> KindsWithoutARowOnReplacing()
    {
        OwnerSecurityNoticeKind[] withRow =
        [
            OwnerSecurityNoticeKind.ConnectedToHouse, OwnerSecurityNoticeKind.HouseCredentialsChanged,
            OwnerSecurityNoticeKind.HouseLinkEnded, OwnerSecurityNoticeKind.ConversationRetentionShortened,
            OwnerSecurityNoticeKind.EmergencyLinkCreated, OwnerSecurityNoticeKind.EmergencyLinkUsed,
        ];
        foreach (var kind in AllKinds().Except(withRow))
        {
            yield return new TestCaseData(kind, false);
            yield return new TestCaseData(kind, true);
        }

        // Without sessions of its own the app writes the row of a link where it happens.
        yield return new TestCaseData(OwnerSecurityNoticeKind.EmergencyLinkCreated, false);
        yield return new TestCaseData(OwnerSecurityNoticeKind.EmergencyLinkUsed, false);
    }

    private static async Task TellAsync(Guid id, OwnerSecurityNoticeKind kind, string name, DateTime happened, bool appSessions)
    {
        await using var context = new OwnerNoticeAuthTestDbContext(Options<OwnerNoticeAuthTestDbContext>());
        await Store(context, appSessions).NoticeAsync(id, kind, name, happened);
    }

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

    private static Task SeenAsync(Guid id, bool appSessions = false) => SeenAsync([id], appSessions);

    private static async Task SeenAsync(Guid[] ids, bool appSessions = false)
    {
        await using var context = new OwnerNoticeAuthTestDbContext(Options<OwnerNoticeAuthTestDbContext>());
        await Store(context, appSessions).MarkSeenAsync(ids);
    }

    private static async Task<List<SignInEvent>> LogAsync()
    {
        await using var context = new OwnerNoticeAuthTestDbContext(Options<OwnerNoticeAuthTestDbContext>());
        return await context.Set<SignInEvent>().AsNoTracking().ToListAsync();
    }
}
