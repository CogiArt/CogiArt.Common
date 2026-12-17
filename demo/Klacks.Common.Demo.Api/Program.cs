// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using Klacks.Common.Api.Core;
using Klacks.Common.Api.Preferences;
using Klacks.Common.Api.Speech;
using Klacks.Common.Api.Speech.Cloud;
using Klacks.Common.Api.Speech.Correction;
using Klacks.Common.Demo.Api;
using Klacks.Common.Demo.Api.FakeStt;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

// Demo host of the library: the preferences and the speech area over the database klacks_common_demo (migrated at start), the
// supported UI languages from Demo:SupportedUiLanguages and the demo request header on every endpoint that writes (every kind but
// Read). Speech runs without any real service or key: Demo:Speech points the library at the fake speech service and the fake
// cleanup service of this host, and the demo's correction model stands in for a language model (Demo:Speech:CorrectionMode). The
// fake speech service also stands in for the voice (Demo:Speech:VoiceMode); Demo:Speech:FakeCloudProvider names a stand-in cloud
// provider, and Demo:Speech:LocalSttAvailable=false runs the demo like an app without a local speech service. Stored LLM keys are
// protected with the demo's own Data Protection key ring (application name and purpose of DemoSettings).
var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString(DemoSettings.ConnectionStringName)
    ?? throw new InvalidOperationException($"Connection string '{DemoSettings.ConnectionStringName}' is missing.");
var supportedLanguages = (builder.Configuration[DemoSettings.SupportedUiLanguagesKey] ?? string.Empty)
    .Split(DemoSettings.LanguageSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddDataProtection().SetApplicationName(DemoSettings.DataProtectionApplicationName);
builder.Services.AddDbContext<DemoDbContext>(options => DemoDatabase.Configure(options, connectionString));
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddScoped<ISpeechCorrectionModelResolver, DemoCorrectionModelResolver>();
builder.Services.AddHttpClient(DemoCloudSpeechProviders.HttpClientName);
builder.Services.AddScoped<ICloudSpeechProviderSource, DemoCloudSpeechProviders>();
builder.Services.AddKlacksCommon<DemoDbContext>(options =>
{
    if (supportedLanguages.Length > 0)
    {
        options.SupportedUiLanguages = supportedLanguages;
    }

    builder.Configuration.GetSection(DemoSettings.SpeechSectionKey).Bind(options.Speech);
    options.Llm.SecretPurpose = DemoSettings.SecretPurpose;
    options.Speech.BuiltInGlossary = DemoSpeechBuiltIns.All;
});
builder.Services.AddProblemDetails();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DemoDbContext>().Database.MigrateAsync();
}

void RequireDemoHeaderOnWrites(IEndpointConventionBuilder endpoint, KcEndpointKind kind)
{
    if (kind != KcEndpointKind.Read)
    {
        endpoint.AddEndpointFilter<IEndpointConventionBuilder, DemoRequestHeaderFilter>();
    }
}

app.MapKlacksCommonPreferences(RequireDemoHeaderOnWrites);
app.MapKlacksCommonSpeech(RequireDemoHeaderOnWrites);
app.MapFakeStt();
app.MapFakeCleanup();

await app.RunAsync();
