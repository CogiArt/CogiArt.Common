// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using Klacks.Common.Api.Auth.Throttle;
using Klacks.Common.Api.Devices.Pairing;
using Klacks.Common.Api.Core;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Common.Api.Tests.Devices;

/// <summary>
/// The pairing code and its store: 8 characters of Crockford Base32 without I, L, O, U, shown as two groups, typed in any case with or
/// without the separator; only an HMAC under a key drawn per process is kept (a plain SHA-256 never matches); one waiting code per owner,
/// a new one replaces it; every try counts on every waiting code before the comparison and the fifth wrong one burns it; a code is taken
/// once even by parallel tries; a reserved code that could not be used goes back without its own count; an expired code is refused.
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
        store.Reserve(HashOf(second), Now).Code.ShouldNotBeNull();
    }

    [Test]
    public void The_fifth_wrong_try_burns_the_code_and_the_fourth_does_not()
    {
        var store = Store();
        var code = store.Create(1, Session, null, "fetch", Now, Lifetime);
        for (var wrong = 0; wrong < 4; wrong++)
        {
            store.Reserve(WrongHash(), Now).Burnt.ShouldBeEmpty();
        }

        store.Status(1, Now).State.ShouldBe(PairingCodeState.Waiting);
        store.Reserve(WrongHash(), Now).Burnt.ShouldBe([1]);
        store.Status(1, Now).State.ShouldBe(PairingCodeState.Burnt);
        store.Reserve(HashOf(code), Now).Code.ShouldBeNull();
    }

    [Test]
    public void A_released_code_waits_again_without_its_own_count()
    {
        var store = Store();
        var code = store.Create(1, Session, null, "fetch", Now, Lifetime);
        for (var wrong = 0; wrong < 4; wrong++)
        {
            store.Reserve(WrongHash(), Now);
        }

        store.Release(store.Reserve(HashOf(code), Now).Code.ShouldNotBeNull());

        store.Status(1, Now).State.ShouldBe(PairingCodeState.Waiting);
        store.Reserve(HashOf(code), Now).Code.ShouldNotBeNull();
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

    private static PendingPairingCodeStore Store() => new(Options.Create(new KlacksCommonOptions()));

    private static string HashOf(string shownCode) => PairingCodeGenerator.Hash(PairingCodeGenerator.Normalize(shownCode)!);

    private static string WrongHash() => PairingCodeGenerator.Hash(PairingCodeGenerator.NewCode());
}
