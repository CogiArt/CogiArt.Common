// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Sync;
using CogiArt.Common.Api.Llm.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The names of the three LLM tables are copied from Auditus' model snapshot (3e584f76, lines 536-720 and 2320-2360): when they
/// match, an app that switches to the library keeps its providers, models and sync log as they are, and its next migration shows no
/// change. The defaults of <c>priority</c> and <c>added_by_sync</c> exist only in Auditus' migrations and must not be declared here.
/// <c>llm_task_model</c> is new.
/// </summary>
[TestFixture]
public class LlmModelNameTests
{
    [Test]
    public void Provider_setting_names_match_the_auditus_snapshot()
    {
        var entity = Entity<LlmProviderSetting>();
        var table = StoreObjectIdentifier.Table("llm_provider_setting");

        entity.GetTableName().ShouldBe("llm_provider_setting");
        entity.FindPrimaryKey().ShouldNotBeNull().GetName().ShouldBe("pk_llm_provider_setting");
        entity.FindProperty(nameof(LlmProviderSetting.Id))!.ValueGenerated.ShouldBe(ValueGenerated.OnAdd);
        Column(entity, nameof(LlmProviderSetting.Id), table).ShouldBe(("id", "uuid", false));
        Column(entity, nameof(LlmProviderSetting.ProviderId), table).ShouldBe(("provider_id", "character varying(50)", false));
        Column(entity, nameof(LlmProviderSetting.ProviderName), table).ShouldBe(("provider_name", "character varying(200)", false));
        Column(entity, nameof(LlmProviderSetting.ProtectedApiKey), table).ShouldBe(("protected_api_key", "character varying(4000)", true));
        Column(entity, nameof(LlmProviderSetting.BaseUrl), table).ShouldBe(("base_url", "character varying(500)", true));
        Column(entity, nameof(LlmProviderSetting.ApiVersion), table).ShouldBe(("api_version", "character varying(50)", true));
        Column(entity, nameof(LlmProviderSetting.RequiresApiKey), table).ShouldBe(("requires_api_key", "boolean", false));
        Column(entity, nameof(LlmProviderSetting.IsEnabled), table).ShouldBe(("is_enabled", "boolean", false));
        Column(entity, nameof(LlmProviderSetting.Priority), table).ShouldBe(("priority", "integer", false));
        entity.GetKeys().Where(key => !key.IsPrimaryKey()).Select(key => key.GetName()).ShouldBe(["ak_llm_provider_setting_provider_id"]);
        var index = entity.GetIndexes().ShouldHaveSingleItem();
        index.GetDatabaseName().ShouldBe("ix_llm_provider_setting_provider_id");
        index.IsUnique.ShouldBeTrue();
        index.Properties.Select(property => property.Name).ShouldBe([nameof(LlmProviderSetting.ProviderId)]);
        entity.GetForeignKeys().ShouldBeEmpty();
        entity.GetCheckConstraints().ShouldBeEmpty();
    }

    [Test]
    public void Provider_setting_declares_no_default_for_priority() =>
        Entity<LlmProviderSetting>().FindProperty(nameof(LlmProviderSetting.Priority))!.GetDefaultValueSql().ShouldBeNull();

    [Test]
    public void Provider_setting_declares_no_default_value_at_all() =>
        Entity<LlmProviderSetting>().GetProperties().Where(property => property.TryGetDefaultValue(out _)).ShouldBeEmpty();

