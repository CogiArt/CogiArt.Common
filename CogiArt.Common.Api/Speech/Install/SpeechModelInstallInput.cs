// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Install;

/// <summary>The owner's request to install models.</summary>
/// <param name="ModelIds">Ids of the models the status shows as missing; never an address</param>
public sealed record SpeechModelInstallInput(IReadOnlyList<string>? ModelIds);
