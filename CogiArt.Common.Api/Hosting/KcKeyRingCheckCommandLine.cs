// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The command <c>--check-key-ring</c> of an app's new release, before it takes over a server: can this program work with the key ring
/// and the database that are there? It prints exactly one word. <c>yes</c> (exit 0): the key ring fits the rules of the server mode and
/// of the app, holds keys this program can read, and the secrets stored in the database open (<see cref="KcStoredSecretCheck"/>).
/// <c>no</c> (1): a rule is broken, a key cannot be read, the secrets of a purpose do not open or the app's setup failed.
/// Without any key the database decides (<see cref="KcProtectedDataCheck"/>): <c>empty</c> (2), it holds nothing protected;
/// <c>lost</c> (3), it holds something whose keys are gone; <c>unknown</c> (4), it could not be asked (also when the ring is readable). Outside the server mode the
/// answer is <c>yes</c>. It builds a host of its own that is never started: no port, no migration, no hosted service, no key, no folder.
/// Logging is off and what the app's setup writes to the console is dropped.
/// </summary>
public static class KcKeyRingCheckCommandLine
{
    public const string CheckSwitch = "--check-key-ring";
    public const string Yes = "yes";
    public const string No = "no";
    public const string Empty = "empty";
    public const string Lost = "lost";
    public const string Unknown = "unknown";
    public const int YesExitCode = 0;
    public const int NoExitCode = 1;
    public const int EmptyExitCode = 2;
    public const int LostExitCode = 3;
    public const int UnknownExitCode = 4;

    private const string KeyFilePattern = "key-*.xml";

    /// <summary>True only when the first argument is exactly <see cref="CheckSwitch"/>.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsRequested(string[] args) => args is [CheckSwitch, ..];

    /// <param name="args">The command line arguments; those after the switch are configuration, as for a start</param>
    /// <param name="setup">Adds the app's configuration sources and Data Protection to the builder and fills the
    /// <see cref="KcKeyRingCheckSetup"/>. It must not write anything itself</param>
    /// <param name="output">Receives the one line</param>
    /// <returns>The exit code of the word</returns>
    public static async Task<int> RunAsync(string[] args, Action<WebApplicationBuilder, KcKeyRingCheckSetup> setup, TextWriter output)
    {
        var console = Console.Out;
        Console.SetOut(TextWriter.Null);
        string answer;
        try
        {
            answer = await AnswerAsync(args.Skip(1).ToArray(), setup);
        }
        catch (Exception)
        {
            answer = No;
        }
        finally
        {
            Console.SetOut(console);
        }

        await output.WriteLineAsync(answer);
        return answer switch
        {
            Yes => YesExitCode,
            Empty => EmptyExitCode,
            Lost => LostExitCode,
            Unknown => UnknownExitCode,
            _ => NoExitCode,
        };
    }

    private static async Task<string> AnswerAsync(string[] configuration, Action<WebApplicationBuilder, KcKeyRingCheckSetup> setup)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = configuration });
        var check = new KcKeyRingCheckSetup();
        setup(builder, check);
        if (!check.Hosting.IsServer)
        {
            return Yes;
        }

        builder.Logging.ClearProviders();
        builder.Services.PostConfigure<KeyManagementOptions>(keys => keys.AutoGenerateKeys = false);
        await using var app = builder.Build();
        var ring = KeyRingAnswer(app.Services, check);
        if (ring == Yes)
        {
            return await KcStoredSecretCheck.OpensAsync(app.Services, check.Common, check.ConnectionString) switch
            {
                true => Yes,
                false => No,
                null => Unknown,
            };
        }

        return ring ?? await KcProtectedDataCheck.FindAsync(check.ConnectionString) switch
        {
            KcProtectedData.None => Empty,
            KcProtectedData.Present => Lost,
            _ => Unknown,
        };
    }

    /// <summary>The answer of the key ring alone; null when it is fit for use but holds no key.</summary>
    private static string? KeyRingAnswer(IServiceProvider services, KcKeyRingCheckSetup check)
    {
        var keys = services.GetRequiredService<IOptions<KeyManagementOptions>>().Value;
        if (KcKeyRingCheck.FindProblems(check.Hosting, keys, OperatingSystem.IsWindows()).Count > 0
            || check.FindOwnProblems?.Invoke(services).Count > 0)
        {
            return No;
        }

        var now = (services.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow();
        if (HoldsKeys(check.Hosting.KeyRingPath!))
        {
            return KcKeyRingCheck.RoundTripProblems(services, now).Count == 0 ? Yes : No;
        }

        return KcKeyRingCheck.ReadStoredKeys(services, now).Problems.Count == 0 ? null : No;
    }

    /// <summary>
    /// Whether the folder has a key file. Only a folder that is certainly missing counts as one without keys: a path that may not be
    /// looked at or is not a folder throws, because <see cref="Directory.Exists"/> would call both "missing".
    /// </summary>
    private static bool HoldsKeys(string folder)
    {
        try
        {
            _ = File.GetAttributes(folder);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }

        return Directory.EnumerateFiles(folder, KeyFilePattern).Any();
    }
}
