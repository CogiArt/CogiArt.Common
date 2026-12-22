// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Wire;

/// <summary>The source's public key and the sealed <see cref="AppLinkExchangeAnswer"/>, all Base64url.</summary>
public sealed class AppLinkExchangeResponse
{
    public string PublicKey { get; init; } = string.Empty;

    public string Nonce { get; init; } = string.Empty;

    public string Cipher { get; init; } = string.Empty;

    public string Tag { get; init; } = string.Empty;
}
