// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient.Service;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.McpClient;

/// <summary>
/// The commands with which a setup connects this app to another app on the same machine, the receiving end of
/// <see cref="KcAppTokenCommandLine"/>. The app checks <see cref="IsRequested"/> right after <c>builder.Build()</c> and returns
/// <see cref="RunAsync(IServiceProvider, string[], TextReader, TextWriter)"/> as its exit code instead of starting the host.
/// <c>--app-connection pair &lt;app&gt; &lt;address&gt;</c> reads the secret from the standard input, stores the connection and sets the
/// tools of the fixed list to "ask"; <c>tools &lt;app&gt;</c> does the tools alone, for when the other app did not run yet. Only partners of
/// <see cref="KcMcpClientOptions.AppPartners"/> are known. A secret is never an argument and never part of a message.
/// </summary>
public static class KcAppConnectionCommandLine
{
    public const string Switch = "--app-connection";
    public const string PairVerb = "pair";
    public const string ToolsVerb = "tools";

    public const int SucceededExitCode = 0;
    public const int FailedExitCode = 1;
    public const int UsageExitCode = 2;
    public const int OwnersOwnExitCode = 3;
    public const int NotReadyExitCode = 4;
    public const int NoSecretExitCode = 5;

    private const int VerbIndex = 1;
    private const int AppIndex = 2;
    private const int AddressIndex = 3;
    private const int PairArgumentCount = 4;
    private const int ToolsArgumentCount = 3;
    private const string Usage = "Usage: <the other app's token command> | --app-connection pair <app> <address> | --app-connection tools <app>";

    /// <summary>True only when the first argument is exactly the switch.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsRequested(string[] args) => args.Length > 0 && string.Equals(args[0], Switch, StringComparison.Ordinal);

    /// <param name="services">The app's built services (the McpClient area on)</param>
    /// <param name="args">The command line arguments, the switch first</param>
    /// <param name="input">The standard input; read only for <c>pair</c>, and only when it is not a terminal</param>
    /// <param name="error">The error console; receives every message</param>
    /// <returns>The exit code of the process</returns>
    public static Task<int> RunAsync(IServiceProvider services, string[] args, TextReader input, TextWriter error) =>
        RunAsync(services, args, input, error, Console.IsInputRedirected);

    internal static async Task<int> RunAsync(IServiceProvider services, string[] args, TextReader input, TextWriter error, bool inputIsRedirected)
    {
        var verb = args.Length > VerbIndex ? args[VerbIndex] : null;
        if (!(verb == PairVerb && args.Length == PairArgumentCount) && !(verb == ToolsVerb && args.Length == ToolsArgumentCount))
        {
            await error.WriteLineAsync(Usage);
            return UsageExitCode;
        }

        if (!services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.McpClient.Enabled)
        {
            await error.WriteLineAsync("The McpClient area of this app is off; nothing was changed.");
            return FailedExitCode;
        }

        var app = args[AppIndex];
        await using var scope = services.CreateAsyncScope();
        try
        {
            var setup = scope.ServiceProvider.GetRequiredService<McpClientSetupService>();
            if (!setup.Knows(app))
            {
                return await WriteAsync(new McpClientSetupResult(McpClientSetupOutcome.UnknownApp), app, error);
            }

            if (verb == ToolsVerb)
            {
                return await WriteAsync(await setup.AcceptToolsAsync(app, CancellationToken.None), app, error);
            }

            if (!inputIsRedirected || await McpAppTokenLine.ReadAsync(input, CancellationToken.None) is not { } secret)
            {
                await error.WriteLineAsync("No secret came in: pipe the other app's token command into this one. Nothing was changed.");
                return NoSecretExitCode;
            }

            return await WriteAsync(await setup.PairAsync(app, args[AddressIndex], secret, CancellationToken.None), app, error);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await error.WriteLineAsync($"The command failed ({exception.GetType().Name}).");
            return FailedExitCode;
        }
    }

    private static async Task<int> WriteAsync(McpClientSetupResult result, string app, TextWriter error)
    {
        var (exitCode, message) = result.Outcome switch
        {
            McpClientSetupOutcome.Ready => (SucceededExitCode, $"The connection to '{app}' is ready; its tools ask before they run."),
            McpClientSetupOutcome.OwnersOwn => (OwnersOwnExitCode, $"The owner made or changed the connection '{app}' in the settings; it was left alone. Delete it there to let the setup connect."),
            McpClientSetupOutcome.NotPaired => (NotReadyExitCode, $"There is no connection to '{app}' yet; use {PairVerb} first."),
            McpClientSetupOutcome.SwitchedOff => (NotReadyExitCode, $"The connection to '{app}' is stored, but the owner switched it off; it stays off."),
            McpClientSetupOutcome.NotAnswered => (NotReadyExitCode, $"The connection to '{app}' is stored, but the app gave no usable answer ({result.Status}). When it runs, use {ToolsVerb}."),
            McpClientSetupOutcome.ServerChanged => (NotReadyExitCode, $"Under the address of '{app}' an app with another name answers; no tool was accepted. The owner has to look at it in the settings."),
            McpClientSetupOutcome.ToolsOpen => (NotReadyExitCode, $"The connection to '{app}' is stored, but these tools stay off (missing, changed or not usable): {string.Join(", ", result.OpenTools ?? [])}."),
            McpClientSetupOutcome.Refused => (FailedExitCode, $"The connection to '{app}' was refused ({result.Refusal}); nothing was changed."),
            _ => (UsageExitCode, "This app connects to no app of that name."),
        };
        await error.WriteLineAsync(message);
        return exitCode;
    }
}
