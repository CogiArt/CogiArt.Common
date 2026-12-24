// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>
/// Disconnecting an app that takes only the sign-in. The app calls this from its own route, behind its own proof, never for a derived
/// session alone. The source does not need to answer.
/// </summary>
/// <param name="store">The link row</param>
/// <param name="sessions">The sessions the sign-in works on</param>
/// <param name="attempts">The open attempts</param>
/// <param name="rows">The sign-in rows</param>
public sealed class SignInOnlyLink(
    IAppLinkLinkedStore store, ISignInLinkedSessions sessions, SignInAttemptStore attempts, ISignInLinkedRepository rows)
{
    private const int DisconnectAttempts = 3;

    /// <returns>False when the app was not linked</returns>
    public async Task<bool> DisconnectAsync(CancellationToken cancellationToken)
    {
        attempts.Clear();
        using (await attempts.EnterAsync(CancellationToken.None))
        {
            var linked = true;
            for (var attempt = 1; ; attempt++)
            {
                var link = await store.OpenAsync(cancellationToken);
                if (link is null)
                {
                    linked = false;
                    break;
                }

                store.Remove(link);
                try
                {
                    await store.SaveAsync(cancellationToken);
                    break;
                }
                catch (DbUpdateConcurrencyException) when (attempt < DisconnectAttempts)
                {
                }
            }

            // Like a link the source revoked, also when another call removed the row first: the derived sessions and that of an emergency
            // link end, the app's own stay.
            await sessions.RevokeForLinkAsync();
            await rows.RemoveDerivedRowsAsync(null);
            return linked;
        }
    }
}
