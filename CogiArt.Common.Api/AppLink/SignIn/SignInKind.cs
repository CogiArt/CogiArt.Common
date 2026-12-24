// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// What a request asks for: a new session (<see cref="Open"/>), or the owner's proof at the source for one session of the linked app
/// (<see cref="Fresh"/>). <see cref="Confirm"/> is reserved and refused everywhere.
/// </summary>
public enum SignInKind
{
    Open,
    Confirm,
    Fresh,
}
