// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.Core.Files;

namespace CogiArt.Common.Api.LocalApps;

/// <summary>
/// Reads the state files of the other apps of this account. Only a readable file that says so counts as "no owner"; a file of an unknown
/// version, a damaged one, a data folder without a file and a folder another account may write to are "not known".
/// </summary>
internal static class LocalAppStateReader
{
    private const int MaxFileBytes = 4096;

    /// <param name="options">The own name, the folder and the known apps</param>
    /// <returns>The app that speaks against a new setup, one with a password first; null for none</returns>
    internal static LocalAppFinding? Find(KcLocalAppOptions options)
    {
        var folder = LocalAppStateFolder.Of(options);
        var states = new Dictionary<string, bool?>(StringComparer.OrdinalIgnoreCase);
        if (folder is not null && Directory.Exists(folder))
        {
            try
            {
                var trusted = KcUserOnly.OnlyThisAccountWrites(folder);
                foreach (var file in Directory.EnumerateFiles(folder, "*" + LocalAppStateFolder.Extension))
                {
                    var name = Path.GetFileNameWithoutExtension(file);
                    states[name] = trusted ? HasOwner(file, name) : null;
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return new LocalAppFinding(folder, HasOwner: false);
            }
        }

        foreach (var app in options.KnownApps.Where(app => app.StateFolder is not null))
        {
            var file = Path.Combine(app.StateFolder!, app.Name + LocalAppStateFolder.Extension);
            if (File.Exists(file))
            {
                states[app.Name] = HasOwner(file, app.Name);
            }
        }

        foreach (var app in options.KnownApps.Where(app => !states.ContainsKey(app.Name) && Directory.Exists(app.DataFolder)))
        {
            states[app.Name] = null;
        }

        if (options.Name is { } own)
        {
            states.Remove(own);
        }

        return states.Where(state => state.Value != false).OrderByDescending(state => state.Value == true).ThenBy(state => state.Key, StringComparer.Ordinal)
            .Select(state => new LocalAppFinding(ShownName(options, state.Key), state.Value == true)).FirstOrDefault();
    }

    private static string ShownName(KcLocalAppOptions options, string name) =>
        options.KnownApps.FirstOrDefault(app => string.Equals(app.Name, name, StringComparison.OrdinalIgnoreCase))?.ShownName ?? name;

    private static bool? HasOwner(string file, string name)
    {
        try
        {
            if (new FileInfo(file).Length > MaxFileBytes)
            {
                return null;
            }

            using var stream = File.OpenRead(file);
            var state = JsonSerializer.Deserialize<LocalAppState>(stream, LocalAppStateFolder.Json);
            return state is { Version: LocalAppState.CurrentVersion } && string.Equals(state.App, name, StringComparison.OrdinalIgnoreCase)
                ? state.HasOwner
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }
}
