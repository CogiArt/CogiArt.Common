// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using System.Security.Cryptography.X509Certificates;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Hosting;
using Klacks.Common.Api.Llm;
using Klacks.Common.Api.Llm.Clients;
using Klacks.Common.Api.Llm.Settings;
using Klacks.Common.Api.Mcp.Endpoints;
using Klacks.Common.Api.Mcp.Tools;
using Klacks.Common.Api.Preferences;
using Klacks.Common.Api.Speech;
using Klacks.Common.Api.Speech.Cloud;
using Klacks.Common.Api.Speech.Correction;
using Klacks.Common.Demo.Api;
using Klacks.Common.Demo.Api.DemoMcp;
using Klacks.Common.Demo.Api.FakeLlm;
using Klacks.Common.Demo.Api.FakeStt;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

// Demo host of the library: the preferences and the speech area over the database klacks_common_demo (migrated at start), the
// supported UI languages from Demo:SupportedUiLanguages and the demo request header on every endpoint that writes (every kind but
// Read). Speech runs without any real service or key: Demo:Speech points the library at the fake speech service and the fake
// cleanup service of this host, and the demo's correction model stands in for a language model (Demo:Speech:CorrectionMode). The
// fake speech service also stands in for the voice (Demo:Speech:VoiceMode) and installs models like the real one
// (Demo:Speech:InstallMode installed|slow|refuse, Demo:Speech:InstallSeconds), so the library's installer has something to do; Demo:Speech:FakeCloudProvider names a stand-in cloud
// provider, and Demo:Speech:LocalSttAvailable=false runs the demo like an app without a local speech service. Stored LLM keys are
// protected with the demo's own Data Protection key ring (application name and purpose of DemoSettings). The LLM area is switched on
// with the tasks writing and speech-correction; Demo:Llm is bound into its options (e.g. ProviderSettingsLocked,
// AllowKeyOverPlainHttp), a fake OpenAI-compatible provider answers below /fake-llm/v1/, and every LLM client may only call this
// machine. Demo:Speech:CorrectionMode=llm lets the library's bridge correct with the model of the task speech-correction. The MCP
// area is on (Demo:Mcp is bound into its options) with two demo tools on an in-memory note list, demo_list_notes (read-only) and
// demo_delete_note (destructive), confirmed as an installation with one owner (Mcp.SingleOwner, the default ICurrentOwnerId); its owner routes are pinned to the scheme DemoOwner, which signs in EVERY request (demo only, never
// in an app). The demo runs on 127.0.0.1 without a proxy, so it needs no UseForwardedHeaders. Demo:Hosting is bound into the hosting
// options; the server profile (ASPNETCORE_ENVIRONMENT=Server, appsettings.Server.json) switches the server mode on, persists the key
// ring to Hosting.KeyRingPath and protects it with Demo:KeyRingCertificate or, on Windows without one, DPAPI (off Windows without a
// certificate the start check refuses the start). The DemoOwner scheme signs in every request in that profile too: never expose it; the
// demo refuses the server mode unless the public origin lies below example.org or example.com (DemoOwnerGuard).
var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString(DemoSettings.ConnectionStringName)
    ?? throw new InvalidOperationException($"Connection string '{DemoSettings.ConnectionStringName}' is missing.");
var supportedLanguages = (builder.Configuration[DemoSettings.SupportedUiLanguagesKey] ?? string.Empty)
    .Split(DemoSettings.LanguageSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

var hosting = builder.Configuration.GetSection(DemoSettings.HostingSectionKey).Get<KcHostingOptions>() ?? new KcHostingOptions();
DemoOwnerGuard.EnsureSafe(hosting);
var dataProtection = builder.Services.AddDataProtection().SetApplicationName(DemoSettings.DataProtectionApplicationName);
if (hosting.IsServer && !string.IsNullOrWhiteSpace(hosting.KeyRingPath))
{
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(hosting.KeyRingPath));
    var certificatePath = builder.Configuration[DemoSettings.KeyRingCertificateKey];
    if (!string.IsNullOrWhiteSpace(certificatePath))
    {
        dataProtection.ProtectKeysWithCertificate(X509CertificateLoader.LoadPkcs12FromFile(
            certificatePath, builder.Configuration[DemoSettings.KeyRingCertificatePasswordKey]));
    }
    else if (OperatingSystem.IsWindows())
    {
        dataProtection.ProtectKeysWithDpapi();
    }
}


builder.Services.AddDbContext<DemoDbContext>(options => DemoDatabase.Configure(options, connectionString));
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
if (!string.Equals(builder.Configuration[DemoSettings.CorrectionModeKey], DemoCorrectionMode.Llm, StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddScoped<ISpeechCorrectionModelResolver, DemoCorrectionModelResolver>();
}

builder.Services.AddSingleton<ILlmHttpClientCustomizer, DemoLlmHttpClientCustomizer>();
builder.Services.AddSingleton<FakeSttModels>();
builder.Services.AddHttpClient(DemoCloudSpeechProviders.HttpClientName);
builder.Services.AddScoped<ICloudSpeechProviderSource, DemoCloudSpeechProviders>();
builder.Services.AddSingleton<DemoNotes>();
builder.Services.AddKlacksCommonMcpTool<DemoListNotesTool>();
builder.Services.AddKlacksCommonMcpTool<DemoDeleteNoteTool>();
builder.Services.AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, DemoOwnerAuthenticationHandler>(DemoOwnerAuthenticationHandler.SchemeName, configureOptions: null);
builder.Services.AddAuthorization();
builder.Services.AddKlacksCommon<DemoDbContext>(options =>
{
    if (supportedLanguages.Length > 0)
    {
        options.SupportedUiLanguages = supportedLanguages;
    }

    builder.Configuration.GetSection(DemoSettings.SpeechSectionKey).Bind(options.Speech);
    builder.Configuration.GetSection(DemoSettings.LlmSectionKey).Bind(options.Llm);
    options.Llm.Enabled = true;
    options.Llm.Tasks = DemoLlmTasks.All;
    options.Llm.SecretPurpose = DemoSettings.SecretPurpose;
    options.Speech.BuiltInGlossary = DemoSpeechBuiltIns.All;
    builder.Configuration.GetSection(DemoSettings.HostingSectionKey).Bind(options.Hosting);
    builder.Configuration.GetSection(DemoSettings.McpSectionKey).Bind(options.Mcp);
    options.Mcp.Enabled = true;
    options.Mcp.TokenPrefix = DemoSettings.McpTokenPrefix;
    options.Mcp.ServerName = DemoSettings.McpServerName;
    options.Mcp.SingleOwner = true;
});
builder.Services.AddProblemDetails();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DemoDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<LlmProviderPresetSeeder>().SeedAsync(CancellationToken.None);
}

app.UseAuthentication();
app.UseAuthorization();

void RequireDemoHeaderOnWrites(IEndpointConventionBuilder endpoint, KcEndpointKind kind)
{
    if (kind != KcEndpointKind.Read)
    {
        endpoint.AddEndpointFilter<IEndpointConventionBuilder, DemoRequestHeaderFilter>();
    }
}

app.MapKlacksCommonPreferences(RequireDemoHeaderOnWrites);
app.MapKlacksCommonSpeech(RequireDemoHeaderOnWrites);
app.MapKlacksCommonLlm(RequireDemoHeaderOnWrites);
app.MapKlacksCommonMcp(DemoOwnerAuthenticationHandler.SchemeName, RequireDemoHeaderOnWrites);
app.MapFakeLlm();
app.MapFakeStt();
app.MapFakeCleanup();

await app.RunAsync();
