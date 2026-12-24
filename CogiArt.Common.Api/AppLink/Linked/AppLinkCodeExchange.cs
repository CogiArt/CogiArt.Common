// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Text;

namespace CogiArt.Common.Api.AppLink.Linked;

/// <summary>The exchange of a code, the same for a connect on the web page and for a pairing by root.</summary>
internal static class AppLinkCodeExchange
{
    /// <returns>Null for a code that cannot be used here: the server mode takes https only</returns>
    internal static AppLinkCode? Read(string codeText, bool serverMode)
    {
        var code = AppLinkCode.Parse(codeText);
        return code is null || (serverMode
            && !code.Address.StartsWith(Uri.UriSchemeHttps + Uri.SchemeDelimiter, StringComparison.Ordinal))
            ? null
            : code;
    }

    internal static Task<AppLinkExchangeResult> RunAsync(
        AppLinkSourceClient client, AppLinkCode code, CogiArtCommonOptions options, bool pairing,
        CancellationToken cancellationToken) =>
        client.ExchangeAsync(
            code, TextSanitizer.CleanName(options.AppLink.AppName, AppLinkLimits.NameLength),
            options.AppLink.ReturnOriginFor(options.Hosting), pairing, cancellationToken);

    internal static AppLinkOutcome OutcomeOf(AppLinkProblem problem) => problem switch
    {
        AppLinkProblem.Refused => AppLinkOutcome.CodeRefused,
        AppLinkProblem.Unreachable => AppLinkOutcome.SourceUnreachable,
        _ => AppLinkOutcome.SourceAnswerNotValid,
    };
}
