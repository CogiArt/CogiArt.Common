// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Install;

/// <summary>
/// The wait the local speech service asked for with <c>Retry-After</c> on an installation it will take again later (408, 429, 5xx),
/// handed from <see cref="Stt.LocalSttClient"/> to <see cref="SpeechModelInstallService"/> (one instance for the whole application).
/// Several hints before the next take keep the longest; taking clears it, so a hint never stretches a later wait.
/// </summary>
public sealed class SpeechModelInstallRetryHint
{
    private readonly Lock _lock = new();
    private TimeSpan? _wait;

    /// <param name="wait">The wait the service asked for; zero or less is ignored</param>
    public void Offer(TimeSpan wait)
    {
        if (wait <= TimeSpan.Zero)
        {
            return;
        }

        lock (_lock)
        {
            _wait = _wait is { } current && current >= wait ? current : wait;
        }
    }

    /// <summary>The longest wait offered since the last take, null for none; clears it.</summary>
    public TimeSpan? Take()
    {
        lock (_lock)
        {
            var wait = _wait;
            _wait = null;
            return wait;
        }
    }
}
