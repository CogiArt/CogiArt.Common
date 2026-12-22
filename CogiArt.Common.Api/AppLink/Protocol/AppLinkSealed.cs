// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Protocol;

/// <summary>An AES-GCM sealed message.</summary>
/// <param name="Nonce">The nonce, drawn fresh for every message</param>
/// <param name="Cipher">The ciphertext</param>
/// <param name="Tag">The authentication tag</param>
public sealed record AppLinkSealed(byte[] Nonce, byte[] Cipher, byte[] Tag);
