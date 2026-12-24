// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.LocalApps;

namespace CogiArt.Common.Api.Auth.Setup;

/// <summary>
/// <c>--setup-link</c>: shows the setup link while a setup code is open. With <see cref="FileSwitch"/> (local mode) it goes into a page
/// whose path alone is printed. An app that knows the other apps of this computer (<see cref="KcLocalAppOptions.KnownApps"/>) gives no
/// link while one of them has a password or its state is not known, unless <see cref="AnywaySwitch"/> is given.
/// </summary>
internal static class SetupLinkCommand
{
    internal const string FileSwitch = "--to-file";
    internal const string AnywaySwitch = "--anyway";
    internal const int UsageExitCode = 2;
    internal const int NotPossibleExitCode = 4;

    private static readonly string Usage = $"Usage: {SetupCodeRules.LinkSwitch} [{FileSwitch}] [{AnywaySwitch}]";

    internal static async Task<int> RunAsync(
        CogiArtCommonOptions common, SetupLinkFile page, bool atHouse, string[] args, TextWriter output, TextWriter error, bool outputIsTerminal)
    {
        var switches = args.Skip(1).ToList();
        if (switches.Any(value => value is not (FileSwitch or AnywaySwitch)) || switches.Distinct().Count() != switches.Count)
        {
            await error.WriteLineAsync(Usage);
            return UsageExitCode;
        }

        var toFile = switches.Contains(FileSwitch);
        if (toFile && page.FullPath is null)
        {
            await error.WriteLineAsync("This app writes no page for the link: it runs in the server mode or its settings name no file.");
            return UsageExitCode;
        }

        if (!toFile && page.FullPath is not null && !outputIsTerminal)
        {
            await error.WriteLineAsync($"The link is written to a terminal only, not into a pipe or a file. Use {FileSwitch} for a page that leads to it.");
            return UsageExitCode;
        }

        if (atHouse)
        {
            await error.WriteLineAsync("No setup here: the owner signs in at the house. Connect this app to it instead.");
            return KcOwnerCommandLine.FailedExitCode;
        }

        var code = common.Auth.SetupCodeFile is { } file ? SetupCodeFile.ReadCode(file) : null;
        if (code is null)
        {
            await error.WriteLineAsync("No setup code is open: the owner exists already, or the app has not started since the last reset.");
            return KcOwnerCommandLine.FailedExitCode;
        }

        if (!switches.Contains(AnywaySwitch) && !common.Hosting.IsServer && common.LocalApp.KnownApps.Count > 0
            && LocalAppStateReader.Find(common.LocalApp) is { } other)
        {
            await error.WriteLineAsync(other switch
            {
                { HasOwner: true } => $"{other.ShownName} already has your password. Nothing is set up here yet; this comes with a later update.",
                { ShownName: null } => "The folder in which the apps of this computer say whether they have your password cannot be read. Nothing was opened.",
                _ => $"It is not known whether {other.ShownName} on this computer already has your password. Update it, start it once and try again. Nothing was opened.",
            });
            return NotPossibleExitCode;
        }

        var link = $"{common.Auth.SetupPagePath}{SetupCodeRules.LinkFragment}{code}";
        return toFile ? await WritePageAsync(page, common.LocalApp.NormalizedAddress + link, output, error) : await PrintAsync(common, link, output);
    }

    private static async Task<int> PrintAsync(CogiArtCommonOptions common, string link, TextWriter output)
    {
        var origin = common.Hosting.NormalizedPublicOrigin ?? (common.Hosting.IsServer ? null : common.LocalApp.NormalizedAddress);
        await output.WriteLineAsync(origin + link);
        if (origin is null)
        {
            await output.WriteLineAsync("Open this path on the app's own address in the browser of this machine.");
        }

        return KcOwnerCommandLine.SucceededExitCode;
    }

    private static async Task<int> WritePageAsync(SetupLinkFile page, string address, TextWriter output, TextWriter error)
    {
        try
        {
            if (!page.HasOwnFolder())
            {
                await error.WriteLineAsync("Another account may write to the folder of the page (LocalApp:SetupLinkFile); name a folder of this account. Nothing was written.");
                return NotPossibleExitCode;
            }

            await page.WriteAsync(address);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            page.Remove();
            await error.WriteLineAsync($"The page could not be written ({exception.GetType().Name}).");
            return KcOwnerCommandLine.FailedExitCode;
        }

        await output.WriteLineAsync(page.FullPath);
        return KcOwnerCommandLine.SucceededExitCode;
    }
}
