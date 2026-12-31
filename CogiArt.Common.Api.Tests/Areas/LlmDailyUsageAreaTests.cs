// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Usage;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Areas;

/// <summary>
/// The daily count is opt-in: an app that did not switch it on has no table, registers nothing of it and logs no error; switch and
/// table must agree.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LlmDailyUsageAreaTests
{
    [Test]
    public async Task An_app_without_the_switch_answers_not_counted_and_logs_no_error()
    {
        await TestDatabase.ResetAsync();
        await using var host = await TestHost.StartLlmAsync();

        var response = await host.Client.GetAsync("/api/llm/usage/today");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var today = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        (today.GetProperty("counted").GetBoolean(), today.GetProperty("calls").GetInt64()).ShouldBe((false, 0L));
        await using var scope = host.Services.CreateAsyncScope();
        scope.ServiceProvider.GetService<ILlmCallRecorder>().ShouldBeNull();
        scope.ServiceProvider.GetService<ILlmDailyUsageStore>().ShouldBeNull();
        host.Logs.Entries.Where(entry => entry.IsError).ShouldBeEmpty();
    }

    [Test]
    public void The_switch_without_the_table_is_a_mismatch()
    {
        using var context = TestDatabase.CreateContext();

        CogiArtCommonModelCheck.Mismatches(context.Model, speechEnabled: true, llmEnabled: true, llmDailyUsageEnabled: true)
            .ShouldBe([CogiArtCommonModelCheck.LlmDailyUsageWithoutTableMessage]);
    }

    [Test]
    public void The_table_without_the_switch_is_a_mismatch()
    {
        using var context = new CountingTestDbContext(
            new DbContextOptionsBuilder<CountingTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);

        CogiArtCommonModelCheck.Mismatches(context.Model, speechEnabled: true, llmEnabled: true)
            .ShouldBe([CogiArtCommonModelCheck.LlmDailyUsageTableWithoutCountMessage]);
    }
}
