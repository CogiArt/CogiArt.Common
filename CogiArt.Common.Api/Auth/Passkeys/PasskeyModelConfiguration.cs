// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Common.Api.Auth.Accounts;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Auth.Passkeys;

/// <summary>Maps the owner's passkeys to <c>owner_passkey</c>; they go with the owner row.</summary>
public static class PasskeyModelConfiguration
{
    public const string Table = "owner_passkey";
    public const string CredentialIdIndexName = "ix_owner_passkey_credential_id";
    public const string OwnerIndexName = "ix_owner_passkey_owner_id";
    public const string ValuesName = "ck_owner_passkey_values";

    public static string Values { get; } =
        "octet_length(credential_id) BETWEEN 1 AND " + PasskeyDefaults.CredentialIdMaxBytes.ToString(CultureInfo.InvariantCulture)
        + " AND sign_count >= 0 AND char_length(name) > 0";

    internal static void Apply(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<OwnerPasskey>(entity =>
        {
            entity.ToTable(Table, table => table.HasCheckConstraint(ValuesName, Values));
            entity.Property(passkey => passkey.Id).ValueGeneratedNever();
            entity.HasIndex(passkey => passkey.CredentialId).IsUnique().HasDatabaseName(CredentialIdIndexName);
            entity.HasIndex(passkey => passkey.OwnerId).HasDatabaseName(OwnerIndexName);
            entity.HasOne<OwnerAccount>().WithMany().HasForeignKey(passkey => passkey.OwnerId).OnDelete(DeleteBehavior.Cascade);
        });
}
