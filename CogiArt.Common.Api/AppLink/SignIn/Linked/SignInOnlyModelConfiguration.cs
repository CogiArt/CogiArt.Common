// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.AppLink.SignIn.Linked;

/// <summary>The tables of an app that takes only the sign-in: the link, the sign-in rows and the sign-out state.</summary>
internal static class SignInOnlyModelConfiguration
{
    internal static void Apply(ModelBuilder modelBuilder)
    {
        AppLinkLinkedModelConfiguration.ApplyLink(modelBuilder);
        SignInLinkedModelConfiguration.Apply(modelBuilder, librarySessions: false);
        modelBuilder.Entity<SignInOwnSignOutState>(entity =>
        {
            entity.ToTable(SignInTables.OwnSignOut);
            entity.Property(row => row.Id).ValueGeneratedNever();
        });
    }
}
