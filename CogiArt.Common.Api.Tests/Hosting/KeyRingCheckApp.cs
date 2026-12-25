// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The app of <see cref="KcKeyRingCheckCommandLineTests"/>: its settings come from the arguments, and its setup is a noisy one, with a
/// console logger at the lowest level, a line of its own on the console and automatic key generation switched on.
/// </summary>
internal static class KeyRingCheckApp
{
    internal const string ModeKey = "App:Mode";
    internal const string KeyRingKey = "App:KeyRing";
    internal const string CertificateKey = "App:Certificate";
    internal const string DatabaseKey = "App:Database";
    internal const string OwnProblemKey = "App:OwnProblem";
    internal const string BrokenSetupKey = "App:BrokenSetup";
    internal const string LlmPurposeKey = "App:LlmPurpose";
    internal const string AuthPurposeKey = "App:AuthPurpose";
    internal const string SignInAtHouseKey = "App:SignInAtHouse";
    internal const string AppLinkPurposeKey = "App:AppLinkPurpose";
    internal const string ApplicationName = "KeyRingCheckApp";

    internal static void Configure(WebApplicationBuilder builder, KcKeyRingCheckSetup check)
    {
        Console.WriteLine("a line of the app's setup");
        builder.Logging.AddSimpleConsole().SetMinimumLevel(LogLevel.Trace);
        var settings = builder.Configuration;
        check.Hosting.Mode = settings.GetValue<KcHostingMode>(ModeKey);
        check.Hosting.KeyRingPath = settings[KeyRingKey];
        check.ConnectionString = settings[DatabaseKey];
        check.Common.Llm.SecretPurpose = settings[LlmPurposeKey] ?? string.Empty;
        check.Common.Auth.SecretPurpose = settings[AuthPurposeKey] ?? string.Empty;
        check.Common.Auth.SignInAtHouse = settings.GetValue<bool>(SignInAtHouseKey);
        check.Common.AppLink.SecretPurpose = settings[AppLinkPurposeKey] ?? string.Empty;
        check.FindOwnProblems = _ => settings.GetValue<bool>(OwnProblemKey) ? ["a problem of the app"] : [];
        if (settings.GetValue<bool>(BrokenSetupKey))
        {
            throw new InvalidOperationException("the setup failed");
        }

        if (check.Hosting.IsServer)
        {
            AddKeyRing(builder.Services, settings[KeyRingKey]!, settings[CertificateKey]!);
        }
    }

    internal static void AddKeyRing(IServiceCollection services, string folder, string certificate, string name = ApplicationName)
    {
        var loaded = TestKeyRingCertificate.Load(certificate);
        services.AddDataProtection(options => options.ApplicationDiscriminator = name)
            .AddKeyManagementOptions(options => options.AutoGenerateKeys = true)
            .PersistKeysToFileSystem(new DirectoryInfo(folder))
            .ProtectKeysWithCertificate(loaded)
            .UnprotectKeysWithAnyCertificate(loaded);
    }
}
