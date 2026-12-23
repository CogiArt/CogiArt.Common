// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>What a request asks for: a new session (<see cref="Open"/>) or a fresh confirmation of one (<see cref="Confirm"/>).</summary>
public enum SignInKind
{
    Open,
    Confirm,
}
