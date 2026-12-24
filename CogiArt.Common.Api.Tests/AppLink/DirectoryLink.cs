// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>A link to a folder that every account may create: a junction on Windows, a symbolic link elsewhere.</summary>
internal static class DirectoryLink
{
    internal static void Create(string link, string target)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(link, target);
            return;
        }

        using var process = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, target])
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!;
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new IOException("The junction could not be created.");
        }
    }
}
