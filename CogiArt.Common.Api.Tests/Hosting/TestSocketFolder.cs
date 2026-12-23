// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>A folder for a Unix socket as the start check of the server mode demands it on Linux: mode 0750.</summary>
internal static class TestSocketFolder
{
    private const UnixFileMode OwnerAllGroupRead =
        UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute;

    /// <param name="path">The folder to create</param>
    internal static string Create(string path)
    {
        Directory.CreateDirectory(path);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, OwnerAllGroupRead);
        }

        return path;
    }
}
