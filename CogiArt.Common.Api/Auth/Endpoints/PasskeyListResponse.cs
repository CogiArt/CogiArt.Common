// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Endpoints;

/// <summary>The answer of <c>GET api/session/passkeys</c>.</summary>
/// <param name="Address">The only address of the app under which passkeys work</param>
/// <param name="MaxPasskeys">How many the owner may keep</param>
/// <param name="Items">The passkeys, the oldest first</param>
public sealed record PasskeyListResponse(string Address, int MaxPasskeys, IReadOnlyList<PasskeyItem> Items);
