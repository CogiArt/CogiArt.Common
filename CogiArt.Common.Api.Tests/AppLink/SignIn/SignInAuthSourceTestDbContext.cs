// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>A source app that signs its owner in with the library's Auth area.</summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class SignInAuthSourceTestDbContext(DbContextOptions<SignInAuthSourceTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(
            CogiArtCommonAreas.Auth | CogiArtCommonAreas.Passkeys | CogiArtCommonAreas.AppLinkSource | CogiArtCommonAreas.SignInSource
            | CogiArtCommonAreas.WithoutSpeech);
}
