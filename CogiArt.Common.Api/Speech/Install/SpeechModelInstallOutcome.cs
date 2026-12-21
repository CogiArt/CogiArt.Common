// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Install;

/// <summary>
/// How one installation call to the local speech service ended. <c>Installed</c>: the service has the model (it was there already or
/// is installed now); <c>InProgress</c>: the service says the model is being installed right now (another app on the same service may
/// have started it), so it is looked at again soon and nothing failed; <c>NotAllowed</c>: 401/403, the installation key (or, without
/// one, the keyless installation) does not open the installation (only the admin key of a service with keys installs);
/// <c>UnknownModel</c>: the service does not know the id;
/// <c>Refused</c>: any other status that is no success (a redirect or another 4xx; not tried again until a settings change);
/// <c>Unreachable</c>: no answer or no answer within the limit; <c>ServiceError</c>: a 5xx, 408 or 429 (tried again with a growing wait, at least the <c>Retry-After</c> of the answer).
/// </summary>
public enum SpeechModelInstallOutcome
{
    Installed = 0,
    InProgress = 1,
    NotAllowed = 2,
    UnknownModel = 3,
    Refused = 4,
    Unreachable = 5,
    ServiceError = 6,
}
