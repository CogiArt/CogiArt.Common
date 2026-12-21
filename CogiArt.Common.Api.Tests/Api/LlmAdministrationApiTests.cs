// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Tests.Integration;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

/// <summary>
/// <c>GET api/llm/administration</c> tells the UI the app's switch for a key over plain http, so the UI's address rule follows the
/// rule the API applies: off by default, on when the app sets <c>Llm.AllowKeyOverPlainHttp</c>.
/// </summary>
[TestFixture]
[NonParallelizable]
public class LlmAdministrationApiTests
{
    private const string AdministrationPath = "/api/llm/administration";
    private const string AllowKeyOverPlainHttpProperty = "allowKeyOverPlainHttp";

    [OneTimeSetUp]
    public async Task OneTimeSetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task By_default_a_key_over_plain_http_is_not_allowed()
    {
        await using var host = await TestHost.StartLlmAsync();

        var body = JsonDocument.Parse(await host.Client.GetStringAsync(AdministrationPath)).RootElement;

        body.GetProperty(AllowKeyOverPlainHttpProperty).GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task The_answer_follows_the_app_switch_for_a_key_over_plain_http()
    {
        await using var host = await TestHost.StartLlmAsync(llm => llm.AllowKeyOverPlainHttp = true);

        var body = JsonDocument.Parse(await host.Client.GetStringAsync(AdministrationPath)).RootElement;

        body.GetProperty(AllowKeyOverPlainHttpProperty).GetBoolean().ShouldBeTrue();
        body.GetProperty("providerSettingsLocked").GetBoolean().ShouldBeFalse();
    }
}
