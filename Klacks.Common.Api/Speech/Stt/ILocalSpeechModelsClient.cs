// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Speech.Stt;

/// <summary>
/// Asks the local speech service (Klacks.Stt) which models it has (implemented by <see cref="LocalSttClient"/>). Never throws for a failure of the service or the network. It
/// cannot install a model.
/// </summary>
public interface ILocalSpeechModelsClient
{
    /// <summary>
    /// Reads the ids of the installed models from <c>v1/models</c> below the service address.
    /// </summary>
    /// <param name="serviceUrl">Normalised address of the service, with a trailing slash</param>
    /// <returns>The installed ids; null when the service did not answer or answered something unusable</returns>
    Task<IReadOnlySet<string>?> ListInstalledAsync(string serviceUrl, CancellationToken cancellationToken);
}
