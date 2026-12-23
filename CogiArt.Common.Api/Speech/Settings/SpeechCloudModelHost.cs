// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Speech.Settings;

/// <param name="Model">A usable cloud recognition model</param>
/// <param name="Host">The host a recording of it would go to now; the owner is shown it and sends it back with the choice</param>
public sealed record SpeechCloudModelHost(string Model, string Host);
