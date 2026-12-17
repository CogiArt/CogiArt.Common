// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Speech.Install;

/// <summary>
/// How one installation call to the local speech service ended. <c>Installed</c>: the service has the model (it was there already or
/// is installed now); <c>InProgress</c>: the service says the model is being installed right now (another app on the same service may
/// have started it), so it is looked at again soon and nothing failed; <c>NotAllowed</c>: the key does not open the installation (a
/// client key of a shared service; only its admin key installs); <c>UnknownModel</c>: the service does not know the id;
/// <c>Refused</c>: any other error status; <c>Unreachable</c>: no answer or no answer within the limit.
/// </summary>
public enum SpeechModelInstallOutcome
{
    Installed = 0,
    InProgress = 1,
    NotAllowed = 2,
    UnknownModel = 3,
    Refused = 4,
    Unreachable = 5,
}
