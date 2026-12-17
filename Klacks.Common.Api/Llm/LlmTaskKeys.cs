// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Common.Api.Llm;

/// <summary>
/// The task key the library itself knows (the default speech correction uses it when the app declares it) and the shape every task
/// key must have.
/// </summary>
public static class LlmTaskKeys
{
    public const string SpeechCorrection = "speech-correction";

    public const string KeyPattern = @"^[a-z0-9]+(-[a-z0-9]+)*\z";

    public const int MaxKeyLength = 50;
}