// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Retention;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Retention;

/// <summary>Longer counts at once, shorter after 24 hours.</summary>
[TestFixture]
public class ConversationRetentionStateTests
{
    private static readonly DateTime Now = new(2026, 3, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Due = Now.AddHours(24);

    [Test]
    public void The_choices_and_the_default_are_fixed()
    {
        KcConversationRetention.Choices.ShouldBe([5, 30, 92, 180, 365]);
        KcConversationRetention.DefaultDays.ShouldBe(92);
        ConversationRetentionState.Default.InForce(Now).ShouldBe(92);
    }

    [TestCase(180)]
    [TestCase(365)]
    public void Longer_counts_at_once(int days) => ConversationRetentionState.Default.Request(days, Now).InForce(Now).ShouldBe(days);

    [Test]
    public void Shorter_counts_after_exactly_24_hours()
    {
        var state = ConversationRetentionState.Default.Request(30, Now);

        state.InForce(Now).ShouldBe(92);
        state.InForce(Due.AddTicks(-1)).ShouldBe(92);
        state.InForce(Due).ShouldBe(30);
        state.Waiting(Due.AddTicks(-1))!.PendingFromUtc.ShouldBe(Due);
        state.Waiting(Due).ShouldBeNull();
    }

    [Test]
    public void A_new_shorter_value_replaces_the_waiting_one_and_waits_anew()
    {
        var later = Now.AddHours(20);

        var state = ConversationRetentionState.Default.Request(30, Now).Request(5, later);

        state.InForce(Due).ShouldBe(92);
        state.InForce(later.AddHours(24)).ShouldBe(5);
    }

    [TestCase(92)]
    [TestCase(365)]
    public void The_same_or_a_longer_value_drops_the_waiting_one(int days)
    {
        var state = ConversationRetentionState.Default.Request(30, Now).Request(days, Now.AddHours(1));

        state.InForce(Due.AddDays(2)).ShouldBe(days);
        state.Waiting(Now.AddHours(1)).ShouldBeNull();
    }

    [Test]
    public void Taking_back_keeps_the_value_in_force() =>
        ConversationRetentionState.Default.Request(30, Now).TakeBack(Now.AddHours(1)).InForce(Due.AddDays(2)).ShouldBe(92);

    [Test]
    public void A_value_that_counts_already_is_not_undone_by_the_next_change()
    {
        var due = new ConversationRetentionState(365).Request(30, Now);

        due.TakeBack(Due).InForce(Due).ShouldBe(30);
        var next = due.Request(5, Due);
        next.InForce(Due).ShouldBe(30);
        next.InForce(Due.AddHours(24)).ShouldBe(5);
    }

    [Test]
    public void The_default_counts_as_chosen_only_once_the_owner_chose()
    {
        var nobody = ConversationRetentionState.Default;
        var waiting = nobody.Request(30, Now);

        nobody.IsChosen(Now).ShouldBeFalse();
        nobody.Request(92, Now).IsChosen(Now).ShouldBeTrue();
        waiting.IsChosen(Due.AddTicks(-1)).ShouldBeFalse();
        waiting.IsChosen(Due).ShouldBeTrue();
        waiting.TakeBack(Now).IsChosen(Due).ShouldBeFalse();
    }

    [Test]
    public void A_stored_value_outside_the_list_deletes_nothing_and_is_replaced_like_the_longest()
    {
        var state = new ConversationRetentionState(7);

        state.InForce(Now).ShouldBeNull();
        state.Request(30, Now).InForce(Now).ShouldBe(365);
    }

    [Test]
    public void A_waiting_value_outside_the_list_or_without_a_time_is_ignored()
    {
        new ConversationRetentionState(92, 1, Now).InForce(Due).ShouldBe(92);
        new ConversationRetentionState(92, 5).InForce(Due).ShouldBe(92);
    }
}
