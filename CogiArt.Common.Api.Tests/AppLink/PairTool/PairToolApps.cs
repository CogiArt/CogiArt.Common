// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Tests.AppLink.SignIn;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.Tests.AppLink.PairTool;

/// <summary>
/// The house and the app of <see cref="PairingRunTests"/> over one test database, each with a key ring of its own. As commands they run
/// in processes of their own (<see cref="Program"/>) and get everything from the environment; the two behaviours say what goes wrong.
/// </summary>
internal static class PairToolApps
{
    internal const string DatabaseVariable = "KC_TEST_PAIR_DB";
    internal const string KeysVariable = "KC_TEST_PAIR_KEYS";
    internal const string AddressVariable = "KC_TEST_PAIR_HOUSE_ADDRESS";
    internal const string HouseVariable = "KC_TEST_PAIR_HOUSE";
    internal const string AppVariable = "KC_TEST_PAIR_APP";
    internal const string AppName = "Example App";
    internal const string ReturnOrigin = "http://127.0.0.1:5100";
    internal const string FailsFirst = "fails-first";
    internal const string FailsAfter = "fails-after";
    internal const string HangsAfter = "hangs-after";
    internal const string ShowsTheCode = "shows-the-code";
    internal const string NamesNoOffer = "names-no-offer";
    internal const string TakesNothingBack = "takes-nothing-back";
    internal const string Shown = "shown:";
    private const string HouseKeys = "house";
    private const string AppKeys = "app";

    internal static void AddHouse(IServiceCollection services, string database, string keys, string address)
    {
        services.AddDbContext<AppLinkSourceTestDbContext>(options => options.UseNpgsql(database).UseSnakeCaseNamingConvention());
        AddKeys(services, keys, HouseKeys);
        services.AddAppLinkTestSignIn();
        services.AddSingleton<IAppLinkEvents>(new FakeAppLinkEvents());
        services.AddSingleton<ISharedAiProviderReader>(new FakeSharedProviders());
        services.AddCogiArtCommon<AppLinkSourceTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.AppLink.SourceEnabled = true;
            AppLinkSourceHost.Valid(options.AppLink);
            options.AppLink.SourceAddress = address;
        });
    }

    internal static async Task<int> RunAsync(string[] args)
    {
        var database = TestDatabase.Require(Environment.GetEnvironmentVariable(DatabaseVariable) ?? string.Empty);
        var keys = Environment.GetEnvironmentVariable(KeysVariable)!;
        var services = new ServiceCollection().AddLogging().AddSingleton(TimeProvider.System);
        if (args[0] == KcPairingCommandLine.LinkSwitch)
        {
            AddApp(services, database, keys);
            await using var app = services.BuildServiceProvider();
            return await LinkAsync(app, args, Environment.GetEnvironmentVariable(AppVariable));
        }

        AddHouse(services, database, keys, Environment.GetEnvironmentVariable(AddressVariable)!);
        await using var house = services.BuildServiceProvider();
        return await HouseAsync(house, args, Environment.GetEnvironmentVariable(HouseVariable));
    }

    private static async Task<int> LinkAsync(IServiceProvider app, string[] args, string? behaviour)
    {
        if (behaviour == FailsFirst)
        {
            return KcPairingCommandLine.NotReadyExitCode;
        }

        if (behaviour == ShowsTheCode)
        {
            var line = await Console.In.ReadLineAsync();
            await Console.Out.WriteLineAsync(Shown + line);
            await Console.Error.WriteLineAsync(Shown + line);
            await Console.Error.WriteLineAsync(Shown + line!.Split('.')[^1]);
            return KcPairingCommandLine.FailedExitCode;
        }

        var exitCode = await KcPairingCommandLine.RunAsync(app, args, Console.In, Console.Out, Console.Error);
        if (behaviour == HangsAfter)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan);
        }

        return behaviour == FailsAfter ? KcPairingCommandLine.FailedExitCode : exitCode;
    }

    private static async Task<int> HouseAsync(IServiceProvider house, string[] args, string? behaviour)
    {
        if (behaviour == TakesNothingBack && args[0] == KcPairingCommandLine.WithdrawSwitch)
        {
            return KcPairingCommandLine.FailedExitCode;
        }

        await using var output = new StringWriter();
        var exitCode = await KcPairingCommandLine.RunAsync(house, args, Console.In, output, Console.Error);
        foreach (var line in output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)
            .Where(line => behaviour != NamesNoOffer || !line.StartsWith(AppLinkPairingCodeLine.OfferMark, StringComparison.Ordinal)))
        {
            await Console.Out.WriteLineAsync(line);
        }

        return behaviour == FailsAfter && args[0] == KcPairingCommandLine.OfferSwitch ? KcPairingCommandLine.FailedExitCode : exitCode;
    }

    private static void AddApp(IServiceCollection services, string database, string keys)
    {
        services.AddDbContext<SignInOnlyTestDbContext>(options => options.UseNpgsql(database).UseSnakeCaseNamingConvention());
        AddKeys(services, keys, AppKeys);
        services.AddSingleton<ISignInAppSessions>(new FakeAppSessions());
        services.AddSingleton<IAppSessionRestriction>(new FakeAppSessions());
        services.AddCogiArtCommon<SignInOnlyTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.AppLink.SignInOnlyEnabled = true;
            options.AppLink.SecretPurpose = "tests.app-link.v1";
            options.AppLink.AppName = AppName;
            options.AppLink.ReturnOrigin = ReturnOrigin;
        });
    }

    private static void AddKeys(IServiceCollection services, string keys, string name) =>
        services.AddDataProtection().SetApplicationName(name).PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(keys, name)));
}
