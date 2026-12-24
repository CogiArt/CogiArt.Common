// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Demo.Api;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Architecture;

/// <summary>A change of the library's model needs a migration of the demo, or the demo no longer starts.</summary>
[TestFixture]
public sealed class DemoMigrationGuardTests
{
    [Test]
    public void The_migrations_of_the_demo_cover_its_model()
    {
        using var context = new DemoDbContextFactory().CreateDbContext([]);

        context.Database.HasPendingModelChanges().ShouldBeFalse("Run dotnet ef migrations add --context DemoDbContext in the demo API.");
    }
}
