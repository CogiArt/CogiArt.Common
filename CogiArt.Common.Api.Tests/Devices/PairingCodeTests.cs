// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Devices.Pairing;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Devices;

/// <summary>
/// The pairing code and its store: 8 characters of Crockford Base32 without I, L, O, U, shown as two groups, typed in any case with or
/// without the separator; only an HMAC under a key drawn per process is kept (a plain SHA-256 never matches); one waiting code per owner,
/// a new one replaces it; every try counts on every waiting code before the comparison and the 50th wrong one burns it; after a wrong try
/// every try for one second is refused before any code counts (all addresses together); a code is taken once even by parallel tries; a reserved code that could not be used goes back without its own count; an expired code is refused.
/// </summary>
[TestFixture]
public class PairingCodeTests
{
    private static readonly DateTime Now = new(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);
    private static readonly Guid Session = Guid.NewGuid();

    [Test]
    public void A_code_has_eight_characters_of_the_alphabet_and_is_shown_in_two_groups()
    {
        var code = PairingCodeGenerator.NewCode();

        code.Length.ShouldBe(8);
        code.All(character => PairingCodeGenerator.Alphabet.Contains(character)).ShouldBeTrue();
        PairingCodeGenerator.Alphabet.ShouldNotContain('I');
        PairingCodeGenerator.Alphabet.ShouldNotContain('O');
        PairingCodeGenerator.Format(code).ShouldBe(code[..4] + "-" + code[4..]);
    }

    [TestCase("abcd-efgh", "ABCDEFGH")]
    [TestCase(" AB CD EF GH ", "ABCDEFGH")]
    [TestCase("ABCDEFG", null)]
    [TestCase("ABCDEFGI", null)]
    [TestCase("", null)]
    public void Typed_codes_are_normalised_or_refused(string typed, string? expected) =>
        PairingCodeGenerator.Normalize(typed).ShouldBe(expected);

