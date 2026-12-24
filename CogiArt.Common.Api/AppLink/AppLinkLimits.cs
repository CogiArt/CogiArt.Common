// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// The fixed limits of the AppLink area: how long a link code lives, how long a revoked link is kept so an app that was off for months
/// still learns it, the lengths of stored names, the largest bodies and the failure brake of the link token.
/// </summary>
public static class AppLinkLimits
{
    public const int NameLength = 100;
    public const int HashLength = 64;
    public const int ProtectedSecretLength = 2000;
    public const int StateLength = 20;
    public const int SectionsLength = 200;
    public const int SectionNameLength = 40;
    public const int MaxExchangeBodyBytes = 4096;
    public const int MaxExchangeFieldLength = 512;
    public const int MaxLinkResponseBytes = 2 * 1024 * 1024;
    public const int RequestTimeoutSeconds = 20;
    public const int RefreshBrakeSeconds = 5;
    public const int SharedSettingsAttempts = 3;
    public const int SignOffTimeoutSeconds = 5;
    public const int FailedPerClient = 10;
    public const int FailedMalformedGlobal = 200;
    public const int FailedLookupsGlobal = 100;
    public const int BrakeWindowSeconds = 300;
    public const int MaxTrackedClients = 1000;

    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan RevokedRetention = TimeSpan.FromDays(365);
    public static readonly TimeSpan DefaultCheckInterval = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan MinimumCheckInterval = TimeSpan.FromSeconds(1);

    /// <summary>A file of the same-machine proof older than this was left behind by a crash.</summary>
    public static readonly TimeSpan SameMachineLeftoverAge = TimeSpan.FromMinutes(5);
}
