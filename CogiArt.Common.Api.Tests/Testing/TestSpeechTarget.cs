// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Tests.Testing;

/// <summary>
/// Builds the <see cref="LocalSpeechTarget"/> of a service test from a configured address.
/// </summary>
internal static class TestSpeechTarget
{
    internal const string LocalAddress = "http://127.0.0.1:5095/";
    internal const string RemoteAddress = "https://stt.example.org/";

    internal static LocalSpeechTarget Create(string address = LocalAddress) => new(Options(new KcSpeechOptions { LocalSttUrl = address }));

    internal static LocalSpeechTarget WithoutLocalStt() =>
        new(Options(new KcSpeechOptions { LocalSttUrl = LocalAddress, LocalSttAvailable = false }));

    internal static IOptions<CogiArtCommonOptions> Options(KcSpeechOptions speech) =>
        Microsoft.Extensions.Options.Options.Create(new CogiArtCommonOptions { Speech = speech });
}
