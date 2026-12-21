// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// Compares folders of the hosting settings: both made full (<see cref="Path.GetFullPath(string)"/>) without a trailing separator, case
/// ignored on Windows and macOS, exact on Linux. <see cref="IsSameOrBelow"/> tells whether a folder is another one or lies inside it,
/// after resolving links in both (<see cref="Resolve"/>).
/// </summary>
public static class KcPathComparison
{
    public const int MaxLinkHops = 40;

    private static readonly char[] Separators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];

    private static StringComparison Comparison =>
        OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    /// <param name="path">An absolute path</param>
    public static string Full(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim()));

    /// <summary>
    /// The full path with every link resolved (symbolic links and, on Windows, junctions), component by component from the root, so a
    /// link in a parent counts too; a part that does not exist yet is kept as written below its deepest existing, resolved ancestor.
    /// Stops after <see cref="MaxLinkHops"/> links (a loop) and keeps the path reached.
    /// </summary>
    /// <param name="path">An absolute path</param>
    public static string Resolve(string path)
    {
        var full = Full(path);
        var root = Path.GetPathRoot(full) ?? string.Empty;
        var pending = new Queue<string>(full[root.Length..].Split(Separators, StringSplitOptions.RemoveEmptyEntries));
        var current = root;
        var hops = 0;
        while (pending.Count > 0)
        {
            var next = Path.Combine(current, pending.Dequeue());
            var target = hops < MaxLinkHops ? LinkTargetOf(next) : null;
            if (target is null)
            {
                current = next;
                continue;
            }

            hops++;
            var resolved = Full(target);
            var resolvedRoot = Path.GetPathRoot(resolved) ?? string.Empty;
            pending = new Queue<string>(resolved[resolvedRoot.Length..].Split(Separators, StringSplitOptions.RemoveEmptyEntries).Concat(pending));
            current = resolvedRoot;
        }

        return Path.TrimEndingDirectorySeparator(current);
    }

    private static string? LinkTargetOf(string path)
    {
        try
        {
            FileSystemInfo info = Directory.Exists(path) ? new DirectoryInfo(path) : new FileInfo(path);
            if (!info.Exists || info.LinkTarget is null)
            {
                return null;
            }

            var target = info.LinkTarget;
            return Path.IsPathRooted(target) ? target : Path.Combine(Path.GetDirectoryName(path) ?? string.Empty, target);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <param name="first">An absolute path</param>
    /// <param name="second">An absolute path</param>
    public static bool AreSame(string first, string second) => string.Equals(Full(first), Full(second), Comparison);

    /// <param name="path">The folder to place</param>
    /// <param name="folder">The folder it must not be inside</param>
    public static bool IsSameOrBelow(string path, string folder)
    {
        var full = Resolve(path);
        var parent = Resolve(folder);
        return string.Equals(full, parent, Comparison)
            || full.StartsWith(parent + Path.DirectorySeparatorChar, Comparison)
            || full.StartsWith(parent + Path.AltDirectorySeparatorChar, Comparison);
    }
}
