// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>A place with the Auth, MCP, MCP client and device areas.</summary>
internal sealed class OwnProofAreasTestDbContext(DbContextOptions<OwnProofAreasTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(
            CogiArtCommonAreas.Auth | CogiArtCommonAreas.Mcp | CogiArtCommonAreas.McpClient | CogiArtCommonAreas.Devices
            | CogiArtCommonAreas.WithoutSpeech);
}
