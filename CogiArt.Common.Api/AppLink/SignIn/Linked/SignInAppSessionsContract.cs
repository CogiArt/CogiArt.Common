// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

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
    public const string OwnEndedAsDerived = "Ending the derived sessions ended an own session.";
    public const string DerivedNotEnded = "A derived session was not ended.";
    public const string OwnNotEnded = "An own session was not ended.";
    public const string OwnDisplaced = "A derived session displaced an own session.";
    public const string NoSharedBrake = "A new derived session gives new tries: the derived sessions share no brake.";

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
        await sessions.EndOwnOpenedUntilAsync(later);
        Require(!await sessions.IsActiveAsync(own), OwnNotEnded);

        var tries = 0;
        while (await harness.WrongProofIsCheckedAsync(await RequiredAsync(harness, later, stamp)))
        {
            Require(++tries < ProofTriesAtMost, NoSharedBrake);
        }

        Require(!await harness.WrongProofIsCheckedAsync(await RequiredAsync(harness, later, stamp)), NoSharedBrake);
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
