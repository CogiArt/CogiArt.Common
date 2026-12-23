// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Speech.Settings;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Speech.Shared.Consent;

/// <summary>
/// Holds back what shared settings would newly send to a cloud service: recordings to a recognition service the app did not use, and
/// recognised text to a cloud model for a correction the app had not switched on. Until the owner agreed to the service by name, the
/// app's own choice stays. An app that already sends there follows without a question. Reading aloud has only local voices.
/// </summary>
/// <param name="target">Supplies the defaults of the app's own row and knows about a local speech service</param>
/// <param name="consents">The services the owner agreed to</param>
/// <param name="correction">The correction model, to tell whether it runs in a cloud</param>
/// <param name="postProcess">The model of the merged call, used in place of the correction model when the app merges</param>
/// <param name="options">The post-processing mode</param>
public sealed class SharedSpeechGate(
    LocalSpeechTarget target,
    SpeechCloudConsents consents,
    ISpeechCorrectionModelResolver correction,
    ISpeechPostProcessModelResolver postProcess,
    IOptions<CogiArtCommonOptions> options)
{
    private const char KeySeparator = ':';

    /// <param name="shared">What the source offers</param>
    /// <param name="own">The app's own row; null when nothing was chosen here</param>
    /// <param name="cancellationToken">Cancels the reads</param>
    public async Task<SharedSpeechVerdict> ApplyAsync(
        SharedSpeechSettings shared, SpeechSetting? own, CancellationToken cancellationToken)
    {
        if (shared.Engine == SpeechEngine.None)
        {
            return new SharedSpeechVerdict(shared, []);
        }

        var agreed = await consents.ReadAsync(cancellationToken);
        var mine = target.Resolve(own);
        var applies = shared;
        var questions = new List<SpeechCloudQuestion>();
        if (CloudSpeechModels.Find(shared.RecognitionModel) is { } cloud && !SendsRecordingsTo(own, cloud)
            && Ask(agreed, questions, SpeechCloudKinds.Recognition, cloud.ConsentName))
        {
            applies = applies with { Engine = KeptEngine(mine), RecognitionModel = mine.RecognitionModel };
        }

        var correctsAlready = mine.Engine != SpeechEngine.None && mine.AiCorrection;
        if (shared.AiCorrection && !correctsAlready
            && await CorrectionServiceAsync(cancellationToken) is { } service
            && Ask(agreed, questions, SpeechCloudKinds.Correction, service))
        {
            applies = applies with { AiCorrection = false };
        }

        return new SharedSpeechVerdict(applies, questions);
    }

    /// <summary>Records the owner's agreement, only to a service that is being asked about.</summary>
    /// <returns>False when nothing of this kind and name is waiting</returns>
    public async Task<bool> ConsentAsync(
        SpeechCloudQuestion answer, SharedSpeechSettings shared, SpeechSetting? own, CancellationToken cancellationToken)
    {
        if (!(await ApplyAsync(shared, own, cancellationToken)).Questions.Contains(answer))
        {
            return false;
        }

        await consents.AddAsync(Key(answer.Kind, answer.Service), cancellationToken);
        return true;
    }

    private static bool Ask(IReadOnlySet<string> agreed, List<SpeechCloudQuestion> questions, string kind, string service)
    {
        if (agreed.Contains(Key(kind, service)))
        {
            return false;
        }

        questions.Add(new SpeechCloudQuestion(kind, service));
        return true;
    }

    private static string Key(string kind, string service) => kind + KeySeparator + service;

    private static bool SendsRecordingsTo(SpeechSetting? own, CloudSpeechModel cloud) =>
        own is { Engine: not SpeechEngine.None, RecognitionModel: { } chosen }
        && CloudSpeechModels.Find(chosen)?.ProviderId == cloud.ProviderId;

    // Without a local speech service a local choice turns into a cloud model, so speech stays off instead.
    private SpeechEngine KeptEngine(EffectiveSpeechSettings mine) =>
        target.LocalAvailable || CloudSpeechModels.Find(mine.RecognitionModel) is not null ? mine.Engine : SpeechEngine.None;

    private async Task<string?> CorrectionServiceAsync(CancellationToken cancellationToken)
    {
        var model = options.Value.Speech.PostProcessing == SpeechPostProcessingMode.Merged
            ? await postProcess.ResolveAsync(cancellationToken)
            : await correction.ResolveAsync(cancellationToken);
        return model?.CloudService;
    }
}
