// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;

namespace CogiArt.Common.Api.Mcp;

/// <summary>
/// The default version source: the app's entry assembly, its informational version (e.g. <c>1.4.0+3f2a…</c>), else its assembly
/// version, cut to <see cref="KcMcpOptions.MaxServerVersionLength"/> characters. Never the library's own version: that would stay the
/// same across app updates. Null when there is no entry assembly or neither version is usable.
/// </summary>
internal sealed class EntryAssemblyMcpServerVersionSource : IMcpServerVersionSource
{
    public string? Version { get; } = Read(Assembly.GetEntryAssembly());

    /// <param name="assembly">The assembly whose version is read; null gives null</param>
    internal static string? Read(Assembly? assembly) =>
        assembly is null
            ? null
            : Pick(assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion, assembly.GetName().Version);

    /// <param name="informational">The informational version, if any</param>
    /// <param name="assemblyVersion">The assembly version, if any</param>
    internal static string? Pick(string? informational, Version? assemblyVersion) =>
        Usable(informational) ?? Usable(assemblyVersion?.ToString());

    private static string? Usable(string? version)
    {
        if (string.IsNullOrEmpty(version))
        {
            return null;
        }

        var cut = version.Length > KcMcpOptions.MaxServerVersionLength ? version[..KcMcpOptions.MaxServerVersionLength] : version;
        return KcMcpOptions.IsServerVersionValid(cut) ? cut : null;
    }
}
