// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Hosting;

/// <summary>The answer of <see cref="KcFrameSignal"/>.</summary>
/// <param name="WriteRules">The version of the rules for writing routes</param>
public sealed record KcFrameSignalAnswer(int WriteRules);
