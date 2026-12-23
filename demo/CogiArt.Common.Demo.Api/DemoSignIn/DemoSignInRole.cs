// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Demo.Api.DemoSignIn;

/// <summary>
/// Which side of the shared sign-in a demo instance plays (<c>Demo:SignIn:Role</c>). An app is the source or linked, never both, so
/// the demonstration runs two instances, each with its own database and cookie.
/// </summary>
public enum DemoSignInRole
{
    None,
    Source,
    Linked,
}
