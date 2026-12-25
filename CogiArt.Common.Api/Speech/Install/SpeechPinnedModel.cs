// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Install;

/// <summary>The pinned archive of a model.</summary>
/// <param name="SizeBytes">The size of the archive</param>
/// <param name="Source">Where the speech service downloads it from</param>
/// <param name="Licence">The licence of the model</param>
internal sealed record SpeechPinnedModel(long SizeBytes, string Source, string Licence);
