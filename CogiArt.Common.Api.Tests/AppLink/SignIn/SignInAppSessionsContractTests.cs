// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Linked;
using NUnit.Framework;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>The contract check accepts sessions that keep the rules and names the rule of those that do not.</summary>
[TestFixture]
public sealed class SignInAppSessionsContractTests
{
    [Test]
    public async Task Sessions_that_keep_the_rules_pass()
    {
        var app = new FakeAppSessions();

        await Should.NotThrowAsync(() => SignInAppSessionsContract.CheckAsync(app, app.Now));
    }

    [Test]
    public async Task Sessions_that_hold_restricted_ones_pass_too()
    {
        var app = new FakeAppSessions { AcceptsRestricted = true };

        await Should.NotThrowAsync(() => SignInAppSessionsContract.CheckAsync(app, app.Now));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Sessions_that_take_the_proof_of_the_house_pass_too(bool holdsRestricted)
    {
        var app = new FakeAppSessions { TakesProofOfHouse = true, AcceptsRestricted = holdsRestricted };

        await Should.NotThrowAsync(() => SignInAppSessionsContract.CheckAsync(app, app.Now));
    }

    [Test]
    public async Task Sessions_of_an_app_without_a_door_of_its_own_pass_and_its_brake_is_not_asked_about_one()
    {
        var app = new FakeAppSessions { HasOwnDoor = false, BrakeHoldsOwnToo = true };

        await Should.NotThrowAsync(() => SignInAppSessionsContract.CheckAsync(app, app.Now));
    }

    [Test]
    public async Task Sessions_that_hold_the_session_of_an_emergency_link_pass_too()
    {
        var app = new FakeAppSessions { AcceptsEmergencyLink = true };

        await Should.NotThrowAsync(() => SignInAppSessionsContract.CheckAsync(app, app.Now));
    }

    private static readonly object[] Broken =
    [
        new object[] { (Action<FakeAppSessions>)(app => app.DerivedAreFresh = true), SignInAppSessionsContract.DerivedFresh },
        new object[] { (Action<FakeAppSessions>)(app => app.DisplacesOwn = true), SignInAppSessionsContract.OwnDisplaced },
        new object[] { (Action<FakeAppSessions>)(app => app.BrakesPerSession = true), SignInAppSessionsContract.NoSharedBrake },
        new object[] { (Action<FakeAppSessions>)(app => app.DerivedEndingEndsOwn = true), SignInAppSessionsContract.OwnEndedAsDerived },
        new object[] { (Action<FakeAppSessions>)(app => app.RevokesOwnById = true), SignInAppSessionsContract.OwnRevokedAsDerived },
        new object[] { (Action<FakeAppSessions>)(app => app.ForgetsTheEnd = true), SignInAppSessionsContract.CapNotStored },
        new object[] { (Action<FakeAppSessions>)(app => app.IgnoresDerivedUntil = true), SignInAppSessionsContract.DerivedEndedTooEarly },
        new object[] { (Action<FakeAppSessions>)(app => app.IgnoresOwnUntil = true), SignInAppSessionsContract.OwnEndedTooEarly },
        new object[] { (Action<FakeAppSessions>)(app => app.BrakeHoldsOwnToo = true), SignInAppSessionsContract.BrakeHoldsOwn },
        new object[]
        {
            (Action<FakeAppSessions>)(app => app.ShutWithoutMarks = SignInOwnWay.SignIn),
            SignInAppSessionsContract.OwnDoorShut + " (SignIn)",
        },
        new object[]
        {
            (Action<FakeAppSessions>)(app => (app.HasOwnDoor, app.OpenDespite) = (false, (SignInOwnWay.RecoveryCode, false, true))),
            SignInAppSessionsContract.OwnDoorOpen + " (RecoveryCode, setting False, row True)",
        },
        new object[]
        {
            (Action<FakeAppSessions>)(app => (app.HasOwnDoor, app.OpenDespite) = (false, (SignInOwnWay.Setup, true, false))),
            SignInAppSessionsContract.OwnDoorOpen + " (Setup, setting True, row False)",
        },
        new object[]
        {
            (Action<FakeAppSessions>)(app =>
            {
                app.Ways[SignInOwnWay.Passkey] = SignInOwnWayState.Shut;
                app.OpenDespite = (SignInOwnWay.Passkey, true, true);
            }),
            SignInAppSessionsContract.OwnDoorOpen + " (Passkey, setting True, row True)",
        },
        new object[]
        {
            (Action<FakeAppSessions>)(app => (app.HasOwnDoor, app.Ways[SignInOwnWay.Proof]) = (false, SignInOwnWayState.Open)),
            SignInAppSessionsContract.OwnDoorDeclaredOpen + " (Proof)",
        },
        new object[]
        {
            (Action<FakeAppSessions>)(app => (app.AcceptsRestricted, app.ForgetsTheRestriction) = (true, true)),
            SignInAppSessionsContract.RestrictedNotHeld,
        },
        Proof(app => app.ConfirmsNothing = true, SignInAppSessionsContract.ProofNotTaken),
        Proof(app => app.ConfirmsEnded = true, SignInAppSessionsContract.ProofOfEnded),
        Proof(app => (app.AcceptsRestricted, app.ConfirmsRestricted) = (true, true), SignInAppSessionsContract.ProofOfRestricted),
        Proof(app => (app.AcceptsRestricted, app.HidesTheRestriction) = (true, true), SignInAppSessionsContract.CurrentNotNamed),
        Proof(app => app.FindsAnySession = true, SignInAppSessionsContract.CurrentNotNamed),
        Proof(app => app.ConfirmEndsLater = true, SignInAppSessionsContract.ProofChangesMore),
        Proof(app => app.ConfirmsAsPasskey = true, SignInAppSessionsContract.ProofChangesMore),
        new object[] { (Action<FakeAppSessions>)(app => app.ConfirmsUndeclared = true), SignInAppSessionsContract.ProofUndeclared },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.EmergencyIgnoresStamp) = (true, true)), SignInAppSessionsContract.EmergencyStaleStampStored },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.EmergencyNeedsPlace) = (true, true)), SignInAppSessionsContract.EmergencyWithoutPlace },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.EmergencyDisplacesOwn) = (true, true)), SignInAppSessionsContract.EmergencyDisplacedOwn },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.EmergencyIsUnrestricted) = (true, true)), SignInAppSessionsContract.EmergencyNotRestricted },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.EmergencyIsFresh) = (true, true)), SignInAppSessionsContract.EmergencyFresh },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.EmergencyAddsPasskey) = (true, true)), SignInAppSessionsContract.EmergencyAddsPasskey },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.ForgetsTheEmergencyEnd) = (true, true)), SignInAppSessionsContract.EmergencyEndNotStored },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.EmergencyIsNotTold) = (true, true)), SignInAppSessionsContract.EmergencyNotTold },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.DerivedEndingEndsEmergency) = (true, true)), SignInAppSessionsContract.EmergencyEndedAsOther },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.EmergencyEndingEndsOwn) = (true, true)), SignInAppSessionsContract.OwnEndedAsEmergency },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.MissesEmergencyEnd) = (true, true)), SignInAppSessionsContract.EmergencyNotEnded },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.OwnEndingEndsEmergency) = (true, true)), SignInAppSessionsContract.EmergencyEndedAsOther },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.EmergencyOriginIsWrong) = (true, true)), SignInAppSessionsContract.EmergencyOriginNotNamed },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.ProofMakesEmergencyFresh) = (true, true)), SignInAppSessionsContract.EmergencyFreshAfterProof },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.EmergencyIsNotFound) = (true, true)), SignInAppSessionsContract.EmergencyNotFoundInRequest },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.EmergencyCountsAsUnrestricted) = (true, true)), SignInAppSessionsContract.EmergencyCountsAsUnrestricted },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.ShowsNoRoutes) = (true, true)), SignInAppSessionsContract.EmergencyRoutesNotShown },
        new object[] { (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.OwnSignInKeepsLinks) = (true, true)), SignInAppSessionsContract.OwnSignInKeepsEmergencyLinks },
        new object[]
        {
            (Action<FakeAppSessions>)(app => (app.AcceptsEmergencyLink, app.LeavesARouteOpen) = (true, true)),
            SignInAppSessionsContract.EmergencyRouteOpen + " ( closed-to-emergency)",
        },
    ];

    private static object[] Proof(Action<FakeAppSessions> broken, string rule) =>
    [
        (Action<FakeAppSessions>)(app =>
        {
            app.TakesProofOfHouse = true;
            broken(app);
        }),
        rule,
    ];

    [TestCaseSource(nameof(Broken))]
    public async Task A_broken_rule_is_named(object broken, string rule)
    {
        var app = new FakeAppSessions();
        ((Action<FakeAppSessions>)broken)(app);

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => SignInAppSessionsContract.CheckAsync(app, app.Now));

        failure.Message.ShouldBe(rule);
    }
}
