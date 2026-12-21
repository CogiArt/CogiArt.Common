// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices.Service;

/// <summary>
/// A new pairing code, shown to the owner once. The string form names the type only.
/// </summary>
/// <param name="Code">The code in its shown form (two groups)</param>
/// <param name="ExpiresUtc">When it stops working</param>
/// <param name="Link">The link that opens the app's client with server and code, or null without a link scheme</param>
public sealed record DeviceCodeCreated(string Code, DateTime ExpiresUtc, string? Link)
{
    public override string ToString() => nameof(DeviceCodeCreated);
}
