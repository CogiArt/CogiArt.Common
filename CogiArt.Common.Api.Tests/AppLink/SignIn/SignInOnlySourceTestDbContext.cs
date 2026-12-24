// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>An app that is a source itself and takes only the sign-in, with no library Auth area: the role as it is used.</summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class SignInOnlySourceTestDbContext(DbContextOptions<SignInOnlySourceTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(
            CogiArtCommonAreas.AppLinkSource | CogiArtCommonAreas.SignInOnly | CogiArtCommonAreas.WithoutSpeech);
}
