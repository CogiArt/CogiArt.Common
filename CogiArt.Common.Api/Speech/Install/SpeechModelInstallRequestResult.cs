// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Install;

/// <summary>How the owner's request to install models was taken.</summary>
public enum SpeechModelInstallRequestResult
{
    Accepted = 0,
    NotAvailable = 1,
    UnknownModel = 2,
}
