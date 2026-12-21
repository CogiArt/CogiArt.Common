// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Where the Data Protection framework keeps the keys when the app set no key repository (the branches of
/// <c>XmlKeyManager.GetFallbackKeyRepositoryEncryptorPair</c>, in its order).
/// </summary>
public enum KcKeyRingFallback
{
    /// <summary>Azure App Service (<c>WEBSITE_INSTANCE_ID</c> and <c>HOME</c> set): a folder below <c>HOME</c>, keys unencrypted.</summary>
    AzureWebSites,

    /// <summary>The user profile folder (<c>ASP.NET/DataProtection-Keys</c>); on Windows the keys are encrypted with DPAPI, elsewhere not.</summary>
    UserProfile,

    /// <summary>The HKLM registry key IIS prepares for the app pool (Windows only), keys encrypted with DPAPI.</summary>
    HklmRegistry,

    /// <summary>None of the above: the keys live in memory only and are gone after a restart.</summary>
    Ephemeral,
}
