// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Demo.Api.FakeStt;

/// <summary>
/// The values of <c>Demo:Speech:VoiceMode</c>: <see cref="Ok"/> (default) lists the voice and answers every sentence with
/// <see cref="DemoWav"/>, <see cref="Busy"/> answers 429 with <c>Retry-After: </c><see cref="BusyRetryAfterSeconds"/> like a full speech
/// gate, and <see cref="Missing"/> does not list the voice and answers 503 <c>model_not_installed</c>, like a service without it.
/// </summary>
public static class DemoVoiceMode
{
    public const string Ok = "ok";
    public const string Busy = "busy";
    public const string Missing = "missing";
    public const int BusyRetryAfterSeconds = 5;
}
