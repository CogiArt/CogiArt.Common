// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The model of the Devices test hosts: preferences, Auth and Devices (speech off), so device tokens and the owner's cookie meet on one
/// host.
/// </summary>
/// <param name="options">Npgsql with snake_case names</param>
public sealed class DevicesTestDbContext(DbContextOptions<DevicesTestDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyCogiArtCommonConfigurations(
            CogiArtCommonAreas.WithoutSpeech | CogiArtCommonAreas.Auth | CogiArtCommonAreas.Devices);
}
