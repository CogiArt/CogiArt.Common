// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Tests.Testing;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>A waiting set-up lives ten minutes, allows five attempts, is replaced by a new one under the same key and is taken once.</summary>
[TestFixture]
public class PendingTotpEnrolmentStoreTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public void A_set_up_allows_five_attempts_and_is_taken_once()
    {
        var time = new ManualTimeProvider(Start);
        var store = new InMemoryPendingTotpEnrolmentStore(time);
        var enrolment = new PendingTotpEnrolment("SECRET", Start.UtcDateTime.AddMinutes(10), null);
        store.Put("a", enrolment);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            store.ReserveAttempt("a", Start.UtcDateTime).ShouldBe(enrolment);
        }

        store.ReserveAttempt("a", Start.UtcDateTime).ShouldBeNull();
        store.Put("a", enrolment);
        store.TryRemove("a", enrolment).ShouldBeTrue();
        store.TryRemove("a", enrolment).ShouldBeFalse();
    }

    [Test]
    public void An_expired_set_up_is_gone()
    {
        var store = new InMemoryPendingTotpEnrolmentStore(new ManualTimeProvider(Start));
        store.Put("a", new PendingTotpEnrolment("SECRET", Start.UtcDateTime.AddMinutes(10), null));

        store.ReserveAttempt("a", Start.UtcDateTime.AddMinutes(10)).ShouldBeNull();
    }

    [Test]
    public void The_string_form_prints_no_secret() =>
        new PendingTotpEnrolment("SECRET", Start.UtcDateTime, "id").ToString().ShouldNotContain("SECRET");
}