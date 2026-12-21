// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Devices;

/// <summary>
/// The platform words a client may report at pairing: exactly the reference app's lists, the words of
/// <c>chrome.runtime.getPlatformInfo()</c> (a desktop client maps its platform onto them). Any other value is stored as unknown (null);
/// the database checks of <c>paired_device.os</c> and <c>paired_device.arch</c> are built from these lists.
/// </summary>
public static class DevicePlatforms
{
    public static IReadOnlyList<string> Os { get; } = ["win", "mac", "linux", "cros", "android", "openbsd", "fuchsia"];

    public static IReadOnlyList<string> Arch { get; } = ["x86-64", "x86-32", "arm64", "arm", "mips64", "mips", "riscv64"];

    /// <param name="os">The value the client sent, or null</param>
    /// <returns>The value when it is listed, else null</returns>
    public static string? KnownOs(string? os) => Os.Contains(os, StringComparer.Ordinal) ? os : null;

    /// <param name="arch">The value the client sent, or null</param>
    /// <returns>The value when it is listed, else null</returns>
    public static string? KnownArch(string? arch) => Arch.Contains(arch, StringComparer.Ordinal) ? arch : null;
}
