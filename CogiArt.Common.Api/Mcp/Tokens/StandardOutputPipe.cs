// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Text;

namespace CogiArt.Common.Api.Mcp.Tokens;

/// <summary>
/// Tells whether the process writes its standard output into a pipe: not a terminal, not a file, not a service's journal (a socket on
/// Linux). Only then may a command write a secret to it. On Windows a socket and the named pipes that msys and cygwin use for their
/// terminals are of the same file type and are refused by name and kind. Who reads the pipe cannot be told: whatever captures the output of
/// a single command (cron, a container without a terminal, a build server) looks the same as the other app's command.
/// </summary>
internal static class StandardOutputPipe
{
    private const int StandardOutputHandle = -11;
    private const uint FileTypePipe = 3;
    private const int FileNameInfo = 2;
    private const int MaxNameLength = 512;
    private const string LinuxStandardOutput = "/proc/self/fd/1";
    private const string LinuxPipeTarget = "pipe:";
    private static readonly string[] TerminalPipePrefixes = [@"\msys-", @"\cygwin-"];

    internal static bool IsConnected()
    {
        if (OperatingSystem.IsWindows())
        {
            return Console.IsOutputRedirected && IsWindowsPipe(GetStdHandle(StandardOutputHandle));
        }

        return OperatingSystem.IsLinux()
            && new FileInfo(LinuxStandardOutput).LinkTarget?.StartsWith(LinuxPipeTarget, StringComparison.Ordinal) == true;
    }

    /// <param name="handle">An open handle of this process</param>
    internal static bool IsWindowsPipe(nint handle)
    {
        if (GetFileType(handle) != FileTypePipe || !GetNamedPipeInfo(handle, 0, 0, 0, 0))
        {
            return false;
        }

        // FILE_NAME_INFO: the length in bytes, then the name
        var info = new byte[sizeof(int) + (MaxNameLength * sizeof(char))];
        if (!GetFileInformationByHandleEx(handle, FileNameInfo, info, info.Length))
        {
            return false;
        }

        var length = Math.Clamp(BitConverter.ToInt32(info), 0, info.Length - sizeof(int));
        var name = Encoding.Unicode.GetString(info, sizeof(int), length);
        return !TerminalPipePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeInfo(nint pipe, nint flags, nint outBufferSize, nint inBufferSize, nint maxInstances);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileInformationByHandleEx(nint file, int infoClass, [Out] byte[] info, int size);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern nint GetStdHandle(int standardHandle);

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint GetFileType(nint file);
}