    [Test]
    public void Model_setting_names_match_the_auditus_snapshot()
    {
        var entity = Entity<LlmModelSetting>();
        var table = StoreObjectIdentifier.Table("llm_model_setting");

        entity.GetTableName().ShouldBe("llm_model_setting");
        entity.FindPrimaryKey().ShouldNotBeNull().GetName().ShouldBe("pk_llm_model_setting");
        entity.FindProperty(nameof(LlmModelSetting.Id))!.ValueGenerated.ShouldBe(ValueGenerated.OnAdd);
        Column(entity, nameof(LlmModelSetting.Id), table).ShouldBe(("id", "uuid", false));
        Column(entity, nameof(LlmModelSetting.ModelId), table).ShouldBe(("model_id", "character varying(100)", false));
        Column(entity, nameof(LlmModelSetting.ModelName), table).ShouldBe(("model_name", "character varying(200)", false));
        Column(entity, nameof(LlmModelSetting.ApiModelId), table).ShouldBe(("api_model_id", "character varying(100)", false));
        Column(entity, nameof(LlmModelSetting.ProviderId), table).ShouldBe(("provider_id", "character varying(50)", false));
        Column(entity, nameof(LlmModelSetting.IsEnabled), table).ShouldBe(("is_enabled", "boolean", false));
        Column(entity, nameof(LlmModelSetting.IsDefault), table).ShouldBe(("is_default", "boolean", false));
        Column(entity, nameof(LlmModelSetting.AddedBySync), table).ShouldBe(("added_by_sync", "boolean", false));

        var indexes = entity.GetIndexes().ToDictionary(index => index.GetDatabaseName()!);
        indexes.Keys.ShouldBe(["ix_llm_model_setting_is_default", "ix_llm_model_setting_model_id", "ix_llm_model_setting_provider_id"], ignoreOrder: true);
        indexes["ix_llm_model_setting_is_default"].IsUnique.ShouldBeTrue();
        indexes["ix_llm_model_setting_is_default"].GetFilter().ShouldBe("\"is_default\" = true");
        indexes["ix_llm_model_setting_model_id"].IsUnique.ShouldBeTrue();
        indexes["ix_llm_model_setting_model_id"].GetFilter().ShouldBeNull();
        indexes["ix_llm_model_setting_provider_id"].IsUnique.ShouldBeFalse();

        var foreignKey = entity.GetForeignKeys().ShouldHaveSingleItem();
        foreignKey.GetConstraintName().ShouldBe("fk_llm_model_setting_llm_provider_setting_provider_id");
        foreignKey.PrincipalEntityType.ClrType.ShouldBe(typeof(LlmProviderSetting));
        foreignKey.PrincipalKey.Properties.Select(property => property.Name).ShouldBe([nameof(LlmProviderSetting.ProviderId)]);
        foreignKey.Properties.Select(property => property.Name).ShouldBe([nameof(LlmModelSetting.ProviderId)]);
        foreignKey.DeleteBehavior.ShouldBe(DeleteBehavior.Cascade);
        entity.GetCheckConstraints().ShouldBeEmpty();
    }

    [Test]
    public void Model_setting_declares_no_default_for_added_by_sync() =>
        Entity<LlmModelSetting>().GetProperties().Where(property => property.TryGetDefaultValue(out _) || property.GetDefaultValueSql() is not null)
            .ShouldBeEmpty();

    [Test]
    public void Sync_log_names_match_the_auditus_snapshot()
    {
        var entity = Entity<LlmModelSyncLog>();
        var table = StoreObjectIdentifier.Table("llm_model_sync_log");

        entity.GetTableName().ShouldBe("llm_model_sync_log");
        entity.FindPrimaryKey().ShouldNotBeNull().GetName().ShouldBe("pk_llm_model_sync_log");
        entity.FindProperty(nameof(LlmModelSyncLog.Id))!.ValueGenerated.ShouldBe(ValueGenerated.OnAdd);
        Column(entity, nameof(LlmModelSyncLog.Id), table).ShouldBe(("id", "uuid", false));
        Column(entity, nameof(LlmModelSyncLog.ProviderId), table).ShouldBe(("provider_id", "character varying(50)", false));
        Column(entity, nameof(LlmModelSyncLog.ProviderName), table).ShouldBe(("provider_name", "character varying(200)", false));
        Column(entity, nameof(LlmModelSyncLog.SyncedUtc), table).ShouldBe(("synced_utc", "timestamp with time zone", false));
        Column(entity, nameof(LlmModelSyncLog.NewModelsCount), table).ShouldBe(("new_models_count", "integer", false));
        Column(entity, nameof(LlmModelSyncLog.FailedModelsCount), table).ShouldBe(("failed_models_count", "integer", false));
        Column(entity, nameof(LlmModelSyncLog.DeactivatedModelsCount), table).ShouldBe(("deactivated_models_count", "integer", false));
        Column(entity, nameof(LlmModelSyncLog.NewModelNames), table).ShouldBe(("new_model_names", "text[]", false));
        Column(entity, nameof(LlmModelSyncLog.FailedModelNames), table).ShouldBe(("failed_model_names", "text[]", false));
        Column(entity, nameof(LlmModelSyncLog.DeactivatedModelNames), table).ShouldBe(("deactivated_model_names", "text[]", false));
        var index = entity.GetIndexes().ShouldHaveSingleItem();
        index.GetDatabaseName().ShouldBe("ix_llm_model_sync_log_synced_utc");
        index.IsUnique.ShouldBeFalse();
        entity.GetForeignKeys().ShouldBeEmpty();
        entity.GetCheckConstraints().ShouldBeEmpty();
    }

