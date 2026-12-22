// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using CogiArt.Common.Api.AppLink.Protocol;

namespace CogiArt.Common.Api.AppLink.Wire;

/// <summary>A sealed <see cref="AppLinkSectionAnswer"/> on the wire, all Base64url.</summary>
public sealed class AppLinkSealedResponse
{
    public int Version { get; init; }

    public string Nonce { get; init; } = string.Empty;

    public string Cipher { get; init; } = string.Empty;

    public string Tag { get; init; } = string.Empty;

    public static AppLinkSealedResponse From(AppLinkSealed message) =>
        new()
        {
            Version = AppLinkProtocol.Version,
            Nonce = Base64Url.EncodeToString(message.Nonce),
            Cipher = Base64Url.EncodeToString(message.Cipher),
            Tag = Base64Url.EncodeToString(message.Tag),
        };
}
