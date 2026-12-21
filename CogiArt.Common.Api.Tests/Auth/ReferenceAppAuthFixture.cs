// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement.Internal;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The auth data the reference app (Auditus) produced once with its own code (<c>ReferenceAppFixtures/</c>): a TOTP secret protected
/// with a throwaway test key ring, the codes of five steps around a fixed moment, ten recovery codes with their stored rows and one
/// password hash. <see cref="OpenKeyRing"/> copies the test key ring into a temporary folder (so a test never changes the committed one)
/// and builds a Data Protection provider over it with automatic key generation off and the default key chosen at <see cref="InstantUtc"/>
/// instead of the wall clock.
/// </summary>
/// <param name="ApplicationName">The reference app's Data Protection application name</param>
/// <param name="Purpose">The reference app's purpose of the stored secret</param>
/// <param name="Base32Secret">The secret in Base32</param>
/// <param name="ProtectedTotpSecret">The secret as the reference app stored it</param>
/// <param name="InstantUtc">The moment the codes belong to</param>
/// <param name="Step">The TOTP step of that moment</param>
/// <param name="CodesByStep">The reference app's code per step (two steps before to two after)</param>
/// <param name="RecoveryCodesPlain">The recovery codes in their display form</param>
/// <param name="RecoveryCodeRows">The stored recovery code rows</param>
/// <param name="Password">The owner password</param>
/// <param name="PasswordHash">Its stored hash</param>
public sealed record ReferenceAppAuthFixture(
    string ApplicationName,
    string Purpose,
    string Base32Secret,
    string ProtectedTotpSecret,
    DateTime InstantUtc,
    long Step,
    Dictionary<string, string> CodesByStep,
    List<string> RecoveryCodesPlain,
    List<ReferenceAppRecoveryCodeRow> RecoveryCodeRows,
    string Password,
    string PasswordHash)
{
    private const string FixtureFolder = "Auth/ReferenceAppFixtures";
    private const string FixtureFile = "reference-app-auth-fixture.json";
    private const string KeyRingFolder = "test-only-key-ring";
    private const string KeyFilePattern = "*.xml";

    private static readonly string FixturePath = Path.Combine(TestContext.CurrentContext.TestDirectory, FixtureFolder);

    public static ReferenceAppAuthFixture Load() =>
        JsonSerializer.Deserialize<ReferenceAppAuthFixture>(
            File.ReadAllText(Path.Combine(FixturePath, FixtureFile)), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    public string CodeAt(long step) => CodesByStep[step.ToString(System.Globalization.CultureInfo.InvariantCulture)];

    /// <param name="folder">An empty temporary folder that receives the copy of the test key ring</param>
    /// <param name="applicationName">The application name the provider is set up with</param>
    /// <param name="editKey">Changes the key XML before it is written to the copy</param>
    public static ServiceProvider OpenKeyRing(string folder, string applicationName, Func<string, string>? editKey = null)
    {
        Directory.CreateDirectory(folder);
        foreach (var key in Directory.GetFiles(Path.Combine(FixturePath, KeyRingFolder), KeyFilePattern))
        {
            var xml = File.ReadAllText(key);
            File.WriteAllText(Path.Combine(folder, Path.GetFileName(key)), editKey is null ? xml : editKey(xml));
        }

        var services = new ServiceCollection();
        services.AddDataProtection()
            .SetApplicationName(applicationName)
            .PersistKeysToFileSystem(new DirectoryInfo(folder))
            .DisableAutomaticKeyGeneration();
        PinDefaultKeyResolution(services, Load().InstantUtc);
        return services.BuildServiceProvider();
    }

    private static void PinDefaultKeyResolution(ServiceCollection services, DateTime instantUtc)
    {
        var frameworkResolver = services.Single(descriptor => descriptor.ServiceType == typeof(IDefaultKeyResolver));
        services.Remove(frameworkResolver);
        services.AddSingleton<IDefaultKeyResolver>(provider => new FixedInstantKeyResolver(
            (IDefaultKeyResolver)ActivatorUtilities.CreateInstance(provider, frameworkResolver.ImplementationType!),
            new DateTimeOffset(instantUtc, TimeSpan.Zero)));
    }
}
