// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Status;

/// <summary>
/// Why the last installation of a model failed. <c>ServiceError</c>: the speech service could not load it (its
/// <c>download_failed</c>: source not reachable, wrong checksum of the archive, no space; or another 5xx, 408 or 429);
/// <c>Unreachable</c>: the service did not answer; <c>NeedsAdminKey</c>: the service wants its admin key; <c>Refused</c> and
/// <c>UnknownModel</c>: the service refused the request or does not know the model.
/// </summary>
public enum SpeechModelInstallFailure
{
    ServiceError = 0,
    Unreachable = 1,
    NeedsAdminKey = 2,
    Refused = 3,
    UnknownModel = 4,
}
