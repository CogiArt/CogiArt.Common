// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Tasks;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The owner reset and the links between apps: a linked app loses its link and everything it inherited, a source app cuts off every
/// connected app. What the owner entered in this app stays.
/// </summary>
[TestFixture]
[NonParallelizable]
public class OwnerResetAppLinkTests
{
    private const string SharedProviderId = "shared";
    private const string OwnProviderId = "own";

    private static readonly DateTime Now = new(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Earlier = Now.AddDays(-2);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_linked_app_loses_the_link_and_every_inherited_provider_with_its_key_and_models()
    {
        await using (var context = Context())
        {
            var inherited = Model(SharedProviderId, "inherited", isDefault: true);
            context.AddRange(
                Provider(SharedProviderId, isShared: true), Provider(OwnProviderId, isShared: false), inherited,
                Model(OwnProviderId, "mine", isDefault: false));
            context.Add(new LlmTaskModel { TaskKey = "correction", ModelSettingId = inherited.Id });
            context.Add(new AppLinkSource
            {
                Id = AppLinkSource.SingleId, LinkId = Guid.NewGuid(), SourceAddress = "https://source.example.com/",
                SourceName = "Source", ProtectedToken = "token", ProtectedLinkKey = "key", State = AppLinkLinkState.Active,
            });
            await context.SaveChangesAsync();
        }

        await ResetAsync();

        await using var after = Context();
        (await after.Set<AppLinkSource>().CountAsync()).ShouldBe(0);
        var provider = (await after.Set<LlmProviderSetting>().ToListAsync()).ShouldHaveSingleItem();
        provider.ProviderId.ShouldBe(OwnProviderId);
        provider.ProtectedApiKey.ShouldNotBeNull();
        var model = (await after.Set<LlmModelSetting>().ToListAsync()).ShouldHaveSingleItem();
        model.ModelId.ShouldBe("mine");
        model.IsDefault.ShouldBeFalse();
        (await after.Set<LlmTaskModel>().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_source_app_revokes_the_connected_apps_and_deletes_the_waiting_codes()
    {
        var active = Client(AppLinkClientState.Active, revoked: null);
        var revoked = Client(AppLinkClientState.Revoked, Earlier);
        await using (var context = Context())
        {
            context.AddRange(active, revoked, Client(AppLinkClientState.Waiting, revoked: null));
            await context.SaveChangesAsync();
        }

        await ResetAsync();

        await using var after = Context();
        var rows = await after.Set<AppLinkClient>().ToDictionaryAsync(client => client.Id);
        rows.Keys.ShouldBe([active.Id, revoked.Id], ignoreOrder: true);
        rows[active.Id].State.ShouldBe(AppLinkClientState.Revoked);
        rows[active.Id].RevokedUtc.ShouldBe(Now);
        rows[active.Id].ProtectedLinkKey.ShouldNotBeNull();
        rows[revoked.Id].RevokedUtc.ShouldBe(Earlier);
    }

    private static FullTestDbContext Context() => new(
        new DbContextOptionsBuilder<FullTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);

    private static async Task ResetAsync()
    {
        await using var context = Context();
        await new OwnerReset<FullTestDbContext>(context).ResetAsync(Now);
    }

    private static LlmProviderSetting Provider(string providerId, bool isShared) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = "https://models.example.com/v1/",
        RequiresApiKey = true, IsEnabled = true, ProtectedApiKey = "protected", IsShared = isShared,
    };

    private static LlmModelSetting Model(string providerId, string modelId, bool isDefault) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ModelId = modelId, ModelName = modelId, ApiModelId = modelId, IsEnabled = true,
        IsDefault = isDefault,
    };

    private static AppLinkClient Client(AppLinkClientState state, DateTime? revoked) => new()
    {
        Id = Guid.NewGuid(), State = state, CreatedUtc = Earlier, RevokedUtc = revoked, AllowedSections = "ai-providers",
        ProtectedLinkKey = state == AppLinkClientState.Waiting ? null : "key",
        TokenHash = state == AppLinkClientState.Waiting ? null : Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"),
        CodeHash = state == AppLinkClientState.Waiting ? "hash" : null,
        CodeExpiresUtc = state == AppLinkClientState.Waiting ? Now.AddMinutes(5) : null,
    };
}
