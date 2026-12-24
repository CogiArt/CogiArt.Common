// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The rules of <see cref="ISignInAppSessions"/> that can be checked from outside. An app runs this in its own tests against its
/// implementation, on an empty store with an owner.
/// </summary>
public static class SignInAppSessionsContract
{
    public const string StaleStampStored = "A session was stored although the owner's stamp had changed.";
    public const string DerivedNotActive = "A stored derived session is not active.";
    public const string DerivedFresh = "A derived session counts as freshly confirmed.";
    public const string CapIgnored = "A derived session outlives the latest end it was given.";
    public const string OwnDoorShut = "Without a mark of the house the right credential does not get through the app's own door.";
    public const string OwnDoorOpen = "A mark of the house is set, and a way of the app's own door still lets the owner through.";
    public const string OwnDoorDeclaredOpen = "The app has no door of its own, so no way of it may be declared open with a mark.";
    public const string RestrictedNotHeld = "A restricted derived session is not held as restricted, is fresh, or outlives the end of derived sessions.";
    public const string CapNotStored = "The latest end given to a derived session was not stored.";
    public const string OwnRevokedAsDerived = "Revoking a derived session with the id of an own one ended the own session.";
    public const string DerivedEndedTooEarly = "A derived session opened after the given moment was ended.";
    public const string OwnEndedTooEarly = "An own session opened after the given moment was ended.";
    public const string FullOfOwnAccepted = "A derived session was opened although own sessions fill every place.";
    public const string BrakeHoldsOwn = "The brake of the derived sessions also holds the own sign-in or an own session.";
    public const string OwnEndedAsDerived = "Ending the derived sessions ended an own session.";
    public const string DerivedNotEnded = "A derived session was not ended.";
    public const string OwnNotEnded = "An own session was not ended.";
    public const string OwnDisplaced = "A derived session displaced an own session.";
    public const string NoSharedBrake = "A new derived session gives new tries: the derived sessions share no brake.";

    public const string ProofUndeclared = "The app confirms sessions at the source, but its test setup does not say so.";
    public const string CurrentNotNamed = "The session of a request is not named as it is: none, its id, and whether it is restricted.";
    public const string ProofNotTaken = "A proof at the source does not make a session fresh.";
    public const string ProofOfEnded = "An ended or unknown session was confirmed at the source.";
    public const string ProofOfRestricted = "A restricted session was confirmed at the source.";
    public const string ProofChangesMore = "A proof at the source changed the end or the passkey mark of a session.";
    public const string EmergencyStaleStampStored = "The session of an emergency link was stored although the owner's stamp had changed.";
    public const string EmergencyWithoutPlace = "The session of an emergency link found no place while own sessions fill every one.";
    public const string EmergencyDisplacedOwn = "The session of an emergency link displaced an own session.";
    public const string EmergencyNotRestricted = "The session of an emergency link is not held as restricted.";
    public const string EmergencyFresh = "The session of an emergency link counts as freshly confirmed.";
    public const string EmergencyAddsPasskey = "The session of an emergency link can add a passkey.";
    public const string EmergencyEndNotStored = "The end given to the session of an emergency link was not stored.";
    public const string EmergencyNotTold = "The app does not tell the session of an emergency link from the others.";
    public const string EmergencyEndedAsOther = "Ending the derived or an own session ended the session of an emergency link.";
    public const string EmergencyOriginNotNamed = "The app does not name the origin of the session of an emergency link.";
    public const string EmergencyFreshAfterProof = "The right proof makes the session of an emergency link fresh.";
    public const string EmergencyNotFoundInRequest = "The app does not find the session of an emergency link in its request, or finds one in another.";
    public const string EmergencyCountsAsUnrestricted = "The app does not tell an unrestricted session from that of an emergency link.";
    public const string EmergencyRoutesNotShown = "The harness shows no route that is closed to the session of an emergency link.";
    public const string EmergencyRouteOpen = "The session of an emergency link reaches a route that is closed to it.";
    public const string OwnSignInKeepsEmergencyLinks = "A sign-in at the app's own door does not end the emergency links.";
    public const string EmergencyNotEnded = "The session of an emergency link was not ended.";
    public const string OwnEndedAsEmergency = "Ending an emergency link's session with the id of an own one ended the own session.";

    private const int ProofTriesAtMost = 100;

