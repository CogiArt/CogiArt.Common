// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace CogiArt.Common.PairTool;

/// <summary>Runs one side's command with its three streams in pipes of this process.</summary>
internal static class ChildProgram
{
    private static readonly TimeSpan KillPatience = TimeSpan.FromSeconds(10);
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <param name="side">The program</param>
    /// <param name="command">The switch of the pairing with its values, never a secret</param>
    /// <param name="input">The one line for its standard input; null closes it at once</param>
    /// <param name="limit">After this time it is stopped</param>
    /// <param name="stop">Stops it earlier</param>
    internal static async Task<ChildEnd> RunAsync(
        PairingSide side, IReadOnlyList<string> command, string? input, TimeSpan limit, CancellationToken stop)
    {
        var start = new ProcessStartInfo(side.Program)
        {
            WorkingDirectory = side.Folder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = Utf8,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
        };
        foreach (var argument in side.Arguments.Concat(command))
        {
            start.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = start };
        try
        {
            if (!process.Start())
            {
                return ChildEnd.NotStarted;
            }
        }
        catch (Exception exception) when (exception is Win32Exception or IOException or InvalidOperationException)
        {
            return ChildEnd.NotStarted;
        }

        var output = new ConcurrentQueue<string>();
        var messages = new ConcurrentQueue<string>();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stop);
        deadline.CancelAfter(limit);
        try
        {
            await Task.WhenAll(
                CollectAsync(process.StandardOutput, output, deadline.Token),
                CollectAsync(process.StandardError, messages, deadline.Token),
                WriteAsync(process.StandardInput, input, deadline.Token));
            await process.WaitForExitAsync(deadline.Token);
            return new ChildEnd(process.ExitCode, Started: true, [.. output], [.. messages]);
        }
        catch (OperationCanceledException)
        {
            await StopAsync(process);
            return new ChildEnd(null, Started: true, [.. output], [.. messages]);
        }
    }

    private static async Task CollectAsync(StreamReader reader, ConcurrentQueue<string> lines, CancellationToken cancellationToken)
    {
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            lines.Enqueue(line);
        }
    }

    private static async Task WriteAsync(StreamWriter writer, string? line, CancellationToken cancellationToken)
    {
        try
        {
            if (line is not null)
            {
                await writer.WriteLineAsync(line.AsMemory(), cancellationToken);
            }

            writer.Close();
        }
        catch (IOException)
        {
            // It ended without reading; its exit code says why.
        }
    }

    private static async Task StopAsync(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
            using var patience = new CancellationTokenSource(KillPatience);
            await process.WaitForExitAsync(patience.Token);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or AggregateException or OperationCanceledException)
        {
            // Ended by itself, or not ours to stop: the offer is taken back either way.
        }
    }
}
