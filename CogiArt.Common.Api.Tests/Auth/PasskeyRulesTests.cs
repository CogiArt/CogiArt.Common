// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Tests.Testing;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

[TestFixture]
public class PasskeyRulesTests
{
    private static readonly Guid Session = Guid.NewGuid();
    private static readonly DateTimeOffset Start = new(2026, 12, 26, 3, 0, 0, TimeSpan.Zero);

    [TestCase(0, 0, true)]
    [TestCase(0, 1, true)]
    [TestCase(5, 6, true)]
    [TestCase(5, 5, false)]
    [TestCase(5, 0, false)]
    public void The_counter_must_grow_unless_it_never_counts(long stored, long presented, bool accepted) =>
        PasskeyRules.IsSignCountAcceptable(stored, presented).ShouldBe(accepted);

    [TestCase(" Laptop ", "Laptop")]
    [TestCase("  ", null)]
    [TestCase(null, null)]
    [TestCase("a\nb", null)]
    public void A_name_is_trimmed_and_checked(string? typed, string? stored) => PasskeyRules.NormalizeName(typed).ShouldBe(stored);

    [Test]
    public void A_name_has_a_longest_length()
    {
        PasskeyRules.NormalizeName(new string('a', PasskeyDefaults.NameMaxLength)).ShouldNotBeNull();
        PasskeyRules.NormalizeName(new string('a', PasskeyDefaults.NameMaxLength + 1)).ShouldBeNull();
    }

    [TestCase("http://localhost:5210", false, true)]
    [TestCase("http://localhost:5210", true, false)]
    [TestCase("https://house.example.org", true, true)]
    [TestCase("https://house.example.org/", true, false)]
    [TestCase("https://house.example.org/page", true, false)]
    [TestCase("https://House.example.org", true, false)]
    [TestCase("http://house.example.org", false, false)]
    [TestCase("http://127.0.0.1:5210", false, false)]
    [TestCase("https://203.0.113.7", true, false)]
    [TestCase("localhost:5210", false, false)]
    [TestCase("", false, false)]
    public void An_origin_is_exactly_the_address_of_the_page(string origin, bool server, bool valid) =>
        PasskeyRules.IsOriginValid(origin, server).ShouldBe(valid);

    [Test]
    public void A_waiting_challenge_is_taken_once_and_the_oldest_makes_room()
    {
        var time = new ManualTimeProvider(Start);
        var store = new PasskeyChallengeStore(time);
        var ids = new List<string>();
        for (var number = 0; number <= PasskeyDefaults.MaxPendingChallenges; number++)
        {
            time.Advance(TimeSpan.FromMilliseconds(1));
            ids.Add(store.Add(new PendingPasskeyChallenge(Session, 1, 0, null, "{}", time.GetUtcNow().UtcDateTime.AddMinutes(1))));
        }

        store.Take(ids[0], Session, null).ShouldBeNull();
        store.Take(ids[1], Session, null).ShouldNotBeNull();
        store.Take(ids[1], Session, null).ShouldBeNull();
        store.Take(ids[^1], Guid.NewGuid(), null).ShouldBeNull();
        store.Take(ids[^1], Session, null).ShouldBeNull();
        store.Take(null, Session, null).ShouldBeNull();
    }
}
