// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>One place the owner can open with the shared sign-in, as the switcher in the frame shows it. Every field is plain text to display.</summary>
/// <param name="Name">The name</param>
/// <param name="Role">Picks the icon and the colour, nothing else: no right ever depends on it. Null shows a neutral sign</param>
/// <param name="Origin">An https origin: no path, no user info, no query</param>
public sealed record SignInAppEntry(string Name, string? Role, string Origin);
