// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using System.Security.Cryptography.X509Certificates;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Endpoints;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Devices.Auth;
using CogiArt.Common.Api.Devices.Endpoints;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Endpoints;
using CogiArt.Common.Api.Preferences;
using CogiArt.Common.Api.Speech;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Demo.Api;
using CogiArt.Common.Demo.Api.DemoMcp;
using CogiArt.Common.Demo.Api.DemoMcpClient;
using CogiArt.Common.Demo.Api.DemoSignIn;
using CogiArt.Common.Demo.Api.FakeLlm;
using CogiArt.Common.Demo.Api.FakeStt;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

// With Demo:SignIn:Role=Source|Linked this host shows only the shared sign-in instead (DemoSignInHost,
// scripts/demo-sign-in-check.ps1).
// Demo host of the library: the preferences and the speech area over the database cogiart_common_demo (migrated at start), the
// supported UI languages from Demo:SupportedUiLanguages and the demo request header on every endpoint that writes (every kind but
// Read). Speech runs without any real service or key: Demo:Speech points the library at the fake speech service and the fake
// cleanup service of this host, and the demo's correction model stands in for a language model (Demo:Speech:CorrectionMode). The
// fake speech service also stands in for the voice (Demo:Speech:VoiceMode) and installs models like the real one
// (Demo:Speech:InstallMode installed|slow|refuse, Demo:Speech:InstallSeconds), so the library's installer has something to do; Demo:Speech:FakeCloudProvider names a stand-in cloud
// provider, and Demo:Speech:LocalSttAvailable=false runs the demo like an app without a local speech service. Stored LLM keys are
// protected with the demo's own Data Protection key ring (application name and purpose of DemoSettings). The LLM area is switched on
// with the tasks writing and speech-correction; Demo:Llm is bound into its options (e.g. ProviderSettingsLocked,
// AllowKeyOverPlainHttp), a fake OpenAI-compatible provider answers below /fake-llm/v1/, and every LLM client may only call this
// machine. Demo:Speech:CorrectionMode=llm lets the library's bridge correct with the model of the task speech-correction. With
// Demo:Speech:PostProcessing=Merged the demo declares the task speech-postprocess in place of speech-correction and post-processes in
// one merged call (the demo's smoothing model, or with CorrectionMode=llm the model chosen for that task). The MCP
// area is on (Demo:Mcp is bound into its options) with two demo tools on an in-memory note list, demo_list_notes (read-only) and
// demo_delete_note (destructive). The Devices area is on (Demo:Devices is bound into its options; prefix demo_dev_, scope demo, link scheme
// kc-demo): the owner pairs a client from the settings, and GET api/demo/device/ping answers the calling device. The McpClient area is
// on: a second host in this process plays another app's MCP server on Demo:McpClient:PeerUrl (default 127.0.0.1:5182, token
// Demo:McpClient:PeerToken; off without a token) with peer_list_items (read-only) and peer_create_draft (writes), and
// api/demo/mcp-client/{catalog,call,confirm} stand in for an app's chat route over IKcMcpClientService. The Auth area is on (Demo:Auth is bound into its options): the owner sets up and signs in with the
// library's session routes, every owner route of preferences, speech and LLM is pinned to its cookie scheme (RequireScheme; the demo
// header stays an extra on writes), the MCP token routes are pinned to its cookie scheme (a token needs a fresh sign-in), and the database is
// migrated before the host starts, so the setup code step at start finds its tables. Run with --reset-owner [--confirm] or
// --setup-link instead of starting (KcOwnerCommandLine), or with --app-token issue|renew|deny|status partner (KcAppTokenCommandLine), or with --app-connection pair partner <address> | tools|due|renew|status partner (KcAppConnectionCommandLine). The demo runs on 127.0.0.1 without a proxy, so it needs no
// UseForwardedHeaders. Demo:Hosting is bound into the hosting options; the server profile (ASPNETCORE_ENVIRONMENT=Server,
// appsettings.Server.json) switches the server mode on with its own database, persists the key ring to Hosting.KeyRingPath and
// protects it with Demo:KeyRingCertificate or, on Windows without one, DPAPI (off Windows without a certificate the start check
// refuses the start), and it starts only with a public origin below example.org or example.com (DemoServerGuard: its fake services answer
// without a sign-in); there the first setup needs the setup code (Demo:Auth:SetupCodeFile) and an authenticator.
var builder = WebApplication.CreateBuilder(args);