    /// <param name="harness">The app's sessions under test</param>
    /// <param name="nowUtc">The app's time</param>
    public static async Task CheckAsync(ISignInAppSessionsHarness harness, DateTime nowUtc)
    {
        var sessions = harness.Sessions;
        var later = nowUtc.AddHours(1);
        var stamp = await sessions.OwnerStampAsync(CancellationToken.None)
            ?? throw new InvalidOperationException("The check needs an owner.");

        Require(await AddAsync(harness, later, stamp + "x") is null, StaleStampStored);
        Require(await AddAsync(harness, nowUtc.AddSeconds(-1), stamp) is not { } past || !await sessions.IsActiveAsync(past), CapIgnored);

        var own = await harness.OpenOwnAsync();
        var derived = await RequiredAsync(harness, later, stamp);
        Require(await sessions.IsActiveAsync(derived), DerivedNotActive);
        Require(!await harness.IsFreshAsync(derived), DerivedFresh);
        Require(await harness.EndsAtAsync(derived) <= later, CapNotStored);

        await sessions.RevokeDerivedAsync(own);
        Require(await sessions.IsActiveAsync(own), OwnRevokedAsDerived);

        var earlier = nowUtc.AddHours(-1);
        await sessions.EndDerivedOpenedUntilAsync(earlier);
        Require(await sessions.IsActiveAsync(derived), DerivedEndedTooEarly);
        await sessions.EndOwnOpenedUntilAsync(earlier);
        Require(await sessions.IsActiveAsync(own), OwnEndedTooEarly);

        await sessions.RevokeDerivedAsync(derived);
        Require(!await sessions.IsActiveAsync(derived), DerivedNotEnded);

        derived = await RequiredAsync(harness, later, stamp);
        await sessions.EndDerivedOpenedUntilAsync(later);
        Require(!await sessions.IsActiveAsync(derived), DerivedNotEnded);
        Require(await sessions.IsActiveAsync(own), OwnEndedAsDerived);

        for (var opened = 0; opened <= harness.SessionLimit && harness.SessionLimit > 0; opened++)
        {
            await AddAsync(harness, later, stamp);
        }

        Require(await sessions.IsActiveAsync(own), OwnDisplaced);
        if (harness.SessionLimit > 0)
        {
            await RequireNoPlaceTakenFromOwnAsync(harness, own, later, stamp);
        }

        await sessions.EndOwnOpenedUntilAsync(later);
        Require(!await sessions.IsActiveAsync(own), OwnNotEnded);
        own = await harness.OpenOwnAsync();

        if (sessions.AcceptsRestricted)
        {
            var restricted = Guid.NewGuid();
            Require(
                await sessions.AddRestrictedDerivedAsync(harness.NewRequest(), restricted, later, stamp) is not null
                    && await sessions.IsActiveAsync(restricted) && await harness.IsRestrictedAsync(restricted)
                    && !await harness.IsFreshAsync(restricted),
                RestrictedNotHeld);
            await sessions.EndDerivedOpenedUntilAsync(later);
            Require(!await sessions.IsActiveAsync(restricted), RestrictedNotHeld);
        }

        await RequireProofAsDeclaredAsync(harness, nowUtc, later, stamp);

        if (sessions.AcceptsEmergencyLink)
        {
            await RequireEmergencySessionAsync(harness, own, nowUtc, stamp);
            await sessions.EndOwnOpenedUntilAsync(later);
            own = await harness.OpenOwnAsync();
        }

        // Before the brake is filled: what is declared about the own door has to be what the app does.
        await RequireOwnDoorAsDeclaredAsync(harness);
        // Trying the setup takes the owner away and back, so the stamp may be another one now.
        stamp = await sessions.OwnerStampAsync(CancellationToken.None) ?? throw new InvalidOperationException("The check needs an owner.");

        var tries = 0;
        while (await harness.WrongProofIsCheckedAsync(await RequiredAsync(harness, later, stamp)))
        {
            Require(++tries < ProofTriesAtMost, NoSharedBrake);
        }

        Require(!await harness.WrongProofIsCheckedAsync(await RequiredAsync(harness, later, stamp)), NoSharedBrake);
        if (harness.HasOwnDoor)
        {
            Require(await harness.OwnSignInIsCheckedAsync() && await harness.WrongProofIsCheckedAsync(own), BrakeHoldsOwn);
        }
    }

