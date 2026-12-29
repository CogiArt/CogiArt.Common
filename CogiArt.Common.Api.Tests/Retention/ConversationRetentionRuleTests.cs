// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Retention;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Retention;

/// <summary>By how many days a deletion run of a following app may delete, for every combination.</summary>
[TestFixture]
public class ConversationRetentionRuleTests
{
    private const int Unreadable = 0;
    private static readonly DateTime Now = new(2026, 3, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly int[] Choices = [5, 30, 92, 180, 365];
    private static readonly int[] Kepts = [.. Choices, Unreadable];

    private static readonly TimeSpan?[] Ages =
        [TimeSpan.Zero, new TimeSpan(23, 59, 0), TimeSpan.FromHours(24), TimeSpan.FromDays(400), null];

    private static IEnumerable<TestCaseData> Answers()
    {
        foreach (var days in Choices)
        {
            yield return Case($"{days} chosen", new ConversationRetentionAnswer(ConversationRetentionAnswerKind.Value, days, true, true));
            yield return Case($"{days} unchosen", new ConversationRetentionAnswer(ConversationRetentionAnswerKind.Value, days, false, true));
            yield return Case($"{days} preview", new ConversationRetentionAnswer(ConversationRetentionAnswerKind.Value, days, true, false));
        }

        yield return Case("silent", ConversationRetentionAnswer.Silent);
        yield return Case("revoked", Read(AppLinkAnswerStates.Revoked));
        yield return Case("404", ConversationRetentionAnswer.Read(new AppLinkSectionFetchResult(null, NotKnown: true), taken: true));
        yield return Case("no link", ConversationRetentionAnswer.NoHouse);
        static TestCaseData Case(string name, ConversationRetentionAnswer answer) => new TestCaseData(answer).SetArgDisplayNames(name);
    }

    [TestCaseSource(nameof(Answers))]
    public void Every_combination_follows_the_rules(object given)
    {
        var answer = (ConversationRetentionAnswer)given;
        foreach (var keptOrNot in Kepts)
        {
            foreach (var age in Ages)
            {
                var kept = keptOrNot == Unreadable ? (int?)null : keptOrNot;
                var linked = age >= TimeSpan.FromHours(24);
                var confirmed = answer is { Kind: ConversationRetentionAnswerKind.Value, Chosen: true, Taken: true };

                var days = ConversationRetentionRule.DaysForRun(kept, answer, Now - age, Now);

                var where = $"kept {keptOrNot}, linked {age}";
                new int?[] { kept, answer.Days, 92, 365, null }.ShouldContain(days, where);
                // Shorter than kept only when the house confirmed exactly that in this run.
                if (days < kept)
                {
                    (confirmed && linked && days == answer.Days).ShouldBeTrue(where);
                }

                if (answer.Kind == ConversationRetentionAnswerKind.Silent)
                {
                    days.ShouldBe(365, where);
                }

                if (answer.Kind == ConversationRetentionAnswerKind.NoHouse)
                {
                    (days is null).ShouldBe(kept is null, where);
                    (days < 92).ShouldBeFalse(where);
                }

                // A longer or equal value counts, chosen or not; a confirmed one of a link a day old counts whatever it is.
                if (kept is not null && answer.Kind == ConversationRetentionAnswerKind.Value
                    && (answer.Days >= kept || (confirmed && linked)))
                {
                    days.ShouldBe(answer.Days, where);
                }

                // With nothing readable, only a confirmed value of a link a day old, or the longest, deletes anything.
                if (kept is null && answer.Kind == ConversationRetentionAnswerKind.Value)
                {
                    days.ShouldBe(confirmed && (linked || answer.Days == 365) ? answer.Days : null, where);
                }
            }
        }
    }

    [TestCase("{\"days\":180}")]
    [TestCase("{\"days\":180,\"chosen\":true}")]
    [TestCase("{\"days\":180,\"pendingDays\":30,\"pendingFromUtc\":\"2026-03-02T08:00:00Z\",\"chosen\":true,"
        + "\"linkId\":null,\"pendingLinkId\":\"6a0c9c1e-9a55-4f0e-8d2b-1b0f4b1f2a11\"}")]
    public void A_row_an_earlier_state_kept_reads_with_its_days_and_no_time_of_a_link(string row)
    {
        ConversationRetentionKeptContent.Read(Encoding.UTF8.GetBytes(row)).ShouldBe(new ConversationRetentionKeptContent(180));
    }

    [TestCase(365, "{\"days\":5,\"chosen\":true}", 0, 365)]
    [TestCase(365, "{\"days\":5,\"chosen\":true}", 24, 5)]
    [TestCase(30, "{\"days\":180,\"chosen\":true}", 0, 180)]
    [TestCase(30, "{\"days\":92}", 24, 92)]
    [TestCase(365, "{\"days\":5,\"chosen\":false}", 24, 365)]
    // The house answers, but not with one of the choices.
    [TestCase(30, "{\"days\":7,\"chosen\":true}", 24, 365)]
    // Linked just now and the house silent: the longest choice, not the kept value.
    [TestCase(30, null, 0, 365)]
    public void A_row_of_the_table(int kept, string? content, int linkedHours, int expected)
    {
        var answer = content is null
            ? ConversationRetentionAnswer.Read(new AppLinkSectionFetchResult(null, Unreachable: true), taken: true)
            : Read(AppLinkAnswerStates.Content, content);

        ConversationRetentionRule.DaysForRun(kept, answer, Now.AddHours(-linkedHours), Now).ShouldBe(expected);
    }

    private static ConversationRetentionAnswer Read(string state, string? content = null) =>
        ConversationRetentionAnswer.Read(
            new AppLinkSectionFetchResult(new AppLinkSharedAnswer
            {
                State = state,
                Content = content is null ? null : Encoding.UTF8.GetBytes(content),
            }),
            taken: true);
}
