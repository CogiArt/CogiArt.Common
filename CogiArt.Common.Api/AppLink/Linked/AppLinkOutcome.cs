// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The result of an owner action on the link.</summary>
public enum AppLinkOutcome
{
    Done,
    CodeNotValid,
    CodeRefused,
    SourceUnreachable,
    SourceAnswerNotValid,
    AlreadyConnected,
    NotConnected,
    PreviewOutdated,
    Busy,
    ApplyFailed,
    OwnProviders,
    NothingChosen,
}
