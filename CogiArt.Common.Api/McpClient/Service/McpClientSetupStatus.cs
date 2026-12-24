// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Store;

namespace CogiArt.Common.Api.McpClient.Service;

/// <summary>
/// A connection as the setup's status command shows it, without any secret.
/// </summary>
/// <param name="TokenId">The other app's token it is tied to; null when the owner made or changed it</param>
/// <param name="Enabled">False when the owner switched it off</param>
/// <param name="DisplaySuffix">The last four characters of its current secret</param>
/// <param name="ExpiresUtc">When the secret ends; null when unknown</param>
/// <param name="RenewedUtc">When it was last renewed; null when never</param>
/// <param name="RenewalFailedUtc">Since when renewing fails; null when the last renewal succeeded or none was tried</param>
/// <param name="Undecided">An earlier secret is still kept beside the current one</param>
/// <param name="LastStatus">What the last check found</param>
public sealed record McpClientSetupStatus(
    Guid? TokenId, bool Enabled, string DisplaySuffix, DateTime? ExpiresUtc, DateTime? RenewedUtc, DateTime? RenewalFailedUtc, bool Undecided,
    McpClientConnectionStatus LastStatus);
