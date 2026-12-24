// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>What a sign-in page may learn without a session: the source's name and where this app itself is reached.</summary>
/// <param name="Name">Null without a usable link</param>
/// <param name="ReturnOrigin">
/// The origin from this app's own installation settings: a page open under another host name moves there first, because the attempt
/// cookie belongs to one host name. Null when none is set
/// </param>
public sealed record SignInSourceName(string? Name, string? ReturnOrigin);
