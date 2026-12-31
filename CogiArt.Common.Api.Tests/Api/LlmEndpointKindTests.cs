// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>
/// Every LLM route carries the kind of the plan's table, so the app's callback can put its policy on it; and the services no route
/// resolves (the preset seeder, the factory) are registered too.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LlmEndpointKindTests
{
    [Test]
    public async Task Every_llm_route_carries_the_kind_of_the_table()
    {
        await using var host = await TestHost.StartLlmAsync();

        host.LlmKinds.Count.ShouldBe(host.LlmKindsByRoute.Count);
        host.LlmKindsByRoute.Select(entry => $"{entry.Method} {entry.Route} {entry.Kind}").ShouldBe(
        [
            $"GET api/llm/providers {KcEndpointKind.Read}",
            $"POST api/llm/providers {KcEndpointKind.SecretWrite}",
            $"POST api/llm/providers/discover {KcEndpointKind.Write}",
            $"PUT api/llm/providers/{{providerId}} {KcEndpointKind.SecretWrite}",
            $"DELETE api/llm/providers/{{providerId}} {KcEndpointKind.Destructive}",
            $"GET api/llm/administration {KcEndpointKind.Read}",
            $"GET api/llm/usage/today {KcEndpointKind.Read}",
            $"GET api/llm/models {KcEndpointKind.Read}",
            $"POST api/llm/models {KcEndpointKind.Write}",
            $"POST api/llm/models/sync {KcEndpointKind.Write}",
            $"POST api/llm/providers/{{providerId}}/models/sync {KcEndpointKind.Write}",
            $"GET api/llm/models/sync-log {KcEndpointKind.Read}",
            $"PUT api/llm/models/{{modelId}}/enabled {KcEndpointKind.Destructive}",
            $"DELETE api/llm/models/{{modelId}} {KcEndpointKind.Destructive}",
            $"PUT api/llm/models/{{modelId}}/default {KcEndpointKind.Destructive}",
            $"GET api/llm/tasks {KcEndpointKind.Read}",
            $"PUT api/llm/tasks/{{taskKey}} {KcEndpointKind.Destructive}",
        ]);
    }

    [Test]
    public async Task The_preset_seeder_and_the_factory_resolve_in_a_scope()
    {
        await TestDatabase.ResetAsync();
        await using var host = await TestHost.StartLlmAsync();
        await using var scope = host.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<LlmProviderPresetSeeder>().SeedAsync(CancellationToken.None);
        (await scope.ServiceProvider.GetRequiredService<ILlmProviderFactory>().ResolveDefaultAsync(CancellationToken.None)).ShouldBeNull();
        scope.ServiceProvider.GetRequiredService<LlmProviderFactory>().ShouldBeSameAs(scope.ServiceProvider.GetRequiredService<ILlmProviderFactory>());
    }
}
