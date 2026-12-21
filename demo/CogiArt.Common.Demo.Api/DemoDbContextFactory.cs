// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CogiArt.Common.Demo.Api;

/// <summary>
/// Builds the context for the EF tools (<c>dotnet ef migrations add</c>) with the same provider and naming as the running app; the
/// connection string is only used by commands that touch the database.
/// </summary>
public sealed class DemoDbContextFactory : IDesignTimeDbContextFactory<DemoDbContext>
{
    public DemoDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<DemoDbContext>();
        DemoDatabase.Configure(options, DemoSettings.DesignTimeConnectionString);
        return new DemoDbContext(options.Options);
    }
}