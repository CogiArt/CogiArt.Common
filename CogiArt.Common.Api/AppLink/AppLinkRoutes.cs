// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// The routes of the AppLink area. An app with its own write guard (for example a required request header) exempts exactly
/// <see cref="Exchange"/>: the call carries no cookie and proves itself with the link code.
/// </summary>
public static class AppLinkRoutes
{
    public const string Exchange = "api/app-link/exchange";
    public const string AiProvidersSection = "api/app-link/sections/ai-providers";
    public const string Clients = "api/app-link/clients";
    public const string Client = "api/app-link/clients/{clientId:guid}";
    public const string Codes = "api/app-link/codes";
    public const string Source = "api/app-link/source";
    public const string SourcePreview = "api/app-link/source/preview";
    public const string SourceApply = "api/app-link/source/apply";
    public const string SourceRefresh = "api/app-link/source/refresh";

    public const string RequestNumberHeader = "X-Kc-Link-Request";
    public const string ContentTagHeader = "X-Kc-Link-Tag";
}
