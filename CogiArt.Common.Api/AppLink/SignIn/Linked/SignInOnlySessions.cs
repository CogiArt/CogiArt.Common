// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The shared sign-in of an app with sessions of its own. The source reaches derived sessions only; the one thing that also ends own
/// sessions is "sign out everywhere", and that at most once a day, so a taken-over source cannot keep the owner out. The source
/// repeats that signal with every answer, so what was dealt with is stored.
/// </summary>
/// <param name="app">The app's sessions</param>
/// <param name="signOuts">How far the signal was followed</param>
/// <param name="rows">The sign-in rows</param>
/// <param name="emergencyLinks">The emergency links; their rows decide, whatever the app says about a session</param>
/// <param name="attempts">The open attempts: a change of the credentials drops them</param>
/// <param name="time">The clock</param>
public sealed class SignInOnlySessions(
    ISignInAppSessions app, ISignInOwnSignOutRepository signOuts, ISignInLinkedRepository rows, IEmergencyLinkAppRepository emergencyLinks,
    SignInAttemptStore attempts, TimeProvider time)
    : ISignInLinkedSessions
{
    /// <summary>The source names whole seconds ago, and an answer takes a moment: the same signal does not look the same twice.</summary>
    public static readonly TimeSpan SignalSlack = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan OwnSessionsBlock = TimeSpan.FromHours(24);

    public Task TidyAsync() => rows.RemoveDerivedRowsAsync(Now());

    public async Task<bool> IsActiveAsync(Guid sessionId) =>
        await EmergencyHoldsAsync(sessionId, CancellationToken.None) != false && await app.IsActiveAsync(sessionId);

    public Task RevokeAsync(Guid sessionId) => app.RevokeDerivedAsync(sessionId);

    public async Task<bool?> EmergencyHoldsAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var now = Now();
        var holds = await emergencyLinks.HoldsAsync(sessionId, now, cancellationToken);
        if (holds == true || (holds is null && !await app.IsEmergencyAsync(sessionId)))
        {
            return holds;
        }

        await emergencyLinks.EndSessionAsync(sessionId, now);
        // Also without a row of its link, which would have ended it.
        await app.RevokeEmergencyAsync(sessionId);
        return false;
    }

    public async Task RevokeForLinkAsync()
    {
        await RevokeDerivedAsync();
        await emergencyLinks.RevokeAllAsync(Now());
    }

    public Task RevokeDerivedAsync() => app.EndDerivedOpenedUntilAsync(Now());

    public async Task SignedOutEverywhereAsync(Guid linkId, DateTime? signalUtc)
    {
        if (signalUtc is { } until)
        {
            await app.EndDerivedOpenedUntilAsync(until);
            // Counted from the link on: the signal may be older than the session and newer than the link.
            await emergencyLinks.EndCreatedUntilAsync(until, Now());
        }

        var state = await signOuts.ReadAsync();
        if (state?.LinkId != linkId)
        {
            // Pairing takes over what happened before it, without ending a session.
            await signOuts.StartAsync(linkId, signalUtc ?? DateTime.UnixEpoch);
            return;
        }

        if (signalUtc is not { } signal || signal <= state.AppliedUtc + SignalSlack)
        {
            return;
        }

        var now = Now();
        // A clock set back counts as still within the day.
        var blocked = state.OwnEndedUtc is { } ended && now - ended < OwnSessionsBlock;
        // The owner is told once per block, not with every further signal.
        var tell = blocked && !(state.KeptUtc >= state.OwnEndedUtc);
        if (!blocked)
        {
            await app.EndOwnOpenedUntilAsync(signal);
        }

        var next = new SignInOwnSignOutState
        {
            LinkId = linkId, AppliedUtc = signal, OwnEndedUtc = blocked ? state.OwnEndedUtc : now, KeptUtc = tell ? now : state.KeptUtc,
        };
        if (await signOuts.TryMoveAsync(state.AppliedUtc, next) && tell)
        {
            await app.OwnSessionsKeptAsync(signal);
        }
    }

    public bool FollowsCredentials => true;

    public async Task<long?> CredentialVersionAsync(Guid linkId) =>
        await signOuts.ReadAsync() is { } state && state.LinkId == linkId ? state.CredentialVersion : null;

    public bool ReportsLinkEnd => app.ReportsHouseChanges;

    public async Task<bool> FollowCredentialsAsync(SignInActiveLink link, long? known, long version)
    {
        if (version == known)
        {
            return false;
        }

        if (known is null)
        {
            // The first number of a link says nothing about a change.
            await signOuts.TryFollowCredentialsAsync(link.LinkId, null, version, null);
            return false;
        }

        // No finish may open a session with a yes from before the change after the sessions were ended.
        using var lease = await attempts.EnterAsync(CancellationToken.None);
        if (await CredentialVersionAsync(link.LinkId) != known)
        {
            return false;
        }

        attempts.Clear();
        // The sessions first: when the write is lost, the next answer does both again.
        var now = Now();
        await app.EndDerivedOpenedUntilAsync(now);
        await signOuts.TryFollowCredentialsAsync(
            link.LinkId, known, version, app.ReportsHouseChanges ? new SignInHouseNotice(Guid.NewGuid(), link.Name, now) : null);
        return true;
    }

    private DateTime Now() => time.GetUtcNow().UtcDateTime;

    public Task<string?> OwnerStampAsync(CancellationToken cancellationToken) => app.OwnerStampAsync(cancellationToken);

    // The session of an emergency link does not count: the sign-in at the source takes its place.
    public async Task<bool> HasSessionAsync(HttpContext http) =>
        await app.EmergencySessionOfAsync(http) is null && await app.HasSessionAsync(http);

    // The session of an emergency link counts as restricted, whatever the app says about it.
    public async Task<SignInAppSession?> CurrentSessionAsync(HttpContext http, CancellationToken cancellationToken)
    {
        if (await app.CurrentSessionAsync(http, cancellationToken) is not { } session)
        {
            return null;
        }

        return await EmergencyHoldsAsync(session.Id, cancellationToken) switch
        {
            null => session,
            true => session with { Restricted = true },
            false => null,
        };
    }

    public async Task<bool> ConfirmAtSourceAsync(Guid sessionId, DateTime confirmedUtc) =>
        await EmergencyHoldsAsync(sessionId, CancellationToken.None) is null && await app.ConfirmAtSourceAsync(sessionId, confirmedUtc);

    public bool AcceptsRestricted => app.AcceptsRestricted;

    public async Task<string?> AddAsync(HttpContext http, Guid sessionId, DateTime sourceEndsUtc, string ownerStamp, bool restricted)
    {
        var emergency = await app.EmergencySessionOfAsync(http);
        var secret = restricted
            ? await app.AddRestrictedDerivedAsync(http, sessionId, sourceEndsUtc, ownerStamp)
            : await app.AddDerivedAsync(http, sessionId, sourceEndsUtc, ownerStamp);
        if (secret is not null && !restricted)
        {
            await emergencyLinks.RevokeAllAsync(Now());
        }
        else if (secret is not null && emergency is { } replaced)
        {
            await emergencyLinks.EndSessionAsync(replaced, Now());
        }

        return secret;
    }

    public Task SignInAsync(HttpContext http, Guid sessionId, string secret) =>
        app.SignInDerivedAsync(http, sessionId, secret);
}
