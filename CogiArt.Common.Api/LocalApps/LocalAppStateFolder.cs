// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace CogiArt.Common.Api.LocalApps;

/// <summary>Where the state files of this account lie: <c>CogiArt/apps/&lt;name&gt;.json</c> in its local application data.</summary>
public static class LocalAppStateFolder
{
    internal const string Extension = ".json";
    private const string AllAppsFolder = "CogiArt";
    private const string StatesFolder = "apps";

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Null when the account has no such folder.</summary>
    public static string? Default =>
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) is { Length: > 0 } root
            ? Path.Combine(root, AllAppsFolder, StatesFolder)
            : null;

    internal static string? Of(KcLocalAppOptions options) =>
        string.IsNullOrWhiteSpace(options.StateFolder) ? Default : Path.GetFullPath(options.StateFolder);
}
