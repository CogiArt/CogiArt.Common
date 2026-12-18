// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Klacks.Common.Api.Tests.Areas;

/// <summary>
/// At host start the library compares the app's EF model with the area switches: speech on needs the speech tables, speech off must
/// not have them, and the same for the LLM, the MCP and the Auth area. A mismatch stops the start with a message that names the switch and the fix. Only the
/// model is read: the connection string points to a closed port, so any database call would fail the consistent cases.
/// </summary>
[TestFixture]
public class KlacksCommonModelCheckTests
{
    private const string ClosedDatabase = "Host=127.0.0.1;Port=9;Database=none;Username=none;Password=none;Timeout=1";
    private const string ClosedSpeechService = "http://127.0.0.1:9/";
    private const string TestSecretPurpose = "Klacks.Common.Tests.Secrets.v1";

    [Test]
    public async Task Speech_on_without_the_speech_tables_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync<PreferencesOnlyTestDbContext>(speech: true, llm: false));

        failure.Message.ShouldBe(KlacksCommonModelCheck.SpeechWithoutTablesMessage);
        failure.Message.ShouldContain("Speech.Enabled");
        failure.Message.ShouldContain("WithoutSpeech");
    }

    [Test]
    public async Task Speech_off_with_the_speech_tables_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync<SpeechOnlyTestDbContext>(speech: false, llm: false));

        failure.Message.ShouldBe(KlacksCommonModelCheck.SpeechTablesWithoutAreaMessage);
        failure.Message.ShouldContain("Speech.Enabled");
        failure.Message.ShouldContain("WithoutSpeech");
    }

    [Test]
    public async Task Llm_on_without_the_llm_tables_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync<SpeechOnlyTestDbContext>(speech: true, llm: true));

        failure.Message.ShouldBe(KlacksCommonModelCheck.LlmWithoutTablesMessage);
        failure.Message.ShouldContain("Llm.Enabled");
        failure.Message.ShouldContain("KlacksCommonAreas.Llm");
    }

    [Test]
    public async Task Llm_off_with_the_llm_tables_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync<TestDbContext>(speech: true, llm: false));

        failure.Message.ShouldBe(KlacksCommonModelCheck.LlmTablesWithoutAreaMessage);
        failure.Message.ShouldContain("Llm.Enabled");
        failure.Message.ShouldContain("KlacksCommonAreas.Llm");
    }

    [Test]
    public async Task Both_areas_wrong_name_both_fixes()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync<LlmWithoutSpeechTestDbContext>(speech: true, llm: false));

        failure.Message.ShouldContain(KlacksCommonModelCheck.SpeechWithoutTablesMessage);
        failure.Message.ShouldContain(KlacksCommonModelCheck.LlmTablesWithoutAreaMessage);
    }

    [Test]
    public async Task Speech_and_llm_on_with_both_table_sets_starts()
    {
        using var host = await StartAsync<TestDbContext>(speech: true, llm: true);
    }

    [Test]
    public async Task Speech_and_llm_off_without_their_tables_starts()
    {
        using var host = await StartAsync<PreferencesOnlyTestDbContext>(speech: false, llm: false);
    }

    [Test]
    public async Task Speech_only_and_llm_only_hosts_with_their_tables_start()
    {
        using var speechOnly = await StartAsync<SpeechOnlyTestDbContext>(speech: true, llm: false);
        using var llmOnly = await StartAsync<LlmWithoutSpeechTestDbContext>(speech: false, llm: true);
    }

    [Test]
    public async Task Mcp_on_without_the_mcp_table_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync<TestDbContext>(speech: true, llm: true, mcp: true));

        failure.Message.ShouldBe(KlacksCommonModelCheck.McpWithoutTablesMessage);
        failure.Message.ShouldContain("Mcp.Enabled");
        failure.Message.ShouldContain("KlacksCommonAreas.Mcp");
    }

    [Test]
    public async Task Mcp_off_with_the_mcp_table_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync<McpTestDbContext>(speech: true, llm: true));

        failure.Message.ShouldBe(KlacksCommonModelCheck.McpTablesWithoutAreaMessage);
        failure.Message.ShouldContain("Mcp.Enabled");
        failure.Message.ShouldContain("KlacksCommonAreas.Mcp");
    }

    [Test]
    public async Task Mcp_on_with_the_mcp_table_starts()
    {
        using var host = await StartAsync<McpTestDbContext>(speech: true, llm: true, mcp: true);
    }

    [Test]
    public async Task Auth_on_without_the_auth_tables_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync<McpTestDbContext>(speech: true, llm: true, mcp: true, auth: true));

        failure.Message.ShouldBe(KlacksCommonModelCheck.AuthWithoutTablesMessage);
        failure.Message.ShouldContain("Auth.Enabled");
        failure.Message.ShouldContain("KlacksCommonAreas.Auth");
    }

    [Test]
    public async Task Auth_off_with_the_auth_tables_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartAsync<AuthTestDbContext>(speech: true, llm: true, mcp: true));

        failure.Message.ShouldBe(KlacksCommonModelCheck.AuthTablesWithoutAreaMessage);
        failure.Message.ShouldContain("Auth.Enabled");
        failure.Message.ShouldContain("KlacksCommonAreas.Auth");
    }

    [Test]
    public async Task Auth_on_with_the_auth_tables_starts()
    {
        using var host = await StartAsync<AuthTestDbContext>(speech: true, llm: true, mcp: true, auth: true);
    }

    private static async Task<IHost> StartAsync<TContext>(bool speech, bool llm, bool mcp = false, bool auth = false)
        where TContext : DbContext
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        builder.Logging.ClearProviders();
        builder.Services.AddDbContext<TContext>(options => options.UseNpgsql(ClosedDatabase).UseSnakeCaseNamingConvention());
        builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        builder.Services.AddKlacksCommon<TContext>(options =>
        {
            options.Speech.Enabled = speech;
            options.Speech.LocalSttUrl = ClosedSpeechService;
            options.Llm.Enabled = llm;
            options.Llm.SecretPurpose = TestSecretPurpose;
            options.Mcp.Enabled = mcp;
            options.Mcp.TokenPrefix = "test_mcp_";
            options.Mcp.ServerName = "test-server";
            options.Mcp.SingleOwner = true;
            options.Auth.Enabled = auth;
            options.Auth.SecretPurpose = TestSecretPurpose;
            options.Auth.TotpIssuer = "Test App";
        });
        var host = builder.Build();
        try
        {
            await host.StartAsync();
            return host;
        }
        catch
        {
            host.Dispose();
            throw;
        }
    }
}
