// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>
/// How a change of the owner's passkeys ended: done; the most passkeys are kept already, or this one is known; no such passkey; the
/// session ended or the sign-in changed since the request was proven; or the owner came back in with a recovery code since the challenge.
/// </summary>
public enum PasskeyChange
{
    Done,
    LimitReached,
    NotFound,
    Moved,
    ChallengeEnded,
}
