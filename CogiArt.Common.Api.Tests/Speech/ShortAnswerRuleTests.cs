// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Transcription;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// A one-word German answer the model wrote in English becomes the German word; sentences and other languages stay as they are.
/// </summary>
[TestFixture]
public class ShortAnswerRuleTests
{
    [TestCase("Yeah.", "Ja.")]
    [TestCase("yeah", "Ja")]
    [TestCase("Yep.", "Ja.")]
    [TestCase("Nine", "Nein")]
    [TestCase("Good.", "Gut.")]
    [TestCase("Hello?", "Hallo?")]
    public void A_single_word_becomes_the_german_answer(string heard, string expected) =>
        ShortAnswerRule.Apply(heard, "de").ShouldBe(expected);

    [TestCase("Yeah, das passt.", "de")]
    [TestCase("Thank you.", "de")]
    [TestCase("Okay.", "de")]
    [TestCase("", "de")]
    [TestCase("Yeah.", "en")]
    [TestCase("Nine.", "fr")]
    public void Everything_else_stays_as_it_is(string heard, string language) =>
        ShortAnswerRule.Apply(heard, language).ShouldBe(heard);
}
