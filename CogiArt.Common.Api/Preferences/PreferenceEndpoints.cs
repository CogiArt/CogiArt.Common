// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CogiArt.Common.Api.Preferences;

/// <summary>
/// Maps the preferences area: GET answers the theme and the UI language (null while one was not stored yet); PUT …/theme and
/// PUT …/language each change their own value (204; 400 with the field key for a value outside the lists). The library sets no policy:
/// the app's callback attaches its own to each endpoint by its <see cref="KcEndpointKind"/>.
/// </summary>
public static class PreferenceEndpoints
{
    public static IEndpointRouteBuilder MapCogiArtCommonPreferences(
        this IEndpointRouteBuilder routes,
        Action<IEndpointConventionBuilder, KcEndpointKind> configure)
    {
        configure = KcOwnerEndpoints.Marked(configure);
        configure(
            routes.MapGet(PreferenceRoutes.Preferences, (OwnerPreferenceService service, CancellationToken cancellationToken) =>
                service.GetAsync(cancellationToken)).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Read);

        configure(
            routes.MapPut(PreferenceRoutes.Theme, async (OwnerThemeInput input, OwnerPreferenceService service, CancellationToken cancellationToken) =>
                await service.UpdateThemeAsync(input, cancellationToken)
                    ? Results.NoContent()
                    : Refused(OwnerPreferenceErrorTexts.ThemeKey, OwnerPreferenceErrorTexts.ThemeNotAllowed)).WithWriteKind(KcWriteKind.Ordinary).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Write);

        configure(
            routes.MapPut(PreferenceRoutes.Language, async (OwnerUiLanguageInput input, OwnerPreferenceService service, CancellationToken cancellationToken) =>
                await service.UpdateUiLanguageAsync(input, cancellationToken)
                    ? Results.NoContent()
                    : Refused(OwnerPreferenceErrorTexts.LanguageKey, OwnerPreferenceErrorTexts.LanguageNotAllowed)).WithWriteKind(KcWriteKind.Ordinary).AllowRecoveryRestrictedSession(),
            KcEndpointKind.Write);

        return routes;
    }

    private static IResult Refused(string key, string text) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [key] = [text] });
}
