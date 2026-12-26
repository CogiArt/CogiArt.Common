// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>
/// One passkey of the owner, in <c>owner_passkey</c>: the credential id the authenticator names (unique), its COSE public key, the user
/// handle it was made for, the last signature counter and the owner's own name for it. No private key ever reaches the server. The
/// string form names the type only.
/// </summary>
public class OwnerPasskey
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    [MaxLength(PasskeyDefaults.CredentialIdMaxBytes)]
    public byte[] CredentialId { get; set; } = [];

    [MaxLength(PasskeyDefaults.PublicKeyMaxBytes)]
    public byte[] PublicKey { get; set; } = [];

    [MaxLength(PasskeyDefaults.UserHandleBytes)]
    public byte[] UserHandle { get; set; } = [];

    public long SignCount { get; set; }

    [MaxLength(PasskeyDefaults.NameMaxLength)]
    public string Name { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    public DateTime? LastUsedUtc { get; set; }

    public override string ToString() => nameof(OwnerPasskey);
}
