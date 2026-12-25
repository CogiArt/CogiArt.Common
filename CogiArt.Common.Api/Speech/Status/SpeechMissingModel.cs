// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Status;

/// <summary>A model the app needs and the speech service does not list.</summary>
/// <param name="Id">The model id</param>
/// <param name="SizeBytes">The size of the download</param>
/// <param name="Source">Where the speech service downloads it from</param>
/// <param name="Licence">The licence of the model</param>
/// <param name="State">Whether it is missing, loading or failed</param>
/// <param name="Failure">Why the last attempt failed; null unless the state is <c>Failed</c></param>
public sealed record SpeechMissingModel(
    string Id, long SizeBytes, string Source, string Licence, SpeechMissingModelState State, SpeechModelInstallFailure? Failure);
