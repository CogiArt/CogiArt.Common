// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Correction;

/// <summary>
/// One model call of the AI correction, prepared by the app: it decides whether the text is masked on the way to the model and restores
/// the answer before the library sees it. The app switches the thinking of the model off and asks without streaming.
/// </summary>
public interface ISpeechCorrectionModel
{
    /// <summary>The id of the model, for the duration log.</summary>
    string ModelId { get; }

    /// <summary>
    /// The name of the service when the text leaves this machine or network for it, masked or not; null when it stays. A model that
    /// does not say counts as such a service.
    /// </summary>
    SpeechCloudService? CloudService => new(ModelId);

    /// <summary>True when the text is masked on its way to the model (a cloud model); then no name of the name source goes along.</summary>
    bool MasksText { get; }

    /// <summary>The text as it may reach the model.</summary>
    /// <param name="text">The text after the name list</param>
    string Mask(string text);

    /// <summary>True when a term of the name list may go to the model as it is.</summary>
    /// <param name="term">One term</param>
    bool MayCarry(string term);

    /// <summary>True when the restored answer still holds a trace of the masking, so it is not used.</summary>
    /// <param name="answer">The restored answer</param>
    bool HasLeftover(string answer);

    /// <summary>Calls the model once; the content of the answer comes back restored.</summary>
    /// <param name="request">The system text, the message, the temperature and the most output tokens</param>
    /// <param name="cancellationToken">Cancels the call; set at the time limit of the step</param>
    Task<SpeechCorrectionAnswer> CompleteAsync(SpeechCorrectionRequest request, CancellationToken cancellationToken);
}