    [Test]
    public void Sync_log_test_results_are_json_with_an_integer_error_kind()
    {
        var owned = Entity<LlmModelSyncTestResult>();

        owned.IsMappedToJson().ShouldBeTrue();
        owned.GetContainerColumnName().ShouldBe("model_test_results");
        StoreType("llm_model_sync_log", "model_test_results").ShouldBe("jsonb");
        owned.GetTableName().ShouldBe("llm_model_sync_log");
        owned.GetProperties().Where(property => !property.IsShadowProperty()).Select(property => (property.Name, property.ClrType)).ShouldBe(
            [
                (nameof(LlmModelSyncTestResult.ApiModelId), typeof(string)),
                (nameof(LlmModelSyncTestResult.DurationMs), typeof(int)),
                (nameof(LlmModelSyncTestResult.ErrorKind), typeof(ModelTestErrorKind?)),
                (nameof(LlmModelSyncTestResult.ModelName), typeof(string)),
                (nameof(LlmModelSyncTestResult.Passed), typeof(bool)),
            ],
            ignoreOrder: true);
        owned.FindProperty(nameof(LlmModelSyncTestResult.ErrorKind))!.GetProviderClrType().ShouldBeNull();
        owned.FindProperty(nameof(LlmModelSyncTestResult.ErrorKind))!.GetTypeMapping().Converter.ShouldNotBeNull()
            .ProviderClrType.ShouldBe(typeof(int));
        owned.FindOwnership().ShouldNotBeNull().GetConstraintName().ShouldBe("fk_llm_model_sync_log_llm_model_sync_log_llm_model_sync_log_id");
    }

    [Test]
    public void The_error_kind_numbers_are_frozen()
    {
        Enum.GetValues<ModelTestErrorKind>().ToDictionary(kind => kind.ToString(), kind => (int)kind).ShouldBe(new Dictionary<string, int>
        {
            ["Timeout"] = 0,
            ["Unauthorized"] = 1,
            ["RateLimited"] = 2,
            ["BadAnswer"] = 3,
            ["Unreachable"] = 4,
            ["Other"] = 5,
            ["DestinationNotApproved"] = 6,
            ["AddressNotAllowed"] = 7,
            ["ProviderResting"] = 8,
        });
    }

    [Test]
    public void Task_model_names_are_the_planned_ones()
    {
        var entity = Entity<LlmTaskModel>();
        var table = StoreObjectIdentifier.Table("llm_task_model");

        entity.GetTableName().ShouldBe("llm_task_model");
        entity.FindPrimaryKey().ShouldNotBeNull().GetName().ShouldBe("pk_llm_task_model");
        entity.FindPrimaryKey()!.Properties.Select(property => property.Name).ShouldBe([nameof(LlmTaskModel.TaskKey)]);
        entity.FindProperty(nameof(LlmTaskModel.TaskKey))!.ValueGenerated.ShouldBe(ValueGenerated.Never);
        Column(entity, nameof(LlmTaskModel.TaskKey), table).ShouldBe(("task_key", "text", false));
        Column(entity, nameof(LlmTaskModel.ModelSettingId), table).ShouldBe(("model_setting_id", "uuid", false));
        Column(entity, nameof(LlmTaskModel.UpdatedUtc), table).ShouldBe(("updated_utc", "timestamp with time zone", false));
        var index = entity.GetIndexes().ShouldHaveSingleItem();
        index.GetDatabaseName().ShouldBe("ix_llm_task_model_model_setting_id");
        index.IsUnique.ShouldBeFalse();
        entity.GetCheckConstraints().ShouldBeEmpty();
    }

    [Test]
    public void Task_model_cascades_from_the_model_setting()
    {
        var foreignKey = Entity<LlmTaskModel>().GetForeignKeys().ShouldHaveSingleItem();

        foreignKey.GetConstraintName().ShouldBe("fk_llm_task_model_llm_model_setting_model_setting_id");
        foreignKey.PrincipalEntityType.ClrType.ShouldBe(typeof(LlmModelSetting));
        foreignKey.PrincipalKey.IsPrimaryKey().ShouldBeTrue();
        foreignKey.Properties.Select(property => property.Name).ShouldBe([nameof(LlmTaskModel.ModelSettingId)]);
        foreignKey.DeleteBehavior.ShouldBe(DeleteBehavior.Cascade);
    }

    private static IEntityType Entity<T>()
    {
        using var context = TestDatabase.CreateContext();
        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(T)).ShouldNotBeNull();
    }

    private static string? StoreType(string table, string column)
    {
        using var context = TestDatabase.CreateContext();
        return context.GetService<IDesignTimeModel>().Model.GetRelationalModel().FindTable(table, null).ShouldNotBeNull()
            .FindColumn(column).ShouldNotBeNull().StoreType;
    }

    private static (string?, string?, bool) Column(IEntityType entity, string property, StoreObjectIdentifier table)
    {
        var column = entity.FindProperty(property).ShouldNotBeNull();
        return (column.GetColumnName(table), column.GetColumnType(table), column.IsColumnNullable(table));
    }
}