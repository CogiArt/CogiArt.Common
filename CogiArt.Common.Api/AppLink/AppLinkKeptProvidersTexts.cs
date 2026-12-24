// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// What the pairing says when no AI provider of the source was taken over yet and the earlier copies stay in use. A command knows no
/// language of its owner, so it says it in all four languages of the library. The UI catalogue carries the same sentences under
/// <c>app-link.source.kept-until-shared</c>.
/// </summary>
public static class AppLinkKeptProvidersTexts
{
    public const string English = "This app has not taken over an AI provider from {0} over this connection yet. The following stay in use here, with their keys: {1}. As soon as it takes one over, the providers of {0} replace them.";
    public const string German = "Diese App hat über diese Verbindung noch keinen KI-Anbieter von {0} übernommen. Weiter in Gebrauch bleiben hier, samt Schlüssel: {1}. Sobald sie einen übernimmt, ersetzen die Anbieter von {0} sie.";
    public const string French = "Cette application n’a encore repris aucun fournisseur d’IA de {0} par cette connexion. Restent utilisés ici, avec leurs clés : {1}. Dès qu’elle en reprend un, les fournisseurs de {0} les remplacent.";
    public const string Italian = "Questa app non ha ancora ripreso alcun fornitore di IA da {0} tramite questo collegamento. Restano in uso qui, con le loro chiavi: {1}. Appena ne riprende uno, i fornitori di {0} li sostituiscono.";
    private const string NameSeparator = ", ";
    private static readonly string[] Sentences = [English, German, French, Italian];

    /// <param name="sourceName">The name of the source</param>
    /// <param name="providerNames">The names of the providers that stay</param>
    public static IEnumerable<string> InAllLanguages(string sourceName, IReadOnlyList<string> providerNames) =>
        Sentences.Select(sentence =>
            string.Format(CultureInfo.InvariantCulture, sentence, sourceName, string.Join(NameSeparator, providerNames)));
}
