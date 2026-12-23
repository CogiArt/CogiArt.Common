// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// What a question to the source came to. Only <see cref="Alive"/> is a yes or a confirmation; <see cref="Ended"/> ends the sessions
/// that came from the source; <see cref="Revoked"/> is only ever sealed and ends every session of the app;
/// <see cref="Unreachable"/> and <see cref="Unreadable"/> confirm nothing.
/// </summary>
public enum SignInResultKind
{
    Alive,
    Ended,
    Revoked,
    Unreachable,
    Unreadable,
}
