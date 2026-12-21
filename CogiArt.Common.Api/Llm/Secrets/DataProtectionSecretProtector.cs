// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Llm.Secrets;

/// <summary>
/// Encrypts stored credentials with ASP.NET Core Data Protection. The key ring lives outside the database (the app configures it), so
/// a leaked database dump does not reveal the credentials. The library never configures Data Protection itself.
/// </summary>
/// <param name="provider">The app's data protection provider, whose key ring the app configures at startup</param>
/// <param name="options">The library options; <c>Llm.SecretPurpose</c> is the purpose the app protects its keys under</param>
public sealed class DataProtectionSecretProtector(IDataProtectionProvider provider, IOptions<CogiArtCommonOptions> options) : ISecretProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector(options.Value.Llm.SecretPurpose);

    public string Protect(string plainText) => _protector.Protect(plainText);

    public string Unprotect(string protectedText) => _protector.Unprotect(protectedText);
}