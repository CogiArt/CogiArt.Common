// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.Tests.AppLink.PairTool;
using CogiArt.Common.Api.Tests.Hosting;
using CogiArt.Common.Api.Tests.McpClient;

namespace CogiArt.Common.Api.Tests;

/// <summary>
/// The entry point a test starts as a process of its own (the test host never runs it): <see cref="OutputPipeProbe"/> tells on the error
/// stream whether the standard output is a pipe; the commands of <see cref="AppPipeApps"/>, <see cref="PairToolApps"/> and
/// <see cref="KeyRingCheckApp"/> run as an app's own.
/// </summary>
internal static class Program
{
    internal const string OutputPipeProbe = "--output-pipe-probe";
    internal const string PipeAnswer = "output-is-pipe";
    internal const string OtherAnswer = "output-is-something-else";

    private static async Task<int> Main(string[] args)
    {
        if (KcAppTokenCommandLine.IsRequested(args) || KcAppConnectionCommandLine.IsRequested(args))
        {
            return await AppPipeApps.RunAsync(args);
        }

        if (KcPairingCommandLine.IsRequested(args))
        {
            return await PairToolApps.RunAsync(args);
        }

        if (KcKeyRingCheckCommandLine.IsRequested(args))
        {
            return await KcKeyRingCheckCommandLine.RunAsync(args, KeyRingCheckApp.Configure, Console.Out);
        }

        if (args is not [OutputPipeProbe])
        {
            return 1;
        }

        Console.Error.WriteLine(StandardOutputPipe.IsConnected() ? PipeAnswer : OtherAnswer);
        return 0;
    }
}
