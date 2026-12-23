// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>What a sign-in page may learn without a session: the source's name.</summary>
/// <param name="Name">Null without a usable link</param>
public sealed record SignInSourceName(string? Name);
