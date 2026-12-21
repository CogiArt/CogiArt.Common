// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The file-system calls the Unix socket checks need, behind a port so the refusal paths can be tested on any system. The default is
/// <see cref="KcUnixFileSystem"/>; a test registers its own before <c>AddCogiArtCommon</c>.
/// </summary>
public interface IKcUnixFileSystem
{
    /// <summary>True on Windows, where file modes do not exist and the socket checks are skipped.</summary>
    bool IsWindows { get; }

    /// <summary>The mode of a file or folder; null when it does not exist.</summary>
    /// <param name="path">The file or folder</param>
    UnixFileMode? GetMode(string path);

    /// <summary>Sets the mode of a file; throws <see cref="IOException"/> or <see cref="UnauthorizedAccessException"/> on failure.</summary>
    /// <param name="path">The file</param>
    /// <param name="mode">The new mode</param>
    void SetMode(string path, UnixFileMode mode);
}
