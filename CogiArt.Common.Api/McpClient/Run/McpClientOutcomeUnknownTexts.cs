// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace CogiArt.Common.Api.McpClient.Run;

/// <summary>
/// The fixed notice of <see cref="McpClientCallOutcome.OutcomeUnknown"/> in the library's four languages, for the app to hand its model
/// or show its owner: the call may have been carried out, it must not be repeated, the owner should check in the other app. The only
/// parameter is the connection's name as the owner gave it; no text of the remote server is ever part of it. The UI catalogue carries the
/// owner-facing form under <c>mcp-client.call.outcome-unknown</c> with the parameter <c>{{app}}</c>.
/// </summary>
public static class McpClientOutcomeUnknownTexts
{
    public const string English = "The call to {0} may have been carried out, but its result is unknown. Do not retry it; ask the owner to check in {0}.";
    public const string German = "Der Aufruf an {0} wurde möglicherweise ausgeführt, sein Ergebnis ist unbekannt. Nicht wiederholen; bitte den Besitzer, in {0} nachzusehen.";
    public const string French = "L'appel à {0} a peut-être été exécuté, mais son résultat est inconnu. Ne le relancez pas ; demandez au propriétaire de vérifier dans {0}.";
    public const string Italian = "La chiamata a {0} potrebbe essere stata eseguita, ma il suo esito è sconosciuto. Non ripeterla; chiedi al proprietario di verificare in {0}.";

    private const string GermanCode = "de";
    private const string FrenchCode = "fr";
    private const string ItalianCode = "it";
    private static readonly char[] CultureSeparators = ['-', '_'];

    /// <param name="connectionName">The connection's name</param>
    /// <param name="language">A two-letter language code or a culture name (de, fr-CH, ...); any other or none gives English</param>
    public static string For(string connectionName, string? language = null) =>
        string.Format(CultureInfo.InvariantCulture, Template(language), connectionName);

    private static string Template(string? language) => Primary(language) switch
    {
        GermanCode => German,
        FrenchCode => French,
        ItalianCode => Italian,
        _ => English,
    };

    private static string? Primary(string? language) =>
        language is null ? null : language.Split(CultureSeparators)[0].Trim().ToLowerInvariant();
}