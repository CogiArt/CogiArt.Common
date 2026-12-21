// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using CogiArt.Common.Api.Hosting;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// A Linux-like file system for the socket rules on any system: folder and file modes are set by the test, <see cref="SetMode"/> records
/// the call and stores the mode unless <see cref="FailSetMode"/> throws or <see cref="IgnoreSetMode"/> keeps the old one;
/// <see cref="SetModeEntered"/> and <see cref="ReleaseSetMode"/> let a test hold the start inside <see cref="SetMode"/>.
/// </summary>
internal sealed class FakeUnixFileSystem : IKcUnixFileSystem
{
    private static readonly TimeSpan MaxHold = TimeSpan.FromSeconds(30);

    internal ConcurrentDictionary<string, UnixFileMode> Modes { get; } = new(StringComparer.Ordinal);

    internal List<(string Path, UnixFileMode Mode)> SetCalls { get; } = [];

    internal bool FailSetMode { get; set; }

    internal bool IgnoreSetMode { get; set; }

    internal ManualResetEventSlim? ReleaseSetMode { get; set; }

    internal ManualResetEventSlim SetModeEntered { get; } = new();

    public bool IsWindows => false;

    public UnixFileMode? GetMode(string path) => Modes.TryGetValue(path, out var mode) ? mode : null;

    public void SetMode(string path, UnixFileMode mode)
    {
        SetModeEntered.Set();
        ReleaseSetMode?.Wait(MaxHold);
        lock (SetCalls)
        {
            SetCalls.Add((path, mode));
        }

        if (FailSetMode)
        {
            throw new UnauthorizedAccessException();
        }

        if (!IgnoreSetMode)
        {
            Modes[path] = mode;
        }
    }
}
