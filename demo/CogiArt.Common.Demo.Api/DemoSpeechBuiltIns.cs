// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Glossary;

namespace CogiArt.Common.Demo.Api;

/// <summary>
/// The demo's built-in name list: two invented names with the ways the fake speech service "mishears" them. The fake service puts
/// the first mishearing of <see cref="Mirabelle"/> into every demo sentence, so the name list visibly corrects it.
/// </summary>
public static class DemoSpeechBuiltIns
{
    public const string Mirabelle = "Mirabelle";
    public const string MirabelleMishearing = "mira bell";
    public const string Talwind = "Talwind";

    public static IReadOnlyList<SpeechGlossaryRule> All { get; } =
    [
        new SpeechGlossaryRule(Mirabelle, [MirabelleMishearing, "mirabel"]),
        new SpeechGlossaryRule(Talwind, ["tal wind", "tahlwind"]),
    ];
}
