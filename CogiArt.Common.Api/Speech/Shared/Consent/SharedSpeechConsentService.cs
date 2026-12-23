// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Settings;

namespace CogiArt.Common.Api.Speech.Shared.Consent;

/// <summary>What waits for the owner's consent now, and recording it.</summary>
/// <param name="own">The app's own row, without the shared settings over it</param>
/// <param name="shared">The settings taken from the source</param>
/// <param name="gate">The rule</param>
public sealed class SharedSpeechConsentService(ISpeechSettingsRepository own, SharedSpeechReader shared, SharedSpeechGate gate)
{
    public async Task<IReadOnlyList<SpeechCloudQuestion>> PendingAsync(CancellationToken cancellationToken) =>
        (await VerdictAsync(cancellationToken))?.Questions ?? [];

    /// <returns>Null without shared settings</returns>
    public async Task<SharedSpeechVerdict?> VerdictAsync(CancellationToken cancellationToken) =>
        await shared.ReadAsync(cancellationToken) is { } offered
            ? await gate.ApplyAsync(offered, await own.FindAsync(cancellationToken), cancellationToken)
            : null;

    public Task<bool> WithdrawAsync(SpeechCloudQuestion answer, CancellationToken cancellationToken) =>
        gate.WithdrawAsync(answer, cancellationToken);

    public async Task<bool> ConsentAsync(SpeechCloudQuestion answer, CancellationToken cancellationToken) =>
        await shared.ReadAsync(cancellationToken) is { } offered
        && await gate.ConsentAsync(answer, offered, await own.FindAsync(cancellationToken), cancellationToken);
}
