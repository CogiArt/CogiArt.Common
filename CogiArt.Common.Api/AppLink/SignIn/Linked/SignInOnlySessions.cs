// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// The shared sign-in of an app with sessions of its own. The source reaches derived sessions only; the one thing that also ends own
/// sessions is "sign out everywhere", and that at most once a day, so a taken-over source cannot keep the owner out. The source
/// repeats that signal with every answer, so what was dealt with is stored.
/// </summary>
/// <param name="app">The app's sessions</param>
/// <param name="signOuts">How far the signal was followed</param>
/// <param name="time">The clock</param>
public sealed class SignInOnlySessions(ISignInAppSessions app, ISignInOwnSignOutRepository signOuts, TimeProvider time)
    : ISignInLinkedSessions
{
    /// <summary>The source names whole seconds ago, and an answer takes a moment: the same signal does not look the same twice.</summary>
    public static readonly TimeSpan SignalSlack = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan OwnSessionsBlock = TimeSpan.FromHours(24);

    public Task<bool> IsActiveAsync(Guid sessionId) => app.IsActiveAsync(sessionId);

    public Task RevokeAsync(Guid sessionId) => app.RevokeDerivedAsync(sessionId);

    public Task RevokeForLinkAsync() => RevokeDerivedAsync();

    public Task RevokeDerivedAsync() => app.EndDerivedOpenedUntilAsync(time.GetUtcNow().UtcDateTime);

    public async Task SignedOutEverywhereAsync(Guid linkId, DateTime? signalUtc)
    {
        if (signalUtc is { } until)
        {
            await app.EndDerivedOpenedUntilAsync(until);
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

        var blocked = state.OwnEndedUtc is { } ended && signal - ended < OwnSessionsBlock;
        if (!blocked)
        {
            await app.EndOwnOpenedUntilAsync(signal);
        }

        if (await signOuts.TryMoveAsync(linkId, state.AppliedUtc, signal, blocked ? state.OwnEndedUtc : signal) && blocked)
        {
            await app.OwnSessionsKeptAsync(signal);
        }
    }

    public Task<string?> OwnerStampAsync(CancellationToken cancellationToken) => app.OwnerStampAsync(cancellationToken);

    public Task<bool> HasSessionAsync(HttpContext http) => app.HasSessionAsync(http);

    public Task<string?> AddAsync(HttpContext http, Guid sessionId, DateTime sourceEndsUtc, string ownerStamp) =>
        app.AddDerivedAsync(http, sessionId, sourceEndsUtc, ownerStamp);

    public Task SignInAsync(HttpContext http, Guid sessionId, string secret) =>
        app.SignInDerivedAsync(http, sessionId, secret);
}