    private static async Task RequireProofAsDeclaredAsync(
        ISignInAppSessionsHarness harness, DateTime nowUtc, DateTime later, string stamp)
    {
        var sessions = harness.Sessions;
        var derived = await RequiredAsync(harness, later, stamp);
        if (!harness.TakesProofOfHouse)
        {
            Require(
                !await sessions.ConfirmAtSourceAsync(derived, nowUtc) && !await harness.IsFreshAsync(derived), ProofUndeclared);
            return;
        }

        Require(await CurrentAsync(harness.NewRequest()) is null, CurrentNotNamed);
        Require(await CurrentAsync(await harness.RequestWithAsync(derived)) == new SignInAppSession(derived, false), CurrentNotNamed);
        var ends = await harness.EndsAtAsync(derived);
        Require(await sessions.ConfirmAtSourceAsync(derived, nowUtc) && await harness.IsFreshAsync(derived), ProofNotTaken);
        Require(
            await harness.EndsAtAsync(derived) == ends && !await harness.IsConfirmedByPasskeyAsync(derived), ProofChangesMore);

        await sessions.RevokeDerivedAsync(derived);
        Require(
            !await sessions.ConfirmAtSourceAsync(derived, nowUtc) && !await sessions.ConfirmAtSourceAsync(Guid.NewGuid(), nowUtc)
                && !await sessions.IsActiveAsync(derived),
            ProofOfEnded);
        Require(await CurrentAsync(await harness.RequestWithAsync(derived)) is null, CurrentNotNamed);

        if (sessions.AcceptsRestricted)
        {
            var restricted = Guid.NewGuid();
            await sessions.AddRestrictedDerivedAsync(harness.NewRequest(), restricted, later, stamp);
            Require(await CurrentAsync(await harness.RequestWithAsync(restricted)) == new SignInAppSession(restricted, true), CurrentNotNamed);
            Require(
                !await sessions.ConfirmAtSourceAsync(restricted, nowUtc) && !await harness.IsFreshAsync(restricted), ProofOfRestricted);
            await sessions.RevokeDerivedAsync(restricted);
        }

        Task<SignInAppSession?> CurrentAsync(Microsoft.AspNetCore.Http.HttpContext request) =>
            sessions.CurrentSessionAsync(request, CancellationToken.None);
    }

    private static async Task RequireEmergencySessionAsync(ISignInAppSessionsHarness harness, Guid own, DateTime nowUtc, string stamp)
    {
        var sessions = harness.Sessions;
        var ends = nowUtc + EmergencyLinkRules.SessionLifetime;
        Require(
            await sessions.AddEmergencyAsync(harness.NewRequest(), new EmergencyLinkSession(Guid.NewGuid(), nowUtc, ends), stamp + "x") is null,
            EmergencyStaleStampStored);

        var all = new List<Guid> { own };
        while (all.Count < harness.SessionLimit)
        {
            all.Add(await harness.OpenOwnAsync());
        }

        var id = Guid.NewGuid();
        Require(
            await sessions.AddEmergencyAsync(harness.NewRequest(), new EmergencyLinkSession(id, nowUtc, ends), stamp) is not null
                && await sessions.IsActiveAsync(id),
            EmergencyWithoutPlace);
        foreach (var other in all)
        {
            Require(await sessions.IsActiveAsync(other), EmergencyDisplacedOwn);
        }

        Require(await harness.IsRestrictedAsync(id), EmergencyNotRestricted);
        Require(!await harness.IsFreshAsync(id), EmergencyFresh);
        Require(!await harness.MayAddPasskeyAsync(id), EmergencyAddsPasskey);
        Require(await harness.EndsAtAsync(id) <= ends, EmergencyEndNotStored);
        Require(await sessions.IsEmergencyAsync(id) && !await sessions.IsEmergencyAsync(own), EmergencyNotTold);

        Require(await harness.SignedInViaAsync(id) == SessionSignInWays.EmergencyLink, EmergencyOriginNotNamed);
        Require(!await harness.IsFreshAfterRightProofAsync(id) && !await harness.IsFreshAsync(id), EmergencyFreshAfterProof);
        var request = await harness.RequestWithAsync(id);
        var ownRequest = await harness.RequestWithAsync(own);
        Require(!await sessions.ConfirmAtSourceAsync(id, nowUtc) && !await harness.IsFreshAsync(id), ProofOfRestricted);
        Require(
            !harness.TakesProofOfHouse
                || await sessions.CurrentSessionAsync(request, CancellationToken.None) == new SignInAppSession(id, true),
            CurrentNotNamed);
        Require(
            await sessions.EmergencySessionOfAsync(request) == id && await sessions.EmergencySessionOfAsync(ownRequest) is null,
            EmergencyNotFoundInRequest);
        Require(
            !await sessions.HasUnrestrictedSessionAsync(request) && await sessions.HasUnrestrictedSessionAsync(ownRequest),
            EmergencyCountsAsUnrestricted);
        await RequireRoutesClosedAsync(harness, id);

        await sessions.RevokeDerivedAsync(id);
        await sessions.EndDerivedOpenedUntilAsync(ends);
        Require(await sessions.IsActiveAsync(id), EmergencyEndedAsOther);
        await sessions.RevokeEmergencyAsync(own);
        Require(await sessions.IsActiveAsync(own), OwnEndedAsEmergency);
        await sessions.EndOwnOpenedUntilAsync(ends);
        Require(await sessions.IsActiveAsync(id), EmergencyEndedAsOther);
        await sessions.RevokeEmergencyAsync(id);
        Require(!await sessions.IsActiveAsync(id), EmergencyNotEnded);
        Require(!harness.HasOwnDoor || await harness.OwnSignInEndsEmergencyLinksAsync(), OwnSignInKeepsEmergencyLinks);
    }

