// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The Unix socket rules of the server mode (fail closed; not on Windows). Before the start the folder of every socket must exist (e.g.
/// systemd <c>RuntimeDirectory</c>), give other users no access at all and its group no write access (0750 or 2750; a writable folder lets
/// a group member replace the socket file). The group must be dedicated to the proxy user, and the socket gets that group only through
/// setgid on the folder (2750) or <c>Group=</c> in the systemd unit (the service's primary group). Kestrel creates the
/// socket with the process umask before the library can set its mode, and only a closed folder keeps other local users from reaching it
/// in that moment (the reference unit adds <c>UMask=0077</c>, so the socket starts as 0600). After binding, every socket gets the mode
/// 0660 (owner and the proxy's group); a failure, or another mode read back, stops the host. Until then the library answers every
/// request with 503 (<see cref="KcUnixSocketGate"/>). The owner of the socket is not compared (no portable API); the closed folder covers it.
/// </summary>
public static class KcUnixSocketCheck
{
    public const string SocketFolderMissingProblemFormat =
        "The folder of the Unix socket {0} must exist before the start (for example systemd RuntimeDirectory).";
    public const string SocketFolderOpenProblemFormat =
        "The folder of the Unix socket {0} must give other users no access (mode 0750 or stricter, its group the proxy's group).";
    public const string SocketFolderGroupWritableProblemFormat =
        "The folder of the Unix socket {0} must not be writable by its group (mode 0750 or 2750): a group member could replace the socket file. The group must be dedicated to the proxy user.";
    public const string SocketModeProblemFormat =
        "The Unix socket {0} could not be given the mode 0660, or has another mode after binding; the host stops (fail closed).";

    private const char UnixSeparator = '/';
    private const UnixFileMode OtherAccess = UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;

    /// <param name="socketPaths">The socket files</param>
    /// <param name="files">The file system</param>
    public static IReadOnlyList<string> FolderProblems(IReadOnlyList<string> socketPaths, IKcUnixFileSystem files)
    {
        if (files.IsWindows)
        {
            return [];
        }

        var problems = new List<string>();
        foreach (var path in socketPaths)
        {
            var folder = FolderOf(path);
            var mode = folder is null ? null : files.GetMode(folder);
            if (mode is null)
            {
                problems.Add(Problem(SocketFolderMissingProblemFormat, path));
            }
            else if ((mode.Value & OtherAccess) != 0)
            {
                problems.Add(Problem(SocketFolderOpenProblemFormat, path));
            }
            else if ((mode.Value & UnixFileMode.GroupWrite) != 0)
            {
                problems.Add(Problem(SocketFolderGroupWritableProblemFormat, path));
            }
        }

        return problems;
    }

    /// <summary>Sets 0660 on every socket and reads it back.</summary>
    /// <param name="socketPaths">The socket files</param>
    /// <param name="files">The file system</param>
    public static IReadOnlyList<string> SetModeProblems(IReadOnlyList<string> socketPaths, IKcUnixFileSystem files)
    {
        if (files.IsWindows)
        {
            return [];
        }

        var problems = new List<string>();
        foreach (var path in socketPaths)
        {
            try
            {
                files.SetMode(path, KcHostingDefaults.UnixSocketFileMode);
                if (files.GetMode(path) != KcHostingDefaults.UnixSocketFileMode)
                {
                    problems.Add(Problem(SocketModeProblemFormat, path));
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                problems.Add(Problem(SocketModeProblemFormat, path));
            }
        }

        return problems;
    }

    private static string? FolderOf(string path)
    {
        var end = path.TrimEnd(UnixSeparator).LastIndexOf(UnixSeparator);
        return end switch
        {
            < 0 => Path.GetDirectoryName(path),
            0 => UnixSeparator.ToString(),
            _ => path[..end],
        };
    }

    private static string Problem(string format, string path) => string.Format(CultureInfo.InvariantCulture, format, path);
}
