// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Correction;

/// <summary>A cloud service text would go to, as the owner knows it.</summary>
/// <param name="Name">The provider's name</param>
/// <param name="Host">The host of its stored address; empty when the app does not know it</param>
public sealed record SpeechCloudService(string Name, string Host = "");
