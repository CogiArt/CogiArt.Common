// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Common.Api.AppLink.Linked;

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// What the pairing says while the app keeps its own default model and the owner has not said whether the source's replaces it. In all
/// four languages, as in <see cref="AppLinkKeptProvidersTexts"/>. The names of the card and its buttons are those of the UI catalogue
/// (<c>app-link.source.title</c>, <c>default-adopt</c>, and <c>default-keep</c> or, while the own model cannot be used,
/// <c>default-choose</c>).
/// </summary>
public static class AppLinkDefaultQuestionTexts
{
    public const string English = "The default model here stays «{1}». The one of {0} is «{2}» ({3}). The owner decides on the card «Settings from another app» in the AI settings: «Use it» or «Keep the current one».";
    public const string German = "Das Standardmodell bleibt hier «{1}». Das von {0} ist «{2}» ({3}). Der Besitzer entscheidet in den KI-Einstellungen auf der Karte «Einstellungen von einer anderen App»: «Übernehmen» oder «Bisheriges behalten».";
    public const string French = "Le modèle par défaut reste ici « {1} ». Celui de {0} est «{2}» ({3}). Le propriétaire décide dans les réglages IA, sur la carte « Réglages d'une autre application » : « L’utiliser » ou « Garder l’actuel ».";
    public const string Italian = "Il modello predefinito qui resta «{1}». Quello di {0} è «{2}» ({3}). Il proprietario decide nelle impostazioni IA, sulla scheda «Impostazioni da un'altra app»: «Usalo» o «Tieni quello attuale».";
    public const string EnglishOff = "The default model here stays «{1}», which cannot be used at the moment; until the owner decides, no other takes its place. The one of {0} is «{2}» ({3}). The owner decides on the card «Settings from another app» in the AI settings: «Use it» or «Choose myself».";
    public const string GermanOff = "Das Standardmodell bleibt hier «{1}», es lässt sich zurzeit nicht nutzen; bis zum Entscheid des Besitzers springt kein anderes ein. Das von {0} ist «{2}» ({3}). Der Besitzer entscheidet in den KI-Einstellungen auf der Karte «Einstellungen von einer anderen App»: «Übernehmen» oder «Selbst wählen».";
    public const string FrenchOff = "Le modèle par défaut reste ici « {1} », qui n’est pas utilisable pour le moment ; aucun autre ne le remplace avant la décision du propriétaire. Celui de {0} est «{2}» ({3}). Le propriétaire décide dans les réglages IA, sur la carte « Réglages d'une autre application » : « L’utiliser » ou « Choisir moi-même ».";
    public const string ItalianOff = "Il modello predefinito qui resta «{1}», che al momento non è utilizzabile; finché il proprietario non decide, nessun altro lo sostituisce. Quello di {0} è «{2}» ({3}). Il proprietario decide nelle impostazioni IA, sulla scheda «Impostazioni da un'altra app»: «Usalo» o «Scelgo io».";
    private const string PartSeparator = ", ";
    private static readonly string[] Sentences = [English, German, French, Italian];
    private static readonly string[] SentencesOff = [EnglishOff, GermanOff, FrenchOff, ItalianOff];

    /// <param name="sourceName">The name of the source</param>
    /// <param name="question">The open question</param>
    public static IEnumerable<string> InAllLanguages(string sourceName, AppLinkDefaultQuestion question)
    {
        var service = string.Join(PartSeparator, new[] { question.Provider, question.Host }.Where(part => part.Length > 0));
        return (question.OwnOff ? SentencesOff : Sentences).Select(sentence =>
            string.Format(CultureInfo.InvariantCulture, sentence, sourceName, question.OwnName, question.Name, service));
    }
}
