// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Cloud;
using CogiArt.Common.Api.Speech.Correction;
using CogiArt.Common.Api.Speech.PostProcess;
using CogiArt.Common.Api.Speech.Settings;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Speech.Shared.Consent;

/// <summary>
/// Holds back what shared settings would send to a cloud service: recordings to a recognition service, and recognised text to a cloud
/// model for correction. A service is its provider and the host of its stored address, never a model. Until the owner agreed to it in
/// this app, the app's own choice stays. The library keeps no record of where an app sent before, so it takes nothing for granted:
/// an app that already sends there itself is asked once, too. Reading aloud has only local voices.
/// </summary>
/// <param name="target">Supplies the defaults of the app's own row and knows about a local speech service</param>
/// <param name="consents">The services the owner agreed to</param>
/// <param name="correction">The correction model, to tell whether it runs in a cloud</param>
/// <param name="postProcess">The model of the merged call, used in place of the correction model when the app merges</param>
/// <param name="options">The post-processing mode</param>
/// <param name="providers">The app's cloud providers, for the address a recording would go to</param>
public sealed class SharedSpeechGate(
    LocalSpeechTarget target,
    SpeechCloudConsents consents,
    ISpeechCorrectionModelResolver correction,
    ISpeechPostProcessModelResolver postProcess,
    IOptions<CogiArtCommonOptions> options,
    ICloudSpeechProviderSource providers)
{
    private const char KeySeparator = '\n';

    /// <param name="shared">What the source offers</param>
    /// <param name="own">The app's own row; null when nothing was chosen here</param>
    /// <param name="cancellationToken">Cancels the reads</param>
    public async Task<SharedSpeechVerdict> ApplyAsync(
        SharedSpeechSettings shared, SpeechSetting? own, CancellationToken cancellationToken)
    {
        if (shared.Engine == SpeechEngine.None)
        {
            return new SharedSpeechVerdict(shared, [], []);
        }

        var agreed = await consents.ReadAsync(cancellationToken);
        var applies = shared;
        var questions = new List<SpeechCloudQuestion>();
        var given = new List<SpeechCloudQuestion>();
        if (await RecognitionAsync(shared.RecognitionModel, cancellationToken) is { } recognition
            && !Agreed(agreed, recognition, questions, given))
        {
            var mine = target.Resolve(own);
            // The own choice stands in only where it needs no permission itself: the same provider nobody agreed to leaves speech off.
            var mineWaits = (await OwnAsync(own, cancellationToken))?.Questions is { Count: > 0 };
            applies = applies with { Engine = mineWaits ? SpeechEngine.None : mine.Engine, RecognitionModel = mine.RecognitionModel };
        }

        if (shared.AiCorrection && await CorrectionServiceAsync(cancellationToken) is { } service
            && !Agreed(agreed, new SpeechCloudQuestion(SpeechCloudKinds.Correction, service.Name, service.Host), questions, given))
        {
            applies = applies with { AiCorrection = false };
        }

        return new SharedSpeechVerdict(applies, questions, given);
    }

    /// <summary>The app's own cloud recognition: agreed to for the provider at the host it had when it was chosen.</summary>
    /// <returns>Null when nothing own goes to a cloud service or the app keeps no consents</returns>
    public async Task<SpeechCloudVerdict?> OwnAsync(SpeechSetting? own, CancellationToken cancellationToken)
    {
        if (!consents.CanKeep)
        {
            return null;
        }

        var settings = target.Resolve(own);
        if (settings.Engine == SpeechEngine.None || await RecognitionAsync(settings.RecognitionModel, cancellationToken) is not { } question)
        {
            return null;
        }

        return (await consents.ReadAsync(cancellationToken)).Contains(Key(question))
            ? new SpeechCloudVerdict([], [question])
            : new SpeechCloudVerdict([question], []);
    }

    /// <returns>What choosing this model agrees to, with the host a recording would go to now; null for a local model and where the app
    /// keeps no consents</returns>
    public async Task<SpeechCloudQuestion?> QuestionOfAsync(string recognitionModel, CancellationToken cancellationToken) =>
        consents.CanKeep ? await RecognitionAsync(recognitionModel, cancellationToken) : null;

    /// <returns>Where a recording of this model would go now, whether or not the app keeps consents; only for showing</returns>
    public Task<SpeechCloudQuestion?> RecipientOfAsync(string recognitionModel, CancellationToken cancellationToken) =>
        RecognitionAsync(recognitionModel, cancellationToken);

    public async Task<bool> IsAgreedAsync(SpeechCloudQuestion question, CancellationToken cancellationToken) =>
        (await consents.ReadAsync(cancellationToken)).Contains(Key(question));

    /// <summary>True for a local model and for a cloud one whose provider at its present host the owner agreed to.</summary>
    public async Task<bool> IsAllowedAsync(string recognitionModel, CancellationToken cancellationToken) =>
        CloudSpeechModels.Find(recognitionModel) is null
        || (await RecognitionAsync(recognitionModel, cancellationToken) is { } question
            && (await consents.ReadAsync(cancellationToken)).Contains(Key(question)));

    /// <summary>Records the host of a recognition model the owner chose; nothing for a local one.</summary>
    public async Task RememberAsync(string recognitionModel, CancellationToken cancellationToken)
    {
        if (consents.CanKeep && await RecognitionAsync(recognitionModel, cancellationToken) is { } question)
        {
            await consents.AddAsync(Key(question), cancellationToken);
        }
    }

    public Task AgreeAsync(SpeechCloudQuestion answer, CancellationToken cancellationToken) =>
        consents.AddAsync(Key(answer), cancellationToken);

    /// <summary>Records the owner's agreement, only to a service that is being asked about.</summary>
    /// <returns>False when nothing of this kind, name and host is waiting</returns>
    public async Task<bool> ConsentAsync(
        SpeechCloudQuestion answer, SharedSpeechSettings shared, SpeechSetting? own, CancellationToken cancellationToken)
    {
        if (!(await ApplyAsync(shared, own, cancellationToken)).Questions.Contains(answer))
        {
            return false;
        }

        await consents.AddAsync(Key(answer), cancellationToken);
        return true;
    }

    /// <summary>Takes an agreement back; the service is asked about again.</summary>
    /// <returns>False when it was not agreed to</returns>
    public Task<bool> WithdrawAsync(SpeechCloudQuestion answer, CancellationToken cancellationToken) =>
        consents.RemoveAsync(Key(answer), cancellationToken);

    private static bool Agreed(
        IReadOnlySet<string> agreed, SpeechCloudQuestion question, List<SpeechCloudQuestion> questions, List<SpeechCloudQuestion> given)
    {
        var yes = agreed.Contains(Key(question));
        (yes ? given : questions).Add(question);
        return yes;
    }

    private static string Key(SpeechCloudQuestion question) =>
        string.Join(KeySeparator, question.Kind, question.Service, question.Host);

    // Without a client nothing can be sent; the question comes as soon as there is an address to name.
    private async Task<SpeechCloudQuestion?> RecognitionAsync(string recognitionModel, CancellationToken cancellationToken)
    {
        if (CloudSpeechModels.Find(recognitionModel) is not { } cloud)
        {
            return null;
        }

        using var client = await providers.CreateClientAsync(cloud.ProviderId, cancellationToken);
        return client?.BaseAddress is { } address
            ? new SpeechCloudQuestion(SpeechCloudKinds.Recognition, cloud.ServiceName, KcDisplayHost.Of(address))
            : null;
    }

    internal async Task<bool> CorrectsOutsideAsync(CancellationToken cancellationToken) =>
        await CorrectionServiceAsync(cancellationToken) is not null;

    private async Task<SpeechCloudService?> CorrectionServiceAsync(CancellationToken cancellationToken)
    {
        var model = options.Value.Speech.PostProcessing == SpeechPostProcessingMode.Merged
            ? await postProcess.ResolveAsync(cancellationToken)
            : await correction.ResolveAsync(cancellationToken);
        return model?.CloudService;
    }
}
