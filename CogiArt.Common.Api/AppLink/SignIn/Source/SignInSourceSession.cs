// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>A living session of the source.</summary>
/// <param name="Id">The source's own stable id of it; it never leaves the source</param>
/// <param name="Restricted">Opened on the emergency way; it gives only a restricted sign-in, only to an app that can hold one</param>
/// <param name="EndsUtc">Its absolute end, not the end by idleness, which the source handles itself</param>
/// <param name="StartedUtc">When it was opened; without it a restricted session gives no sign-in</param>
public sealed record SignInSourceSession(string Id, bool Restricted, DateTime EndsUtc, DateTime? StartedUtc = null);
