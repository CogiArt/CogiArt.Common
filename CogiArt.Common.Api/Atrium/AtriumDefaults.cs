// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// Fixed values of the Atrium client: where the registry lives, the schema version this client understands, and how old the last
/// nightly backup may be before an app should say so.
/// </summary>
public static class AtriumDefaults
{
    public const string RegistryFileName = "atrium.json";
    public const string RegistryPathVariable = "ATRIUM_REGISTRY";
    public const string LinuxRegistryPath = "/etc/atrium/atrium.json";
    public const string WindowsFolderName = "Atrium";
    public const int SupportedSchemaVersion = 1;
    public const int NightlyStaleHours = 26;
}
