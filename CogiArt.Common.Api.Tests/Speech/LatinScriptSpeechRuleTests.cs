// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Transcription;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// A text spoken in a language written in Latin script never keeps Cyrillic or Greek letters; Latin text and other languages
/// stay as they are.
/// </summary>
[TestFixture]
public class LatinScriptSpeechRuleTests
{
    [TestCase("Я.", "de", "Ja.")]
    [TestCase("я", "de", "ja")]
    [TestCase("Стоп.", "de", "Stopp.")]
    [TestCase("Что?", "de", "Chto?")]
    [TestCase("Я.", "en", "Ya.")]
    [TestCase("Стоп", "fr", "Stop")]
    public void A_cyrillic_answer_is_written_in_latin_letters(string heard, string language, string expected) =>
        LatinScriptSpeechRule.Apply(heard, language).ShouldBe(expected);

    [Test]
    public void Only_the_foreign_words_of_a_mixed_text_change() =>
        LatinScriptSpeechRule.Apply("Я, das passt für Zürich – стоп!", "de").ShouldBe("Ja, das passt für Zürich – stopp!");

    [TestCase("Ναι.", "Nai.")]
    [TestCase("Καλημέρα", "Kalimera")]
    [TestCase("ἀγορά", "agora")]
    public void A_greek_text_is_written_in_latin_letters_without_its_accents(string heard, string expected) =>
        LatinScriptSpeechRule.Apply(heard, "it").ShouldBe(expected);

    [TestCase("Yeah. Grüezi, ça va très bien: naïve Äpfel, Straße, łódź 😀", "de")]
    [TestCase("Déjà vu à côté – São Paulo", "fr")]
    [TestCase("", "de")]
    public void A_latin_text_stays_character_for_character(string heard, string language) =>
        LatinScriptSpeechRule.Apply(heard, language).ShouldBe(heard);

    [TestCase("Я.", "ru")]
    [TestCase("Ναι.", "el")]
    [TestCase("Я.", "bg")]
    [TestCase("Я.", "xx")]
    public void A_language_not_known_to_write_latin_stays_as_it_is(string heard, string language) =>
        LatinScriptSpeechRule.Apply(heard, language).ShouldBe(heard);

    [TestCase('\u0370', '\u03FF')]
    [TestCase('\u0400', '\u052F')]
    [TestCase('\u1F00', '\u1FFF')]
    public void No_letter_of_the_cyrillic_and_greek_blocks_is_left(char first, char last)
    {
        var letters = new string(Enumerable.Range(first, last - first + 1).Select(code => (char)code).Where(char.IsLetter).ToArray());

        var written = LatinScriptSpeechRule.Apply(letters, "de");

        written.Where(character => char.IsLetter(character) && (character is >= '\u0370' and <= '\u052F' or >= '\u1F00' and <= '\u1FFF'))
            .ShouldBeEmpty();
    }
}
