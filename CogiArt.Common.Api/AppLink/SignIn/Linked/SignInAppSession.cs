// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>The app's session of a request, its own or a derived one.</summary>
/// <param name="Id">The app's id of it</param>
/// <param name="Restricted">Opened on an emergency way: it never becomes fresh</param>
public sealed record SignInAppSession(Guid Id, bool Restricted);
