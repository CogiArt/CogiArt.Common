// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>A place with the Auth and LLM areas that other apps are linked to.</summary>
internal sealed class OwnProofSourceTestDbContext(DbContextOptions<OwnProofSourceTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(
            CogiArtCommonAreas.Auth | CogiArtCommonAreas.Llm | CogiArtCommonAreas.AppLinkSource | CogiArtCommonAreas.SignInSource | CogiArtCommonAreas.WithoutSpeech);
}
