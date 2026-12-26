// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>A place whose owner may confirm with a passkey, with every area that asks for an own proof.</summary>
internal sealed class PasskeyTestDbContext(DbContextOptions<PasskeyTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(
            CogiArtCommonAreas.Auth | CogiArtCommonAreas.Passkeys | CogiArtCommonAreas.Llm | CogiArtCommonAreas.AppLinkSource
            | CogiArtCommonAreas.SignInSource | CogiArtCommonAreas.WithoutSpeech);
}
