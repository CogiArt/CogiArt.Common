// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;

namespace CogiArt.Common.Api.Atrium;

/// <summary>
/// Reads atrium.json, the discovery file of the shared Atrium services. Read only: the file holds no secrets and only Atrium writes it.
/// A schema version above the one this client knows is refused instead of guessed at.
/// </summary>
public static class AtriumRegistryReader
{
    public static string ResolvePath(Func<string, string?> environment, bool isWindows, string commonApplicationData)
    {
        if (environment(AtriumDefaults.RegistryPathVariable) is { Length: > 0 } configured)
        {
            return configured;
        }

        return isWindows
            ? Path.Combine(commonApplicationData, AtriumDefaults.WindowsFolderName, AtriumDefaults.RegistryFileName)
            : AtriumDefaults.LinuxRegistryPath;
    }

    public static string DefaultPath() => ResolvePath(
        Environment.GetEnvironmentVariable,
        OperatingSystem.IsWindows(),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));

    public static AtriumRegistryReadResult Read(string path)
    {
        if (!File.Exists(path))
        {
            return new AtriumRegistryReadResult(null, AtriumRegistryReadResult.NotInstalledProblem);
        }

        try
        {
            return Parse(UnlockedFile.ReadAllText(path));
        }
        catch (IOException problem)
        {
            return new AtriumRegistryReadResult(null, problem.Message);
        }
    }

    public static AtriumRegistryReadResult Parse(string json)
    {
        AtriumRegistryDocument? document;
        try
        {
            document = JsonSerializer.Deserialize<AtriumRegistryDocument>(json, AtriumRegistryJson.Options);
        }
        catch (JsonException problem)
        {
            return new AtriumRegistryReadResult(null, "atrium.json is not valid: " + problem.Message);
        }

        if (document is null)
        {
            return new AtriumRegistryReadResult(null, "atrium.json is empty.");
        }

        if (document.SchemaVersion > AtriumDefaults.SupportedSchemaVersion)
        {
            return new AtriumRegistryReadResult(
                null,
                string.Create(CultureInfo.InvariantCulture, $"atrium.json has schema version {document.SchemaVersion}; this app understands up to {AtriumDefaults.SupportedSchemaVersion}. Update the app."));
        }

        return document.Removed
            ? new AtriumRegistryReadResult(null, AtriumRegistryReadResult.RemovedProblem)
            : new AtriumRegistryReadResult(document, null);
    }
}
