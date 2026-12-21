// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Install;

namespace CogiArt.Common.Api.Speech.Stt;

/// <summary>
/// Asks the local speech service (Klacks.Stt) which models it has and installs a missing one (implemented by <see cref="LocalSttClient"/>).
/// Never throws for a failure of the service or the network. It never uninstalls a model and never changes anything global of the
/// service.
/// </summary>
public interface ILocalSpeechModelsClient
{
    /// <summary>
    /// Reads the ids of the installed models from <c>v1/models</c> below the service address.
    /// </summary>
    /// <param name="serviceUrl">Normalised address of the service, with a trailing slash</param>
    /// <returns>The installed ids; null when the service did not answer or answered something unusable</returns>
    Task<IReadOnlySet<string>?> ListInstalledAsync(string serviceUrl, CancellationToken cancellationToken);

    /// <summary>
    /// Asks the service to install one model: <c>POST v1/models/{id}</c> below the service address, without a body. The service answers
    /// only when the model is there (idempotent: a model it has already answers at once).
    /// </summary>
    /// <param name="serviceUrl">Normalised address of the service, with a trailing slash</param>
    /// <param name="modelId">The id of the model, as the service names it</param>
    /// <returns>How the call ended</returns>
    Task<SpeechModelInstallOutcome> InstallAsync(string serviceUrl, string modelId, CancellationToken cancellationToken);
}
