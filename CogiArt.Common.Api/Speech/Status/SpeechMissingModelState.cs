// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Status;

/// <summary>Where a missing model stands.</summary>
public enum SpeechMissingModelState
{
    Missing = 0,
    Installing = 1,
    Failed = 2,
}