var signInRole = builder.Configuration.GetValue<DemoSignInRole>(DemoSignInSettings.RoleKey);
if (signInRole != DemoSignInRole.None)
{
    return await DemoSignInHost.RunAsync(builder, signInRole, args);
}

var connectionString = builder.Configuration.GetConnectionString(DemoSettings.ConnectionStringName)
    ?? throw new InvalidOperationException($"Connection string '{DemoSettings.ConnectionStringName}' is missing.");
var supportedLanguages = (builder.Configuration[DemoSettings.SupportedUiLanguagesKey] ?? string.Empty)
    .Split(DemoSettings.LanguageSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

var hosting = builder.Configuration.GetSection(DemoSettings.HostingSectionKey).Get<KcHostingOptions>() ?? new KcHostingOptions();
DemoServerGuard.EnsureSafe(hosting);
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
    builder.Services.AddScoped<ISpeechPostProcessModelResolver, DemoPostProcessModelResolver>();
}

builder.Services.AddSingleton<ILlmHttpClientCustomizer, DemoLlmHttpClientCustomizer>();
builder.Services.AddSingleton<FakeSttModels>();
builder.Services.AddHttpClient(DemoCloudSpeechProviders.HttpClientName)
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false });
builder.Services.AddScoped<ICloudSpeechProviderSource, DemoCloudSpeechProviders>();
builder.Services.AddSingleton<DemoNotes>();
builder.Services.AddHostedService<DemoPeerServer>();
builder.Services.AddCogiArtCommonMcpTool<DemoListNotesTool>();
builder.Services.AddCogiArtCommonMcpTool<DemoDeleteNoteTool>();
builder.Services.AddAuthorization();
builder.Services.AddCogiArtCommon<DemoDbContext>(options =>
{
    if (supportedLanguages.Length > 0)
    {
        options.SupportedUiLanguages = supportedLanguages;
    }

    builder.Configuration.GetSection(DemoSettings.SpeechSectionKey).Bind(options.Speech);
    builder.Configuration.GetSection(DemoSettings.LlmSectionKey).Bind(options.Llm);
    options.Llm.Enabled = true;
    options.Llm.CountDailyUsage = true;
    options.Llm.Tasks = DemoLlmTasks.For(options.Speech.PostProcessing);
    options.Llm.SecretPurpose = DemoSettings.SecretPurpose;
    options.Speech.BuiltInGlossary = DemoSpeechBuiltIns.All;
    builder.Configuration.GetSection(DemoSettings.HostingSectionKey).Bind(options.Hosting);
    builder.Configuration.GetSection(DemoSettings.OutboundAddressGuardSectionKey).Bind(options.OutboundAddressGuard);
    builder.Configuration.GetSection(DemoSettings.McpSectionKey).Bind(options.Mcp);
    options.Mcp.Enabled = true;
    options.Mcp.TokenPrefix = DemoSettings.McpTokenPrefix;
    options.Mcp.ServerName = DemoSettings.McpServerName;
    builder.Configuration.GetSection(DemoSettings.AuthSectionKey).Bind(options.Auth);
    options.Auth.Enabled = true;
    options.Auth.SecretPurpose = DemoSettings.AuthSecretPurpose;
    options.Auth.TotpIssuer = DemoSettings.TotpIssuer;
    builder.Configuration.GetSection(DemoSettings.DevicesSectionKey).Bind(options.Devices);
    options.Devices.Enabled = true;
    options.Devices.TokenPrefix = DemoSettings.DeviceTokenPrefix;
    options.Devices.Scopes = [DemoSettings.DeviceScope];
    options.Devices.DefaultScope = DemoSettings.DeviceScope;
    options.Devices.LinkScheme = DemoSettings.DeviceLinkScheme;
    options.McpClient.Enabled = true;
    options.McpClient.SecretPurpose = DemoPeerSettings.SecretPurpose;
    if (!options.Hosting.IsServer)
    {
        // In the server mode partners also need Mcp.ServerAccess = ThisMachine or Closed and McpClient.HttpsHostsOnThisMachine = true.
        options.Mcp.AppPartners = [new KcMcpAppPartner("partner", "Partner app", options.Mcp.DefaultScope)];
        options.McpClient.AppPartners =
            [new KcMcpClientAppPartner("partner", "Partner app", DemoPeerSettings.ServerName, [DemoPeerSettings.ListToolName])];
    }
});
builder.Services.AddProblemDetails();

