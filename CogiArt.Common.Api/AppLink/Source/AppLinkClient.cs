// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>
/// One connected app at the source, first as a waiting link code. The code secret is kept protected only until its first use or expiry;
/// of the token only the hash is stored. A revoked row keeps the token hash and the link key, so the revocation can be told sealed.
/// </summary>
public class AppLinkClient
{
    public Guid Id { get; set; }

    [MaxLength(AppLinkLimits.NameLength)]
    public string Label { get; set; } = string.Empty;

    public AppLinkClientState State { get; set; }

    [MaxLength(AppLinkLimits.HashLength)]
    public string? CodeHash { get; set; }

    [MaxLength(AppLinkLimits.ProtectedSecretLength)]
    public string? ProtectedCodeSecret { get; set; }

    public DateTime? CodeExpiresUtc { get; set; }

    [MaxLength(AppLinkLimits.HashLength)]
    public string? TokenHash { get; set; }

    [MaxLength(AppLinkLimits.ProtectedSecretLength)]
    public string? ProtectedLinkKey { get; set; }

    [MaxLength(AppLinkLimits.SectionsLength)]
    public string AllowedSections { get; set; } = string.Empty;

    /// <summary>The app name a pairing offer of root is bound to; null for a code from the web page.</summary>
    [MaxLength(AppLinkLimits.NameLength)]
    public string? PairingAppName { get; set; }

    /// <summary>Where the browser is sent back to; set only by a pairing offer of root.</summary>
    [MaxLength(Protocol.AppLinkReturnOrigin.MaxLength)]
    public string? ReturnOrigin { get; set; }

    /// <summary>Paired by root on this machine: the link answers only programs of this server.</summary>
    public bool PairedByRoot { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime? LastUsedUtc { get; set; }

    public DateTime? RevokedUtc { get; set; }
}
