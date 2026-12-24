// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// What the pairing says about providers of the source this app already holds as its own: they are not replaced, and where the owner
/// agrees to it. In all four languages, as in <see cref="AppLinkKeptProvidersTexts"/>. The names of the card and its buttons are those
/// of the UI catalogue (<c>app-link.source.title</c>, <c>show-preview</c> and <c>apply</c>).
/// </summary>
public static class AppLinkWaitingProvidersTexts
{
    public const string English = "These AI providers of {0} wait for the owner's consent: {1}. They are already entered here; the own entries stay in use with their keys. To replace them, open the card «Settings from another app» in the AI settings, choose «Show preview» and confirm with «Use these».";
    public const string German = "Diese KI-Anbieter von {0} warten auf die Zustimmung des Besitzers: {1}. Sie sind hier schon eingetragen; die eigenen Einträge bleiben samt Schlüssel in Gebrauch. Zum Ersetzen in den KI-Einstellungen die Karte «Einstellungen von einer anderen App» öffnen, «Vorschau ansehen» wählen und mit «Diese übernehmen» bestätigen.";
    public const string French = "Ces fournisseurs d’IA de {0} attendent l’accord du propriétaire : {1}. Ils sont déjà saisis ici ; les entrées propres restent utilisées avec leurs clés. Pour les remplacer, ouvrez la carte « Réglages d'une autre application » dans les réglages IA, choisissez « Voir l'aperçu » et confirmez avec « Utiliser ceux-ci ».";
    public const string Italian = "Questi fornitori di IA di {0} attendono il consenso del proprietario: {1}. Sono già inseriti qui; le voci proprie restano in uso con le loro chiavi. Per sostituirle, apri la scheda «Impostazioni da un'altra app» nelle impostazioni IA, scegli «Mostra anteprima» e conferma con «Usa questi».";
    private const string NameSeparator = ", ";
    private static readonly string[] Sentences = [English, German, French, Italian];

    /// <param name="sourceName">The name of the source</param>
    /// <param name="providerNames">The names of the providers that wait</param>
    public static IEnumerable<string> InAllLanguages(string sourceName, IReadOnlyList<string> providerNames) =>
        Sentences.Select(sentence =>
            string.Format(CultureInfo.InvariantCulture, sentence, sourceName, string.Join(NameSeparator, providerNames)));
}
