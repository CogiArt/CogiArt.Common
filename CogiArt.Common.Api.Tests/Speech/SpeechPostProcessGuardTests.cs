// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.PostProcess;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The guard of the merged post-processing (smoothing and correction in one call) takes an answer that only dropped the fillers of the
/// language, fixed a misheard name or both, in all four languages and also in a short text; it refuses an answer that dropped or added
/// a negation, changed a number, or answered instead of returning the transcript. A word that is a filler in another language only
/// is not dropped for free.
/// </summary>
[TestFixture]
public class SpeechPostProcessGuardTests
{
    [TestCase("de", "Ich äh komme morgen nicht ins Büro", "Ich komme morgen nicht ins Büro.")]
    [TestCase("de", "ähm ja", "Ja.")]
    [TestCase("de", "Frag ähm Quen nach dem Stand der Notizen", "Frag Qwen nach dem Stand der Notizen.")]
    [TestCase("en", "So um I think uh we should not go", "So I think we should not go.")]
    [TestCase("fr", "euh je ne viens pas demain", "Je ne viens pas demain.")]
    [TestCase("it", "ehm non vengo domani", "Non vengo domani.")]
    public void Dropped_fillers_and_a_fixed_name_pass(string language, string recognised, string answer)
    {
        SpeechPostProcessGuard.Accept(recognised, answer, language, ["Qwen"]).ShouldBeTrue();
    }

    [TestCase("de", "Ich komme morgen nicht ins Büro", "Ich komme morgen ins Büro.")]
    [TestCase("de", "Wir treffen uns um 15 Uhr im Büro", "Wir treffen uns um 50 Uhr im Büro.")]
    [TestCase("de", "äh wie geht es dir", "Mir geht es gut, danke der Nachfrage. Und wie geht es dir heute so?")]
    [TestCase("en", "um I do not agree with that plan", "I agree with that plan.")]
    public void A_changed_meaning_is_refused(string language, string recognised, string answer)
    {
        SpeechPostProcessGuard.Accept(recognised, answer, language, []).ShouldBeFalse();
    }

    [Test]
    public void A_filler_of_another_language_is_not_dropped_for_free_in_a_short_text()
    {
        SpeechPostProcessGuard.Accept("euh ja", "Ja.", "de", []).ShouldBeFalse();
    }
}
