// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Hosting;

/// <summary>
/// Compares folders of the hosting settings: both made full (<see cref="Path.GetFullPath(string)"/>) without a trailing separator, case
/// ignored on Windows and macOS, exact on Linux. <see cref="IsSameOrBelow"/> tells whether a folder is another one or lies inside it.
/// </summary>
public static class KcPathComparison
{
    private static StringComparison Comparison =>
        OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    /// <param name="path">An absolute path</param>
    public static string Full(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim()));

    /// <param name="first">An absolute path</param>
    /// <param name="second">An absolute path</param>
    public static bool AreSame(string first, string second) => string.Equals(Full(first), Full(second), Comparison);

    /// <param name="path">The folder to place</param>
    /// <param name="folder">The folder it must not be inside</param>
    public static bool IsSameOrBelow(string path, string folder)
    {
        var full = Full(path);
        var parent = Full(folder);
        return string.Equals(full, parent, Comparison)
            || full.StartsWith(parent + Path.DirectorySeparatorChar, Comparison)
            || full.StartsWith(parent + Path.AltDirectorySeparatorChar, Comparison);
    }
}
