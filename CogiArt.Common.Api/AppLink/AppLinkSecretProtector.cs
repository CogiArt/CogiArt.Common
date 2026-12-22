// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// Protects the link's secrets with the app's Data Protection under the AppLink purpose. The library never configures Data
/// Protection itself.
/// </summary>
/// <param name="provider">The app's data protection provider</param>
/// <param name="options">The library options; <c>AppLink.SecretPurpose</c> is the purpose</param>
public sealed class AppLinkSecretProtector(IDataProtectionProvider provider, IOptions<CogiArtCommonOptions> options)
{
    private readonly IDataProtector _protector = provider.CreateProtector(options.Value.AppLink.SecretPurpose);

    public string Protect(byte[] secret) => Convert.ToBase64String(_protector.Protect(secret));

    /// <returns>The secret; null when it cannot be opened (lost or other key ring)</returns>
    public byte[]? Unprotect(string? protectedSecret)
    {
        if (string.IsNullOrEmpty(protectedSecret))
        {
            return null;
        }

        try
        {
            return _protector.Unprotect(Convert.FromBase64String(protectedSecret));
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            return null;
        }
    }
}
