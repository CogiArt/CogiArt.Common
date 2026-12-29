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

    /// <returns>Null without shared settings and without an own cloud choice</returns>
    public async Task<SpeechCloudVerdict?> VerdictAsync(CancellationToken cancellationToken)
    {
        var device = await own.FindAsync(cancellationToken);
        if (await shared.ReadAsync(cancellationToken) is not { } offered)
        {
            return await gate.OwnAsync(device, cancellationToken);
        }

        var verdict = await gate.ApplyAsync(offered, device, cancellationToken);
        return new SpeechCloudVerdict(verdict.Questions, verdict.Agreed);
    }

    /// <summary>The app's own row as stored, also while its cloud choice waits.</summary>
    public Task<SpeechSetting?> StoredChoiceAsync(CancellationToken cancellationToken) => own.FindAsync(cancellationToken);

    public Task<SpeechCloudQuestion?> QuestionOfAsync(string recognitionModel, CancellationToken cancellationToken) =>
        gate.QuestionOfAsync(recognitionModel, cancellationToken);

    public Task<SpeechCloudQuestion?> RecipientOfAsync(string recognitionModel, CancellationToken cancellationToken) =>
        gate.RecipientOfAsync(recognitionModel, cancellationToken);

    /// <returns>True when the model that corrects texts now is a service on the internet</returns>
    public Task<bool> CorrectsOutsideAsync(CancellationToken cancellationToken) => gate.CorrectsOutsideAsync(cancellationToken);

    public Task<bool> IsAgreedAsync(SpeechCloudQuestion question, CancellationToken cancellationToken) =>
        gate.IsAgreedAsync(question, cancellationToken);

    /// <summary>Records exactly what the owner was shown; the address is not looked up again.</summary>
    public Task AgreeAsync(SpeechCloudQuestion answer, CancellationToken cancellationToken) => gate.AgreeAsync(answer, cancellationToken);

    public Task<bool> IsAllowedAsync(string recognitionModel, CancellationToken cancellationToken) =>
        gate.IsAllowedAsync(recognitionModel, cancellationToken);

    /// <summary>Records the host of a recognition model the owner chose here.</summary>
    public Task RememberAsync(string recognitionModel, CancellationToken cancellationToken) =>
        gate.RememberAsync(recognitionModel, cancellationToken);

    public Task<bool> WithdrawAsync(SpeechCloudQuestion answer, CancellationToken cancellationToken) =>
        gate.WithdrawAsync(answer, cancellationToken);

    public async Task<bool> ConsentAsync(SpeechCloudQuestion answer, CancellationToken cancellationToken)
    {
        var device = await own.FindAsync(cancellationToken);
        if (await shared.ReadAsync(cancellationToken) is { } offered)
        {
            return await gate.ConsentAsync(answer, offered, device, cancellationToken);
        }

        if ((await gate.OwnAsync(device, cancellationToken))?.Questions.Contains(answer) != true)
        {
            return false;
        }

        await gate.AgreeAsync(answer, cancellationToken);
        return true;
    }
}
