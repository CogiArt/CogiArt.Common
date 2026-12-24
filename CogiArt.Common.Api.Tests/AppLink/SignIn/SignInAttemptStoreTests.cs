// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>A caller can use up only its own few attempts; nobody else's gives way to it.</summary>
[TestFixture]
public class SignInAttemptStoreTests
{
    private const string Own = "127.0.0.1";

    private static readonly DateTime Now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private SignInAttemptStore _attempts = null!;

    [SetUp]
    public void SetUp() => _attempts = new SignInAttemptStore();

    [TearDown]
    public void TearDown() => _attempts.Dispose();

    [Test]
    public void The_oldest_attempt_of_the_same_address_gives_way()
    {
        var attempts = Enumerable.Range(0, SignInLimits.MaxOpenAttemptsPerAddress + 1).Select(_ => Add(Own)).ToList();

        Open(attempts[0]).ShouldBeFalse();
        attempts.Skip(1).ShouldAllBe(attempt => Open(attempt));
    }

    [Test]
    public void Another_address_uses_up_its_own_and_no_others()
    {
        var own = Add(Own);

        for (var index = 0; index < SignInLimits.MaxOpenAttempts * 2; index++)
        {
            Add("192.0.2.1");
        }

        Open(own).ShouldBeTrue();
    }

    [Test]
    public void When_all_are_open_a_new_address_is_refused_and_an_old_one_replaces_its_own()
    {
        var first = Add(Own);
        for (var index = 1; index < SignInLimits.MaxOpenAttempts; index++)
        {
            Add($"192.0.2.{index}");
        }

        TryAdd(Attempt("198.51.100.1")).ShouldBe(SignInAttemptAdmission.Full);
        Open(first).ShouldBeTrue();
        TryAdd(Attempt(Own)).ShouldBe(SignInAttemptAdmission.Added);
        Open(first).ShouldBeFalse();
    }

    [Test]
    public void A_proof_is_kept_once_per_session_and_beside_the_open_attempts()
    {
        var session = Guid.NewGuid();
        var first = Proof(session);
        var other = Proof(Guid.NewGuid());
        for (var index = 0; index < SignInLimits.MaxOpenAttempts; index++)
        {
            Add($"192.0.2.{index}");
        }

        TryAdd(first).ShouldBe(SignInAttemptAdmission.Added);
        TryAdd(other).ShouldBe(SignInAttemptAdmission.Added);
        var second = Proof(session);
        TryAdd(second).ShouldBe(SignInAttemptAdmission.Added);

        Open(first).ShouldBeFalse();
        Open(second).ShouldBeTrue();
        Open(other).ShouldBeTrue();
    }

    [Test]
    public void A_proof_takes_no_place_of_an_open_attempt()
    {
        var own = Add(Own);
        for (var index = 0; index < SignInLimits.MaxOpenAttempts; index++)
        {
            TryAdd(Proof(Guid.NewGuid())).ShouldBe(SignInAttemptAdmission.Added);
        }

        for (var index = 1; index < SignInLimits.MaxOpenAttemptsPerAddress; index++)
        {
            Add(Own);
        }

        Open(own).ShouldBeTrue();
        _attempts.Clear();
        _attempts.Find(own.Id, Now).ShouldBeNull();
    }

    private static SignInAttempt Proof(Guid sessionId) => Attempt(Own) with { Kind = SignInKind.Fresh, SessionId = sessionId };

    [Test]
    public void An_attempt_prepared_before_a_sign_out_is_dropped()
    {
        var generation = _attempts.Generation;
        _attempts.Clear();

        _attempts.TryAdd(Attempt(Own), generation).ShouldBe(SignInAttemptAdmission.Dropped);
    }

    private static SignInAttempt Attempt(string address) => new(Guid.NewGuid(), Guid.Empty, "hash", Now, address);

    private SignInAttemptAdmission TryAdd(SignInAttempt attempt) => _attempts.TryAdd(attempt, _attempts.Generation);

    private SignInAttempt Add(string address)
    {
        var attempt = Attempt(address);
        TryAdd(attempt).ShouldBe(SignInAttemptAdmission.Added);
        return attempt;
    }

    private bool Open(SignInAttempt attempt) => _attempts.Find(attempt.Id, Now) is not null;
}