var app = builder.Build();
if (KcOwnerCommandLine.IsRequested(args))
{
    return await KcOwnerCommandLine.RunAsync(app.Services, args, Console.Out, Console.Error);
}

if (KcAppTokenCommandLine.IsRequested(args))
{
    return await KcAppTokenCommandLine.RunAsync(app.Services, args, Console.Out, Console.Error);
}

if (KcAppConnectionCommandLine.IsRequested(args))
{
    return await KcAppConnectionCommandLine.RunAsync(app.Services, args, Console.In, Console.Out, Console.Error);
}

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<DemoDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<LlmProviderPresetSeeder>().SeedAsync(CancellationToken.None);
}

app.UseAuthentication();
app.UseAuthorization();

void RequireOwnerAndDemoHeader(IEndpointConventionBuilder endpoint, KcEndpointKind kind)
{
    endpoint.RequireScheme(KcAuthOptions.DefaultSchemeName);
    RequireDemoHeaderOnWrites(endpoint, kind);
}

void RequireDemoHeaderOnWrites(IEndpointConventionBuilder endpoint, KcEndpointKind kind)
{
    if (kind != KcEndpointKind.Read)
    {
        endpoint.AddEndpointFilter<IEndpointConventionBuilder, DemoRequestHeaderFilter>();
    }
}

app.MapCogiArtCommonPreferences(RequireOwnerAndDemoHeader);
app.MapCogiArtCommonSpeech(RequireOwnerAndDemoHeader);
app.MapCogiArtCommonLlm(RequireOwnerAndDemoHeader);
app.MapCogiArtCommonAuth((endpoint, kind) =>
{
    if (kind is KcAuthEndpointKind.AnonymousWrite or KcAuthEndpointKind.OwnerWrite)
    {
        endpoint.AddEndpointFilter<IEndpointConventionBuilder, DemoRequestHeaderFilter>();
    }
});
app.MapCogiArtCommonMcp(KcAuthOptions.DefaultSchemeName, RequireDemoHeaderOnWrites);
app.MapCogiArtCommonDevices((endpoint, kind) =>
{
    if (kind == KcAuthEndpointKind.OwnerWrite)
    {
        endpoint.AddEndpointFilter<IEndpointConventionBuilder, DemoRequestHeaderFilter>();
    }
});
app.MapCogiArtCommonMcpClient((endpoint, kind) =>
{
    if (kind == KcAuthEndpointKind.OwnerWrite)
    {
        endpoint.AddEndpointFilter<IEndpointConventionBuilder, DemoRequestHeaderFilter>();
    }
});
app.MapDemoMcpClient();
app.MapGet(DemoSettings.DevicePingRoute, (HttpContext http) => Results.Ok(KcDeviceCallerReader.Read(http.User)))
    .RequireDevice(DemoSettings.DeviceScope);
app.MapFakeLlm();
app.MapFakeStt();
app.MapFakeCleanup();

await app.RunAsync();
return 0;
