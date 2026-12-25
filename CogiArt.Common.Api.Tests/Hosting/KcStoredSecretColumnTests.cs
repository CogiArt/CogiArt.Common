// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary><see cref="KcStoredSecretCheck"/> looks at every protected column of the library's model, except those named here with a reason.</summary>
[TestFixture]
public class KcStoredSecretColumnTests
{
    private const string ReplacedByItself = "the key of an audit trail or address pseudonym is replaced when it does not open";
    private const string ShortLived = "ends by itself";

    private static readonly Dictionary<string, string> Exceptions = new(StringComparer.Ordinal)
    {
        ["app_link_client.protected_code_secret"] = ShortLived,
        ["app_sign_in_session.protected_reference"] = ShortLived,
        ["app_sign_in_sign_off.protected_reference"] = ShortLived,
        ["device_audit_key.protected_key"] = ReplacedByItself,
        ["mcp_client_audit_key.protected_key"] = ReplacedByItself,
        ["mcp_client_connection.previous_token_protected"] = "stands only beside token_protected",
    };

    [Test]
    public void Every_protected_column_of_the_library_is_looked_at_or_named_here()
    {
        var options = new DbContextOptionsBuilder<FullTestDbContext>().UseNpgsql("Host=unused").UseSnakeCaseNamingConvention().Options;
        using var context = new FullTestDbContext(options);

        var inModel = context.Model.GetEntityTypes()
            .SelectMany(entity => entity.GetProperties().Select(property => $"{entity.GetTableName()}.{property.GetColumnName()}"))
            .Where(column => column.Contains("protected", StringComparison.Ordinal));

        KcStoredSecretCheck.Columns.Select(column => $"{column.Table}.{column.Name}").Concat(Exceptions.Keys).ShouldBe(inModel, ignoreOrder: true);
    }
}
