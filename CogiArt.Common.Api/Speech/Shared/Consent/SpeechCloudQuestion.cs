// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Shared.Consent;

/// <summary>A cloud service the owner has not yet agreed to in this app.</summary>
/// <param name="Kind">One of <see cref="SpeechCloudKinds"/></param>
/// <param name="Service">The name of the service</param>
public sealed record SpeechCloudQuestion(string Kind, string Service);
