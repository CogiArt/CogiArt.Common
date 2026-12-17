// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Common.Api.Preferences;
using Klacks.Common.Demo.Api;
using Microsoft.EntityFrameworkCore;

// Demo host of the library: the preferences area over the database klacks_common_demo (migrated at start), the supported UI
// languages from Demo:SupportedUiLanguages and the demo request header on every endpoint that writes (every kind but Read).
var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString(DemoSettings.ConnectionStringName)
    ?? throw new InvalidOperationException($"Connection string '{DemoSettings.ConnectionStringName}' is missing.");
var supportedLanguages = (builder.Configuration[DemoSettings.SupportedUiLanguagesKey] ?? string.Empty)
    .Split(DemoSettings.LanguageSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddDbContext<DemoDbContext>(options => DemoDatabase.Configure(options, connectionString));
builder.Services.AddKlacksCommon<DemoDbContext>(options =>
{
    if (supportedLanguages.Length > 0)
    {
        options.SupportedUiLanguages = supportedLanguages;
    }
});
builder.Services.AddProblemDetails();

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DemoDbContext>().Database.MigrateAsync();
}

app.MapKlacksCommonPreferences((endpoint, kind) =>
{
    if (kind != KcEndpointKind.Read)
    {
        endpoint.AddEndpointFilter<IEndpointConventionBuilder, DemoRequestHeaderFilter>();
    }
});

await app.RunAsync();