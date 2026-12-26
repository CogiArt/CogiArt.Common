// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Security.Cryptography;
using CogiArt.Common.Api.Auth.Sessions;

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>
/// Keeps the waiting challenges in memory under the hash of a random id (a restart forgets them; the owner tries again). Each is taken
/// once, whatever follows. At most <see cref="PasskeyDefaults.MaxPendingChallenges"/> wait; a new one beyond that drops the oldest.
/// </summary>
/// <param name="time">The clock</param>
public sealed class PasskeyChallengeStore(TimeProvider time)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, PendingPasskeyChallenge> _waiting = new(StringComparer.Ordinal);

    /// <returns>The random id the browser names with its answer</returns>
    public string Add(PendingPasskeyChallenge challenge)
    {
        var id = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(PasskeyDefaults.ChallengeIdBytes));
        lock (_gate)
        {
            var now = time.GetUtcNow().UtcDateTime;
            foreach (var over in _waiting.Where(entry => entry.Value.ExpiresUtc <= now).Select(entry => entry.Key).ToList())
            {
                _waiting.Remove(over);
            }

            foreach (var oldest in _waiting.OrderBy(entry => entry.Value.ExpiresUtc)
                         .Take(_waiting.Count - PasskeyDefaults.MaxPendingChallenges + 1).Select(entry => entry.Key).ToList())
            {
                _waiting.Remove(oldest);
            }

            _waiting[OwnerSessionTokens.Hash(id)] = challenge;
        }

        return id;
    }

    /// <summary>Removes the challenge and returns it only when it has not expired and was made for exactly this session and action.</summary>
    /// <param name="id">The id the browser named</param>
    /// <param name="sessionId">The session of the request</param>
    /// <param name="action">The request as it arrived; null for adding a passkey</param>
    public PendingPasskeyChallenge? Take(string? id, Guid sessionId, PasskeyAction? action)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        lock (_gate)
        {
            return _waiting.Remove(OwnerSessionTokens.Hash(id), out var challenge)
                && challenge.ExpiresUtc > time.GetUtcNow().UtcDateTime
                && challenge.SessionId == sessionId
                && challenge.Action == action
                    ? challenge
                    : null;
        }
    }
}
