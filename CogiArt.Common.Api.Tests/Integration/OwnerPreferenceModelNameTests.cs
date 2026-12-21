// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Preferences;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The names below are copied from Auditus' model snapshot (3e584f76): when they match, an app that switches to the library keeps
/// its table and data as they are.
/// </summary>
[TestFixture]
public class OwnerPreferenceModelNameTests
{
    [Test]
    public void Owner_preference_names_match_the_auditus_snapshot()
    {
        using var context = TestDatabase.CreateContext();
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(OwnerPreference)).ShouldNotBeNull();
        var table = StoreObjectIdentifier.Table("owner_preference");

        entity.GetTableName().ShouldBe("owner_preference");
        entity.FindPrimaryKey().ShouldNotBeNull().GetName().ShouldBe("pk_owner_preference");
        Column(entity, nameof(OwnerPreference.OwnerId), table).ShouldBe(("owner_id", "integer"));
        Column(entity, nameof(OwnerPreference.Theme), table).ShouldBe(("theme", "character varying(16)"));
        Column(entity, nameof(OwnerPreference.UiLanguage), table).ShouldBe(("ui_language", "character varying(2)"));
        Column(entity, nameof(OwnerPreference.UpdatedUtc), table).ShouldBe(("updated_utc", "timestamp with time zone"));
        entity.FindProperty(nameof(OwnerPreference.OwnerId))!.ValueGenerated.ShouldBe(ValueGenerated.Never);

        var checks = entity.GetCheckConstraints().ToDictionary(check => check.Name!, check => check.Sql);
        checks.ShouldBe(new Dictionary<string, string>
        {
            ["ck_owner_preference_theme"] = "theme IS NULL OR theme IN ('light', 'klacks', 'dark', 'high-contrast', 'blue', 'warm', 'oled', 'dimmed')",
            ["ck_owner_preference_ui_language"] = "ui_language IS NULL OR ui_language IN ('de', 'en', 'fr', 'it')",
        });
    }

    private static (string?, string?) Column(IEntityType entity, string property, StoreObjectIdentifier table)
    {
        var column = entity.FindProperty(property).ShouldNotBeNull();
        return (column.GetColumnName(table), column.GetColumnType(table));
    }
}
