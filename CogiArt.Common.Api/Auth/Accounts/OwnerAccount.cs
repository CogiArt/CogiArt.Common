// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.Auth.Accounts;

/// <summary>
/// The one owner of the installation, in <c>owner_account</c> (id <see cref="Core.SingleOwnerId.OwnerId"/>). <see cref="PasswordHash"/>
/// is an ASP.NET Core <c>PasswordHasher</c> hash, never the password. The authenticator: <see cref="ProtectedTotpSecret"/> is the Base32
/// secret encrypted with the app's Data Protection, never the secret itself; <see cref="TotpLastStep"/> is the last time step a code was
/// accepted for (a code is never accepted twice); <see cref="TotpEnrolledUtc"/> is set when a code confirmed the set-up. The three columns
/// are written and cleared together. Removing the owner removes its sessions and recovery codes. The string form names the type only.
/// </summary>
public class OwnerAccount
{
    public int Id { get; set; }

    [MaxLength(AuthFieldLimits.PasswordHashLength)]
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>The owner comes from the house: no password of this row counts any more.</summary>
    public bool SignInAtHouse { get; set; }

    /// <summary>
    /// Raised with every change that ends sign-ins: a new password, the authenticator set up or removed, signing out everywhere. A
    /// sign-in or a change counts only while the number it was checked against is still stored. The database draws the first one.
    /// </summary>
    public long CredentialVersion { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime PasswordChangedUtc { get; set; }

    [MaxLength(AuthFieldLimits.ProtectedSecretLength)]
    public string? ProtectedTotpSecret { get; set; }

    public long? TotpLastStep { get; set; }

    public DateTime? TotpEnrolledUtc { get; set; }

    public bool HasTotp => TotpEnrolledUtc is not null && ProtectedTotpSecret is not null;

    public override string ToString() => nameof(OwnerAccount);
}