// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// Tells whether the process writes its standard output into a pipe: not a terminal, not a file, not a service's journal (a socket on
/// Linux). Only then may a command write a secret to it.
/// </summary>
internal static class StandardOutputPipe
{
    private const int StandardOutputHandle = -11;
    private const uint FileTypePipe = 3;
    private const string LinuxStandardOutput = "/proc/self/fd/1";
    private const string LinuxPipeTarget = "pipe:";

    internal static bool IsConnected()
    {
        if (OperatingSystem.IsWindows())
        {
            return Console.IsOutputRedirected && GetFileType(GetStdHandle(StandardOutputHandle)) == FileTypePipe;
        }

        return OperatingSystem.IsLinux()
            && new FileInfo(LinuxStandardOutput).LinkTarget?.StartsWith(LinuxPipeTarget, StringComparison.Ordinal) == true;
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nint GetStdHandle(int standardHandle);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint GetFileType(nint file);
}
