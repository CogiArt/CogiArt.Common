// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// The commands with which a setup issues this app's token for another app on the same machine. The app checks <see cref="IsRequested"/>
/// right after <c>builder.Build()</c> (beside <c>KcOwnerCommandLine</c>) and returns <see cref="RunAsync(IServiceProvider, string[], TextWriter, TextWriter)"/>
/// as its exit code instead of starting the host. <c>--app-token issue &lt;app&gt; [--again]</c> issues, <c>renew</c> makes a new secret
/// for the same token, <c>deny</c> writes the owner's lasting no (and revokes an existing token), <c>status</c> tells the state without
/// a secret. A secret goes only into a pipe, as one <see cref="McpAppTokenLine"/>; everything meant for people goes to the error stream.
/// Only partners of <see cref="KcMcpOptions.AppPartners"/> are known; scope and lifetime are fixed there and have no switch. After a no or
/// a revocation only <c>--again</c> issues again; the caller sets it only after a new yes of the user.
/// </summary>
public static class KcAppTokenCommandLine
{
    public const string Switch = "--app-token";
    public const string IssueVerb = "issue";
    public const string RenewVerb = "renew";
    public const string DenyVerb = "deny";
    public const string StatusVerb = "status";
    public const string AgainSwitch = "--again";

    public const int SucceededExitCode = 0;
    public const int FailedExitCode = 1;
    public const int UsageExitCode = 2;
    public const int ConsentNeededExitCode = 3;
    public const int AlreadyActiveExitCode = 4;
    public const int NotRenewableExitCode = 5;

    private const int VerbIndex = 1;
    private const int AppIndex = 2;
    private const int ArgumentCount = 3;

    private const string Usage =
        "Usage: --app-token issue <app> [--again] | --app-token renew <app> | --app-token deny <app> | --app-token status <app>";

    /// <summary>True only when the first argument is exactly the switch.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsRequested(string[] args) => args.Length > 0 && string.Equals(args[0], Switch, StringComparison.Ordinal);

    /// <param name="services">The app's built services (the Mcp area on)</param>
    /// <param name="args">The command line arguments, the switch first</param>
    /// <param name="output">The console; receives a secret only when it is a pipe</param>
    /// <param name="error">The error console; receives every message for people</param>
    /// <returns>The exit code of the process</returns>
    public static Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output, TextWriter error) =>
        RunAsync(services, args, output, error, StandardOutputPipe.IsConnected());

    internal static async Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output, TextWriter error, bool outputIsPipe)
    {
        var verb = args.Length >= ArgumentCount ? args[VerbIndex] : null;
        var again = args.Length == ArgumentCount + 1 && verb == IssueVerb && args[ArgumentCount] == AgainSwitch;
        if (verb is not (IssueVerb or RenewVerb or DenyVerb or StatusVerb) || (args.Length != ArgumentCount && !again))
        {
            await error.WriteLineAsync(Usage);
            return UsageExitCode;
        }

        var app = args[AppIndex];
        if (verb is IssueVerb or RenewVerb && !outputIsPipe)
        {
            await error.WriteLineAsync("The token is written only into a pipe, never to a terminal, a file, a socket or a log (a service manager may connect a socket: join both commands with a pipe inside the service); nothing was changed.");
            return UsageExitCode;
        }

        try
        {
            if (!services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Mcp.Enabled)
            {
                await error.WriteLineAsync("The MCP area of this app is off; nothing was changed.");
                return FailedExitCode;
            }

            await using var scope = services.CreateAsyncScope();
            var tokens = scope.ServiceProvider.GetRequiredService<McpAppTokenService>();
            return verb switch
            {
                IssueVerb => await WriteAsync(await tokens.IssueAsync(app, again, CancellationToken.None), app, output, error),
                RenewVerb => await WriteAsync(await tokens.RenewAsync(app, CancellationToken.None), app, output, error),
                DenyVerb => await DenyAsync(tokens, app, error),
                _ => await StatusAsync(tokens, app, output, error),
            };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await error.WriteLineAsync($"The command failed ({exception.GetType().Name}).");
            return FailedExitCode;
        }
    }

    private static async Task<int> WriteAsync(McpAppTokenResult result, string app, TextWriter output, TextWriter error)
    {
        if (result is { Outcome: McpAppTokenOutcome.Done, Secret: { } secret })
        {
            await output.WriteLineAsync(McpAppTokenLine.Write(secret.Id, secret.Token, secret.ExpiresUtc));
            await output.FlushAsync();
            return SucceededExitCode;
        }

        var (exitCode, message) = result.Outcome switch
        {
            McpAppTokenOutcome.ConsentNeeded => (ConsentNeededExitCode, $"The owner said no to '{app}' or revoked its token, or what it may do has changed. Nothing was issued; ask again and then use {AgainSwitch}."),
            McpAppTokenOutcome.AlreadyActive => (AlreadyActiveExitCode, $"'{app}' has an active token already; use {RenewVerb} for a new secret."),
            McpAppTokenOutcome.NotRenewable => (NotRenewableExitCode, $"'{app}' has no active token to renew: it was never issued, has expired or was revoked. Nothing was changed."),
            McpAppTokenOutcome.TooManyTokens => (FailedExitCode, "The owner has the maximum of active tokens; revoke one first."),
            _ => (UsageExitCode, UnknownApp),
        };
        await error.WriteLineAsync(message);
        return exitCode;
    }

    private const string UnknownApp = "This app issues no token for an app of that name.";

    private static async Task<int> DenyAsync(McpAppTokenService tokens, string app, TextWriter error)
    {
        if (!await tokens.DenyAsync(app, CancellationToken.None))
        {
            await error.WriteLineAsync(UnknownApp);
            return UsageExitCode;
        }

        await error.WriteLineAsync($"'{app}' has no access. A job of it that is still running may finish its work, but gets no result.");
        return SucceededExitCode;
    }

    private static async Task<int> StatusAsync(McpAppTokenService tokens, string app, TextWriter output, TextWriter error)
    {
        if (!tokens.Knows(app))
        {
            await error.WriteLineAsync(UnknownApp);
            return UsageExitCode;
        }

        var status = await tokens.StatusAsync(app, CancellationToken.None);
        await output.WriteLineAsync(status is null
            ? "state=none"
            : $"state={status.State.ToString().ToLowerInvariant()} id={status.Id} suffix={status.DisplaySuffix} expires={Moment(status.ExpiresUtc)} used={Moment(status.LastUsedUtc)} renewed={Moment(status.RenewedUtc)}");
        return SucceededExitCode;
    }

    private static string Moment(DateTime? utc) => utc?.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture) ?? "-";
}
