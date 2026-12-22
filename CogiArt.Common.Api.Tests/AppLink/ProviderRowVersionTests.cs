// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>The provider row is versioned by PostgreSQL's own <c>xmin</c>, so no app's database gets a column for it.</summary>
[TestFixture]
public class ProviderRowVersionTests
{
    private const string SystemColumn = "xmin";

    [Test]
    public void The_version_is_the_system_column_and_creates_no_sql()
    {
        using var context = new AppLinkLinkedTestDbContext(
            new DbContextOptionsBuilder<AppLinkLinkedTestDbContext>()
                .UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);
        var version = context.Model.FindEntityType(typeof(LlmProviderSetting))!.GetProperties()
            .Single(property => property.IsConcurrencyToken);
        var table = StoreObjectIdentifier.Table("llm_provider_setting");
        var generator = context.GetService<IMigrationsSqlGenerator>();

        version.GetColumnName(table).ShouldBe(SystemColumn);
        generator.Generate(
        [
            new AddColumnOperation
            {
                Name = SystemColumn, Table = "llm_provider_setting", ClrType = typeof(uint), ColumnType = "xid", IsRowVersion = true,
            },
        ]).ShouldBeEmpty();
        context.Database.GenerateCreateScript().ShouldNotContain(SystemColumn);
    }
}
