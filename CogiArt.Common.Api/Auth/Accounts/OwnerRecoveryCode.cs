// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;

namespace CogiArt.Common.Api.Auth.Accounts;

/// <summary>
/// One recovery code of the owner, in <c>owner_recovery_code</c>. Only a password hash of the normalized code is stored
/// (<see cref="CodeHash"/>), never the code. A code is used once: <see cref="UsedUtc"/> is set by a conditional update, so two parallel
/// uses cannot both pass. A new set replaces every earlier row; removing the owner removes its codes.
/// </summary>
public class OwnerRecoveryCode
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    [MaxLength(AuthFieldLimits.PasswordHashLength)]
    public string CodeHash { get; set; } = string.Empty;

    public DateTime CreatedUtc { get; set; }

    public DateTime? UsedUtc { get; set; }

    public override string ToString() => nameof(OwnerRecoveryCode);
}