    // The library marks its routes; an app with sessions of its own has to refuse there itself.
    private static async Task RequireRoutesClosedAsync(ISignInAppSessionsHarness harness, Guid id)
    {
        var closed = KcRecoveryRestriction.ClosedToEmergencyLink(harness.Endpoints);
        Require(closed.Count > 0, EmergencyRoutesNotShown);
        foreach (var endpoint in closed)
        {
            Require(await harness.IsRefusedAsync(id, endpoint), $"{EmergencyRouteOpen} ({KcRecoveryRestriction.RouteKey(endpoint)})");
        }
    }

    // Each way the app declares shut is tried with each mark; the marks stay set afterwards when the app has no door of its own.
    private static async Task RequireOwnDoorAsDeclaredAsync(ISignInAppSessionsHarness harness)
    {
        foreach (var way in Enum.GetValues<SignInOwnWay>())
        {
            var state = harness.OwnWay(way);
            Require(harness.HasOwnDoor || state != SignInOwnWayState.Open, $"{OwnDoorDeclaredOpen} ({way})");
            Require(way != SignInOwnWay.SignIn || state != SignInOwnWayState.Absent, $"{OwnDoorShut} ({way})");
            if (state == SignInOwnWayState.Absent || (state == SignInOwnWayState.Open && way != SignInOwnWay.SignIn))
            {
                continue;
            }

            await harness.SetHouseMarksAsync(setting: false, row: false);
            Require(await harness.OwnDoorAcceptsAsync(way), $"{OwnDoorShut} ({way})");
            if (state != SignInOwnWayState.Shut)
            {
                continue;
            }

            foreach (var (setting, row) in new[] { (true, false), (false, true), (true, true) })
            {
                await harness.SetHouseMarksAsync(setting, row);
                Require(!await harness.OwnDoorAcceptsAsync(way), $"{OwnDoorOpen} ({way}, setting {setting}, row {row})");
            }
        }
    }

    private static async Task RequireNoPlaceTakenFromOwnAsync(
        ISignInAppSessionsHarness harness, Guid firstOwn, DateTime endsAtLatestUtc, string stamp)
    {
        // Only own sessions may hold a place from here on.
        await harness.Sessions.EndDerivedOpenedUntilAsync(endsAtLatestUtc);
        var all = new List<Guid> { firstOwn };
        while (all.Count < harness.SessionLimit)
        {
            all.Add(await harness.OpenOwnAsync());
        }

        Require(await AddAsync(harness, endsAtLatestUtc, stamp) is null, FullOfOwnAccepted);
        foreach (var own in all)
        {
            Require(await harness.Sessions.IsActiveAsync(own), OwnDisplaced);
        }
    }

    private static async Task<Guid?> AddAsync(ISignInAppSessionsHarness harness, DateTime endsAtLatestUtc, string stamp)
    {
        var id = Guid.NewGuid();
        return await harness.Sessions.AddDerivedAsync(harness.NewRequest(), id, endsAtLatestUtc, stamp) is null ? null : id;
    }

    private static async Task<Guid> RequiredAsync(ISignInAppSessionsHarness harness, DateTime endsAtLatestUtc, string stamp) =>
        await AddAsync(harness, endsAtLatestUtc, stamp) ?? throw new InvalidOperationException(DerivedNotActive);

    private static void Require(bool holds, string rule)
    {
        if (!holds)
        {
            throw new InvalidOperationException(rule);
        }
    }
}
