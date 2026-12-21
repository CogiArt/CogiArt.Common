// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.McpClient.Service;

/// <summary>
/// Encrypts the stored connection tokens with the app's ASP.NET Core Data Protection under <c>McpClient.SecretPurpose</c>, so a database
/// dump does not reveal them. The library never configures Data Protection itself.
/// </summary>
/// <param name="provider">The app's Data Protection</param>
/// <param name="options">The library options (the purpose)</param>
public sealed class McpClientTokenProtector(IDataProtectionProvider provider, IOptions<CogiArtCommonOptions> options)
{
    private readonly IDataProtector _protector = provider.CreateProtector(options.Value.McpClient.SecretPurpose);

    public string Protect(string token) => _protector.Protect(token);

    public string Unprotect(string protectedToken) => _protector.Unprotect(protectedToken);

    /// <returns>The token, or null when the key ring can no longer open it</returns>
    public string? TryUnprotect(string protectedToken)
    {
        try
        {
            return _protector.Unprotect(protectedToken);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public override string ToString() => nameof(McpClientTokenProtector);
}
