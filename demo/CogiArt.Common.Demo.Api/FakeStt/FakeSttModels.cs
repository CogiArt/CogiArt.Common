// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;

namespace CogiArt.Common.Demo.Api.FakeStt;

/// <summary>
/// The models of the stand-in speech service and their installation, like Klacks.Stt: an installed model answers 200 at once, a
/// missing one is installed (201) after the wait of <see cref="DemoInstallMode"/>, one installation per model at a time (a second
/// caller waits and then gets 200), an unknown id answers 404, and a refused installation 502 <c>download_failed</c>. With
/// <c>Demo:Speech:VoiceMode=missing</c> the voice is never installed (502), so the voice card still shows a voice that is not there.
/// Nothing is ever uninstalled. One instance for the demo host.
/// </summary>
public sealed class FakeSttModels
{
    private static readonly string[] Known = ["parakeet-tdt-0.6b-v3-int8", "ribbon-1-int8", SpeechModelIds.Voice];

    private readonly Lock _gate = new();
    private readonly HashSet<string> _installed = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SemaphoreSlim> _running = new(StringComparer.Ordinal);
    private readonly string _mode;
    private readonly bool _voiceMissing;
    private readonly TimeSpan _wait;

    public FakeSttModels(IConfiguration configuration)
    {
        _mode = Setting(configuration, DemoSettings.InstallModeKey) ?? DemoInstallMode.Installed;
        _voiceMissing = Setting(configuration, DemoSettings.VoiceModeKey) == DemoVoiceMode.Missing;
        _wait = TimeSpan.FromSeconds(int.TryParse(configuration[DemoSettings.InstallSecondsKey], out var seconds) && seconds >= 0
            ? seconds
            : DemoInstallMode.DefaultInstallSeconds);
        if (_mode == DemoInstallMode.Installed)
        {
            _installed.UnionWith(Known.Where(id => !(_voiceMissing && id == SpeechModelIds.Voice)));
        }
    }

    public IReadOnlyList<string> Installed()
    {
        lock (_gate)
        {
            return [.. _installed];
        }
    }

    /// <param name="modelId">The id of the model to install</param>
    /// <returns>The status code the real service would answer</returns>
    public async Task<int> InstallAsync(string modelId, CancellationToken cancellationToken)
    {
        if (!Known.Contains(modelId, StringComparer.Ordinal))
        {
            return StatusCodes.Status404NotFound;
        }

        SemaphoreSlim running;
        lock (_gate)
        {
            if (_installed.Contains(modelId))
            {
                return StatusCodes.Status200OK;
            }

            if (!_running.TryGetValue(modelId, out running!))
            {
                running = new SemaphoreSlim(1, 1);
                _running[modelId] = running;
            }
        }

        await running.WaitAsync(cancellationToken);
        try
        {
            lock (_gate)
            {
                if (_installed.Contains(modelId))
                {
                    return StatusCodes.Status200OK;
                }
            }

            if (_mode == DemoInstallMode.Refuse || (_voiceMissing && modelId == SpeechModelIds.Voice))
            {
                return StatusCodes.Status502BadGateway;
            }

            await Task.Delay(_wait, cancellationToken);
            lock (_gate)
            {
                _installed.Add(modelId);
            }

            return StatusCodes.Status201Created;
        }
        finally
        {
            running.Release();
        }
    }

    private static string? Setting(IConfiguration configuration, string key) =>
        configuration[key]?.Trim().ToLowerInvariant() is { Length: > 0 } value ? value : null;
}