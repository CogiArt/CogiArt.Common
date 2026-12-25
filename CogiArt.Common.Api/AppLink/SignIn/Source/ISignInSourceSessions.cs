// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>
/// The only way the source side looks at the source's own sessions. An app with its own sign-in registers its implementation before
/// <c>AddCogiArtCommonSignInSource</c>; with the library's Auth area <see cref="KcOwnerSignInSessions{TContext}"/> is used.
/// </summary>
public interface ISignInSourceSessions
{
    /// <summary>The owner's session of this request (its cookie), or null when nobody is signed in.</summary>
    Task<SignInSourceSession?> CurrentAsync(HttpContext context, CancellationToken cancellationToken);

    /// <summary>The session with this id while it lives, or null once it ended (signed out, idle, too old).</summary>
    Task<SignInSourceSession?> FindAsync(string sessionId, CancellationToken cancellationToken);

    /// <summary>A linked app was really used with this session: counts as a use of it.</summary>
    Task UsedAsync(string sessionId, CancellationToken cancellationToken);

    /// <summary>Ends this session (the sign-out of a linked app).</summary>
    Task EndAsync(string sessionId, CancellationToken cancellationToken);

    /// <returns>True when the owner has signed in without an emergency way since that moment; a restricted yes ends then</returns>
    // A source that cannot tell ends a restricted yes at once.
    Task<bool> SignedInNormallySinceAsync(DateTime sinceUtc, CancellationToken cancellationToken) => Task.FromResult(true);

    /// <summary>
    /// A number that changes whenever the owner's password, authenticator or recovery codes change, or the owner signs out everywhere.
    /// </summary>
    /// <returns>Null at a source that keeps no such number: a linked app is then told of no change</returns>
    Task<long?> CredentialVersionAsync(CancellationToken cancellationToken) => Task.FromResult<long?>(null);

    /// <summary>When the owner last signed out everywhere; null when that never happened.</summary>
    Task<DateTime?> LastSignedOutEverywhereAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Moves the time of the last "signed out everywhere" to <paramref name="occurredUtc"/> without ending any session: asked for when
    /// that time lies in the future (the clock was set back), so that it happens once and not at every question.
    /// </summary>
    Task MoveSignedOutEverywhereAsync(DateTime occurredUtc, CancellationToken cancellationToken);
}
