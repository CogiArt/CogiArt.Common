// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// What counts as an absolute path for the hosting settings: a fully qualified path of the running system (<c>C:\data</c>,
/// <c>/var/lib/app</c>) or a path that starts with <c>/</c> (the Linux form, also accepted when the check runs on Windows). A relative
/// path, <c>~</c> or a drive-relative Windows path (<c>\data</c>, <c>C:data</c>) is not absolute.
/// </summary>
public static class KcAbsolutePath
{
    private const char UnixRoot = '/';

    /// <param name="path">The configured path</param>
    public static bool IsAbsolute(string? path) =>
        !string.IsNullOrWhiteSpace(path) && (Path.IsPathFullyQualified(path) || path[0] == UnixRoot);
}
