// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>A living session of the source.</summary>
/// <param name="Id">The source's own stable id of it; it never leaves the source</param>
/// <param name="Restricted">Opened on the emergency way; it never gives or keeps a sign-in of a linked app</param>
/// <param name="EndsUtc">Its absolute end, not the end by idleness, which the source handles itself</param>
public sealed record SignInSourceSession(string Id, bool Restricted, DateTime EndsUtc);
