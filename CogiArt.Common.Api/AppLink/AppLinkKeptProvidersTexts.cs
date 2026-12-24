// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// What the pairing says when the source has shared no active AI provider yet and the earlier copies stay in use. A command knows no
/// language of its owner, so it says it in all four languages of the library. The UI catalogue carries the same sentences under
/// <c>app-link.source.kept-until-shared</c>.
/// </summary>
public static class AppLinkKeptProvidersTexts
{
    public const string English = "{0} has not shared an active AI provider over this connection yet. These stay in use here, with their keys: {1}. As soon as {0} shares one, its providers replace them.";
    public const string German = "{0} hat über diese Verbindung noch keinen aktiven KI-Anbieter geteilt. Diese bleiben hier samt Schlüssel in Gebrauch: {1}. Sobald {0} einen teilt, ersetzen dessen Anbieter sie.";
    public const string French = "{0} n’a encore partagé aucun fournisseur d’IA actif par cette connexion. Ceux-ci restent utilisés ici, avec leurs clés : {1}. Dès que {0} en partage un, ses fournisseurs les remplacent.";
    public const string Italian = "{0} non ha ancora condiviso alcun fornitore di IA attivo tramite questo collegamento. Questi restano in uso qui, con le loro chiavi: {1}. Appena {0} ne condivide uno, i suoi fornitori li sostituiscono.";
    private const string NameSeparator = ", ";
    private static readonly string[] Sentences = [English, German, French, Italian];

    /// <param name="sourceName">The name of the source</param>
    /// <param name="providerNames">The names of the providers that stay</param>
    public static IEnumerable<string> InAllLanguages(string sourceName, IReadOnlyList<string> providerNames) =>
        Sentences.Select(sentence =>
            string.Format(CultureInfo.InvariantCulture, sentence, sourceName, string.Join(NameSeparator, providerNames)));
}
