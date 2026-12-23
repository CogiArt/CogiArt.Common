// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>A place with the Auth and LLM areas that is linked to another app.</summary>
internal sealed class OwnProofLinkedTestDbContext(DbContextOptions<OwnProofLinkedTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(
            CogiArtCommonAreas.Auth | CogiArtCommonAreas.Llm | CogiArtCommonAreas.AppLinkLinked | CogiArtCommonAreas.WithoutSpeech);
}
