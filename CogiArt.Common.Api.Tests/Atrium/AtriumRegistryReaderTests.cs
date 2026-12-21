// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Atrium;
using CogiArt.Common.Api.Tests.Architecture;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Atrium;

[TestFixture]
public class AtriumRegistryReaderTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    [Test]
    public void The_full_golden_registry_is_read_as_Atrium_wrote_it()
    {
        var result = AtriumRegistryReader.Parse(Golden("registry-full.json"));

        result.IsUsable.ShouldBeTrue(result.Problem);
        var registry = result.Document!;
        registry.Postgres.Port.ShouldBe(5580);
        registry.Postgres.Major.ShouldBe(19);
        registry.Postgres.PendingMajor!.AppsBelow.ShouldBe(["auditus"]);
        registry.Stt!.Url.ShouldBe("http://127.0.0.1:5575/");
        registry.Apps.Select(app => app.Id).ShouldBe(["dictor", "auditus"]);
        registry.Apps[0].Models.ShouldBe(["parakeet-tdt-0.6b-v3-int8", "ribbon-1-int8"]);
        registry.Backup.RecoveryKey.State.ShouldBe(AtriumRecoveryKeyState.Confirmed);
        registry.Backup.LastNightlySuccess.ShouldNotBeNull();
    }

    [Test]
    public void The_empty_golden_registry_has_no_speech_service_and_a_missing_recovery_key()
    {
        var registry = AtriumRegistryReader.Parse(Golden("registry-empty.json")).Document!;

        registry.Stt.ShouldBeNull();
        registry.Apps.ShouldBeEmpty();
        registry.Backup.RecoveryKey.State.ShouldBe(AtriumRecoveryKeyState.Missing);
    }

    [Test]
    public void App_entries_with_a_shell_object_are_read_and_the_shell_is_ignored()
    {
        var json = Golden("registry-full.json");
        json.ShouldContain("\"shell\"");

        var result = AtriumRegistryReader.Parse(json);

        result.IsUsable.ShouldBeTrue(result.Problem);
        result.Document!.Apps.Select(app => app.Id).ShouldBe(["dictor", "auditus"]);
    }
    [Test]
    public void A_newer_schema_version_is_refused_not_guessed()
    {
        var json = Golden("registry-full.json").Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal);

        var result = AtriumRegistryReader.Parse(json);

        result.IsUsable.ShouldBeFalse();
        result.Problem.ShouldContain("schema version 2");
    }

    [Test]
    public void A_removed_installation_is_not_usable()
    {
        var json = Golden("registry-full.json").Replace("\"removed\": false", "\"removed\": true", StringComparison.Ordinal);

        AtriumRegistryReader.Parse(json).Problem.ShouldBe(AtriumRegistryReadResult.RemovedProblem);
    }

    [Test]
    public void Broken_json_gives_a_problem_and_no_exception()
    {
        AtriumRegistryReader.Parse("{ not json").IsUsable.ShouldBeFalse();
    }

    [Test]
    public void A_missing_file_means_Atrium_is_not_installed()
    {
        AtriumRegistryReader.Read(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "atrium.json")).Problem
            .ShouldBe(AtriumRegistryReadResult.NotInstalledProblem);
    }

    [Test]
    public void The_registry_path_comes_from_the_variable_first_then_the_platform()
    {
        AtriumRegistryReader.ResolvePath(_ => "/x/atrium.json", false, "/data").ShouldBe("/x/atrium.json");
        AtriumRegistryReader.ResolvePath(_ => null, false, "/data").ShouldBe(AtriumDefaults.LinuxRegistryPath);
        AtriumRegistryReader.ResolvePath(_ => null, true, "/data").ShouldBe(Path.Combine("/data", "Atrium", "atrium.json"));
    }

    [Test]
    public void Notices_follow_the_recovery_key_the_nightly_age_and_the_pending_major()
    {
        var registry = AtriumRegistryReader.Parse(Golden("registry-full.json")).Document!;

        AtriumNotices.From(registry, "dictor", Now).ShouldBeEmpty();
        AtriumNotices.From(registry, "auditus", Now).Select(notice => notice.Kind).ShouldBe([AtriumNoticeKind.PostgresMajorPending]);
        AtriumNotices.From(registry, "dictor", Now.AddDays(3)).Select(notice => notice.Kind).ShouldBe([AtriumNoticeKind.NightlyBackupStale]);
        var noKey = AtriumRegistryReader.Parse(Golden("registry-empty.json")).Document!;
        AtriumNotices.From(noKey, "dictor", Now).Select(notice => notice.Kind)
            .ShouldBe([AtriumNoticeKind.RecoveryKeyMissing, AtriumNoticeKind.NightlyBackupStale]);
    }

    [Test]
    public void Speech_settings_come_from_the_registry_for_a_registered_app_only()
    {
        var registry = AtriumRegistryReader.Parse(Golden("registry-full.json")).Document!;

        var settings = AtriumSpeechSettings.For(registry, "dictor")!;

        settings.LocalSttUrl.ShouldBe("http://127.0.0.1:5575/");
        settings.Models.ShouldBe(["parakeet-tdt-0.6b-v3-int8", "ribbon-1-int8"]);
        AtriumSpeechSettings.For(registry, "unknown").ShouldBeNull();
        AtriumSpeechSettings.For(AtriumRegistryReader.Parse(Golden("registry-empty.json")).Document!, "dictor").ShouldBeNull();
    }

    [Test]
    public void The_pinned_copy_of_the_Atrium_schema_matches_the_hashes_in_ATRIUM_PIN()
    {
        var pinned = Path.Combine(RepositoryPaths.ApiRoot(), "Atrium", "Pinned");
        var pin = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(pinned, "ATRIUM_PIN")))!;

        pin["atriumCommit"]!.GetValue<string>().ShouldMatch("^[0-9a-f]{40}$");
        var listed = pin["files"]!.AsObject();
        listed.Count.ShouldBeGreaterThan(0);
        foreach (var file in listed)
        {
            var text = File.ReadAllText(Path.Combine(pinned, file.Key)).Replace("\r\n", "\n", StringComparison.Ordinal);
            Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text))).ShouldBe(file.Value!.GetValue<string>(), file.Key);
        }

        Directory.EnumerateFiles(pinned, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(pinned, path).Replace('\\', '/'))
            .Where(relative => relative != "ATRIUM_PIN")
            .Order(StringComparer.Ordinal)
            .ShouldBe(listed.Select(entry => entry.Key).Order(StringComparer.Ordinal));
    }

    private static string Golden(string name) => File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), "Atrium", "Pinned", "samples", name));
}