    [Test]
    public void A_plain_sha256_of_the_code_never_matches()
    {
        var store = Store();
        var code = store.Create(1, Session, null, "fetch", Now, Lifetime);
        var plain = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(PairingCodeGenerator.Normalize(code)!)));

        PairingCodeGenerator.Hash(PairingCodeGenerator.Normalize(code)!).ShouldNotBe(plain);
        store.Reserve(plain, Now).Code.ShouldBeNull();
    }

    [Test]
    public void A_right_code_is_reserved_once_and_completed()
    {
        var store = Store();
        var code = store.Create(1, Session, "Office", "fetch", Now, Lifetime);
        var reserved = store.Reserve(HashOf(code), Now).Code.ShouldNotBeNull();
        var deviceId = Guid.NewGuid();

        reserved.OwnerId.ShouldBe(1);
        reserved.SessionId.ShouldBe(Session);
        reserved.Label.ShouldBe("Office");
        reserved.Scope.ShouldBe("fetch");
        store.Reserve(HashOf(code), Now).Code.ShouldBeNull();
        store.Complete(reserved, deviceId);
        store.Status(1, Now).ShouldBe(new PairingCodeStatus(PairingCodeState.Paired, reserved.ExpiresUtc, deviceId));
    }

    [Test]
    public void A_new_code_replaces_the_waiting_one()
    {
        var store = Store();
        var first = store.Create(1, Session, null, "fetch", Now, Lifetime);
        var second = store.Create(1, Session, null, "fetch", Now, Lifetime);

        store.Reserve(HashOf(first), Now).Code.ShouldBeNull();
        store.Reserve(HashOf(second), Second(1)).Code.ShouldNotBeNull();
    }

    [Test]
    public void The_fiftieth_wrong_try_burns_the_code_and_the_forty_ninth_does_not()
    {
        var store = Store();
        var code = store.Create(1, Session, null, "fetch", Now, Lifetime);
        for (var wrong = 1; wrong < 50; wrong++)
        {
            store.Reserve(WrongHash(), Second(wrong)).Burnt.ShouldBeEmpty();
        }

        store.Status(1, Second(49)).State.ShouldBe(PairingCodeState.Waiting);
        store.Reserve(WrongHash(), Second(50)).Burnt.ShouldBe([1]);
        store.Status(1, Second(50)).State.ShouldBe(PairingCodeState.Burnt);
        store.Reserve(HashOf(code), Second(51)).Code.ShouldBeNull();
    }

    [Test]
    public void Tries_within_a_second_of_a_wrong_one_are_refused_before_any_code_counts()
    {
        var store = Store(maxFailures: 2);
        var code = store.Create(1, Session, null, "fetch", Now, Lifetime);
        store.Reserve(WrongHash(), Now).RetryAfter.ShouldBeNull();

        for (var flood = 0; flood < 20; flood++)
        {
            store.Reserve(WrongHash(), Now.AddMilliseconds(500)).RetryAfter.ShouldBe(TimeSpan.FromMilliseconds(500));
        }

        var refusedRight = store.Reserve(HashOf(code), Now.AddMilliseconds(999));
        (refusedRight.Code, refusedRight.RetryAfter).ShouldBe((null, TimeSpan.FromMilliseconds(1)));
        store.Status(1, Second(1)).State.ShouldBe(PairingCodeState.Waiting);
        store.Reserve(HashOf(code), Second(1)).Code.ShouldNotBeNull();
    }

    [Test]
    public void A_right_try_does_not_hold_back_the_next_one()
    {
        var store = Store();
        var first = store.Create(1, Session, null, "fetch", Now, Lifetime);
        var second = store.Create(2, Session, null, "fetch", Now, Lifetime);

        store.Reserve(HashOf(first), Now).Code.ShouldNotBeNull();
        store.Reserve(HashOf(second), Now).Code.ShouldNotBeNull();
    }

    [Test]
    public void A_released_code_waits_again_without_its_own_count()
    {
        var store = Store(maxFailures: 3);
        var code = store.Create(1, Session, null, "fetch", Now, Lifetime);
        store.Reserve(WrongHash(), Now);
        store.Reserve(WrongHash(), Second(1));

        store.Release(store.Reserve(HashOf(code), Second(2)).Code.ShouldNotBeNull());

        store.Status(1, Second(2)).State.ShouldBe(PairingCodeState.Waiting);
        store.Reserve(HashOf(code), Second(3)).Code.ShouldNotBeNull();
    }

    [Test]
    public void An_expired_code_is_refused_and_shown_as_expired()
    {
        var store = Store();
        var code = store.Create(1, Session, null, "fetch", Now, Lifetime);

        store.Reserve(HashOf(code), Now + Lifetime).Code.ShouldBeNull();
        store.Status(1, Now + Lifetime).State.ShouldBe(PairingCodeState.Expired);
    }

    [Test]
    public void A_cancelled_code_is_gone()
    {
        var store = Store();
        var code = store.Create(1, Session, null, "fetch", Now, Lifetime);
        store.Cancel(1);

        store.Reserve(HashOf(code), Now).Code.ShouldBeNull();
        store.Status(1, Now).State.ShouldBe(PairingCodeState.None);
    }

    [Test]
    public void Ending_every_code_burns_waiting_and_reserved_ones_and_a_late_completion_learns_it()
    {
        var store = Store();
        var waiting = store.Create(1, Session, null, "fetch", Now, Lifetime);
        var reservedCode = store.Create(2, Session, null, "fetch", Now, Lifetime);
        var reserved = store.Reserve(HashOf(reservedCode), Now).Code.ShouldNotBeNull();

        ((IPairingCodeRevoker)store).EndAll().ShouldBe(2);

        store.Complete(reserved, Guid.NewGuid()).ShouldBeFalse();
        store.Status(1, Now).State.ShouldBe(PairingCodeState.None);
        store.Reserve(HashOf(waiting), Second(1)).Code.ShouldBeNull();
        ((IPairingCodeRevoker)store).EndAll().ShouldBe(0);
    }

    [Test]
    public void A_code_replaced_while_reserved_is_never_completed_and_the_new_one_waits()
    {
        var store = Store();
        var first = store.Create(1, Session, null, "fetch", Now, Lifetime);
        var reserved = store.Reserve(HashOf(first), Now).Code.ShouldNotBeNull();
        var second = store.Create(1, Session, null, "fetch", Now, Lifetime);

        store.Complete(reserved, Guid.NewGuid()).ShouldBeFalse();
        store.Status(1, Now).State.ShouldBe(PairingCodeState.Waiting);
        store.Reserve(HashOf(second), Now).Code.ShouldNotBeNull();
    }

    [Test]
    public void A_code_cancelled_while_reserved_is_never_completed()
    {
        var store = Store();
        var code = store.Create(1, Session, null, "fetch", Now, Lifetime);
        var reserved = store.Reserve(HashOf(code), Now).Code.ShouldNotBeNull();

        store.Cancel(1).ShouldBeTrue();

        store.Complete(reserved, Guid.NewGuid()).ShouldBeFalse();
        store.Status(1, Now).State.ShouldBe(PairingCodeState.None);
    }

    [Test]
    public void The_pause_after_a_wrong_try_can_be_read_without_counting()
    {
        var store = Store();
        var code = store.Create(1, Session, null, "fetch", Now, Lifetime);
        store.PausedFor(Now).ShouldBeNull();
        store.Reserve(WrongHash(), Now);

        for (var look = 0; look < 100; look++)
        {
            store.PausedFor(Now.AddMilliseconds(500)).ShouldBe(TimeSpan.FromMilliseconds(500));
        }

        store.PausedFor(Second(1)).ShouldBeNull();
        store.Reserve(HashOf(code), Second(1)).Code.ShouldNotBeNull();
    }

    [Test]
    public async Task Parallel_tries_with_the_right_code_reserve_it_once()
    {
        var store = Store();
        var code = store.Create(1, Session, null, "fetch", Now, Lifetime);

        var results = await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => Task.Run(() => store.Reserve(HashOf(code), Now).Code)));

        results.Count(result => result is not null).ShouldBe(1);
    }

    [Test]
    public void The_pairing_address_counter_uses_the_address_rule_and_its_own_prefix()
    {
        var counter = AuthThrottleCounters.ForPairingAddress("2001:db8:1:2:3:4:5:6");

        counter.Key.ShouldBe("pair:ip:2001:db8:1:2::/64");
        counter.Policy.ShouldBe(AuthThrottleCounters.AddressPolicy);
        counter.Scope.ShouldBe(AuthThrottleScope.PairingAddress);
        AuthThrottleCounters.AddressKeyPrefixes.ShouldContain(AuthThrottleCounters.PairingAddressKeyPrefix);
    }

    private static PendingPairingCodeStore Store(int? maxFailures = null)
    {
        var options = new CogiArtCommonOptions();
        options.Devices.MaxPairingFailures = maxFailures ?? options.Devices.MaxPairingFailures;
        return new PendingPairingCodeStore(Options.Create(options));
    }

    private static DateTime Second(int seconds) => Now.AddSeconds(seconds);

    private static string HashOf(string shownCode) => PairingCodeGenerator.Hash(PairingCodeGenerator.Normalize(shownCode)!);

    private static string WrongHash() => PairingCodeGenerator.Hash(PairingCodeGenerator.NewCode());
}
