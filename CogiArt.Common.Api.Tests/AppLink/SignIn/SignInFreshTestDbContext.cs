// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>A linked app with every area whose settings can let content out: AI, speech, tool connections, devices.</summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class SignInFreshTestDbContext(DbContextOptions<SignInFreshTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(
            CogiArtCommonAreas.Auth | CogiArtCommonAreas.Llm | CogiArtCommonAreas.AppLinkLinked | CogiArtCommonAreas.SignInLinked
            | CogiArtCommonAreas.Mcp | CogiArtCommonAreas.McpClient | CogiArtCommonAreas.Devices);
}
