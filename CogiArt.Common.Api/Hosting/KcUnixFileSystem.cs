// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The real file system for the Unix socket checks (<see cref="File.GetUnixFileMode(string)"/>, <see cref="File.SetUnixFileMode(string, UnixFileMode)"/>).
/// </summary>
public sealed class KcUnixFileSystem : IKcUnixFileSystem
{
    public bool IsWindows => OperatingSystem.IsWindows();

    public UnixFileMode? GetMode(string path)
    {
        if (OperatingSystem.IsWindows() || (!File.Exists(path) && !Directory.Exists(path)))
        {
            return null;
        }

        return File.GetUnixFileMode(path);
    }

    public void SetMode(string path, UnixFileMode mode)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, mode);
        }
    }
}
