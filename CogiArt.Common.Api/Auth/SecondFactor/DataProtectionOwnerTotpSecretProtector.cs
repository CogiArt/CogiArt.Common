// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.SecondFactor;

/// <summary>
/// Encrypts the authenticator secret with the app's ASP.NET Core Data Protection under <c>Auth.SecretPurpose</c>, so a database dump
/// without the key ring does not reveal it. The library never configures Data Protection; the app calls <c>AddDataProtection</c>.
/// </summary>
/// <param name="provider">The app's data protection provider</param>
/// <param name="options">The Auth options with the purpose</param>
public sealed class DataProtectionOwnerTotpSecretProtector(IDataProtectionProvider provider, IOptions<CogiArtCommonOptions> options) : IOwnerTotpSecretProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector(options.Value.Auth.SecretPurpose);

    public string Protect(string base32Secret) => _protector.Protect(base32Secret);

    public string Unprotect(string protectedSecret) => _protector.Unprotect(protectedSecret);
}