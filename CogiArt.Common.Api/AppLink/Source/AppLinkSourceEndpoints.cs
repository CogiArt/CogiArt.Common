// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Common.Api.AppLink.SameMachine;
using CogiArt.Common.Api.Core.Endpoints;
using System.Buffers.Text;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.Wire;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Web;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Notices;
using CogiArt.Common.Api.Core.Http;
using CogiArt.Common.Api.Core.Tokens;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using JsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace CogiArt.Common.Api.AppLink.Source;

/// <summary>
/// Maps the source side. The owner's routes (list, create a code, add or take away the shared settings of a link, disconnect) are pinned to the app's owner scheme, carry the recovery
/// gate and are handed to the app's callback by <see cref="KcEndpointKind"/> (create is <see cref="KcEndpointKind.SecretWrite"/> and needs a fresh,
/// unrestricted sign-in, see <see cref="KcAppLinkFreshSignIn"/>, and so does adding the shared settings). With the library's own
/// sessions a code is stored only while the session holds: 401 when it ended meanwhile, 409 when only the owner's sign-in changed; an app
/// with sessions of its own closes that window itself (<see cref="AppLinkSourceService.CreateCodeAsync"/>). <c>exchange</c> is
/// anonymous and proves itself with the code, the section and the leave route accept the link token only. Both refuse a request with an
/// <c>Origin</c> header, and every answer carries <c>Cache-Control: no-store</c>. A linked app that leaves ends its own link with the
/// same token (<see cref="AppLinkRoutes.Link"/>); the entry stays in the list as revoked.
/// </summary>
public static class AppLinkSourceEndpoints
{
    /// <param name="endpoints">The app's route builder</param>
    /// <param name="ownerScheme">The app's sign-in scheme of the owner; the owner routes accept only it</param>
    /// <param name="freshSignIn">How creating a code demands a fresh sign-in</param>
    /// <param name="configure">Attaches the app's own rules by <see cref="KcEndpointKind"/></param>
    public static IEndpointRouteBuilder MapCogiArtCommonAppLinkSource(
        this IEndpointRouteBuilder endpoints, string ownerScheme, KcAppLinkFreshSignIn freshSignIn,
        Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        var options = endpoints.ServiceProvider.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        if (!options.AppLink.SourceEnabled)
        {
            throw new InvalidOperationException(KcAppLinkOptions.SourceNotEnabledMessage);
        }

        AppLinkOwnerRoutes.Require(endpoints, options, ownerScheme, freshSignIn);
        Owner(
            endpoints.MapGet(AppLinkRoutes.Clients, ListAsync).AllowRecoveryRestrictedSession(),
            ownerScheme, KcEndpointKind.Read, configure);
        Owner(
            endpoints.MapGet(
                AppLinkRoutes.ClientApps,
                (AppLinkSourceService service, CancellationToken cancellationToken) => service.ListAppsAsync(cancellationToken)),
            ownerScheme, KcEndpointKind.Read, configure);
        var librarySessions = OwnerSessionHold.AppliesToOrWarn(
            endpoints.ServiceProvider, options.Auth, ownerScheme, typeof(AppLinkSourceEndpoints), "the source's link routes");
        var create = endpoints.MapPost(
            AppLinkRoutes.Codes,
            (HttpRequest request, AppLinkSourceService service, IOptions<JsonOptions> json, EndpointDataSource routes,
                    IOptions<CogiArtCommonOptions> common, CancellationToken cancellationToken) =>
                CreateCodeAsync(request, service, json, routes, common, librarySessions, cancellationToken));
        Owner(create, ownerScheme, KcEndpointKind.SecretWrite, configure);
        AppLinkOwnerRoutes.DemandFreshSignIn(create, freshSignIn);
        Owner(endpoints.MapDelete(AppLinkRoutes.Client, RevokeAsync).RequireOwnPage(), ownerScheme, KcEndpointKind.Destructive, configure);

        var share = endpoints.MapPost(AppLinkRoutes.ClientSharedSettings, ShareSettingsAsync);
        Owner(share, ownerScheme, KcEndpointKind.SecretWrite, configure);
        AppLinkOwnerRoutes.DemandFreshSignIn(share, freshSignIn);
        Owner(endpoints.MapDelete(AppLinkRoutes.ClientSharedSettings, StopSharingSettingsAsync).WithWriteKind(KcWriteKind.Ordinary), ownerScheme, KcEndpointKind.Destructive, configure);

        if (options.AboutMe.Recipients.Any(recipient => recipient.MaskKinds.Count > 0))
        {
            var mask = endpoints.MapPost(AppLinkRoutes.ClientMasking, AllowMaskingAsync);
            Owner(mask, ownerScheme, KcEndpointKind.SecretWrite, configure);
            AppLinkOwnerRoutes.DemandFreshSignIn(mask, freshSignIn);
            // Taking it away lets the details go out readable again, so it is proven like giving it.
            var unmask = endpoints.MapDelete(AppLinkRoutes.ClientMasking, async (Guid clientId, AppLinkSourceService service, CancellationToken cancellationToken) =>
                Shared(await service.StopMaskingAsync(clientId, cancellationToken)));
            Owner(unmask, ownerScheme, KcEndpointKind.Destructive, configure);
            AppLinkOwnerRoutes.DemandFreshSignIn(unmask, freshSignIn);
        }

        endpoints.MapPost(AppLinkRoutes.Exchange, ExchangeAsync).WithWriteKind(KcWriteKind.Program).AllowAnonymous();
        LinkTokenOnly(endpoints.MapGet(AppLinkRoutes.AiProvidersSection, FetchAsync));
        Shared(endpoints, AppLinkRoutes.ProfileSection, AppLinkProtocol.ProfileSection);
        Shared(endpoints, AppLinkRoutes.SpeechSection, AppLinkProtocol.SpeechSection);
        Shared(endpoints, AppLinkRoutes.SpeechGlossarySection, AppLinkProtocol.SpeechGlossarySection);
        Shared(endpoints, AppLinkRoutes.ConversationRetentionSection, AppLinkProtocol.ConversationRetentionSection);
        if (endpoints.ServiceProvider.GetService<IServiceProviderIsService>()?.IsService(typeof(IOwnerAboutMeReader)) == true)
        {
            foreach (var kind in AboutMeKinds.All)
            {
                var section = AboutMeKinds.Section(kind);
                Shared(endpoints, AppLinkRoutes.SectionOf(section), section);
            }

            Shared(endpoints, AppLinkRoutes.SectionOf(AboutMeMaskSection.Name), AboutMeMaskSection.Name);
        }

        LinkTokenOnly(endpoints.MapGet(AppLinkRoutes.AppsSection, AppsAsync));
        LinkTokenOnly(endpoints.MapDelete(AppLinkRoutes.Link, LeaveAsync).WithWriteKind(KcWriteKind.Program));
        return endpoints;
    }

    private static async Task<AppLinkClientList> ListAsync(
        AppLinkSourceService service, EndpointDataSource routes, IOptions<CogiArtCommonOptions> options,
        CancellationToken cancellationToken) =>
        await service.ListAsync(cancellationToken) with
        {
            OffersSignIn = OffersSignIn(routes),
            AppChoices = options.Value.AboutMe.Enabled && options.Value.AboutMe.Recipients.Count > 0
                ? options.Value.AboutMe.AppChoices
                : null,
        };

    private static bool OffersSignIn(EndpointDataSource routes) => Maps(routes, SignInRoutes.Right) && Maps(routes, SignInRoutes.Approve);

    private static bool Maps(EndpointDataSource routes, string route) =>
        routes.Endpoints.OfType<RouteEndpoint>()
            .Any(endpoint => endpoint.RoutePattern.RawText?.EndsWith(route, StringComparison.Ordinal) == true);

    private static void Shared(IEndpointRouteBuilder endpoints, string route, string section) =>
        LinkTokenOnly(endpoints.MapGet(
            route,
            (HttpContext context, AppLinkSourceService service, IOptions<JsonOptions> json, CancellationToken cancellationToken) =>
                SectionAsync(
                    context, json,
                    (linkId, number, tag) => service.FetchSharedAsync(linkId, section, number, tag, cancellationToken))));

    private static void LinkTokenOnly(RouteHandlerBuilder builder) =>
        builder.WithMetadata(AppLinkEndpointMetadata.Instance)
            .WithMetadata(new AuthorizeAttribute(KcAppLinkAuthentication.PolicyName)
            {
                AuthenticationSchemes = KcAppLinkAuthentication.SchemeName,
            });

    private static void Owner(
        RouteHandlerBuilder builder, string ownerScheme, KcEndpointKind kind, Action<RouteHandlerBuilder, KcEndpointKind> configure)
    {
        builder.WithMetadata(KcOwnerEndpointMetadata.Instance);
        AppLinkOwnerRoutes.Pin(builder, ownerScheme);
        builder.RequireUnrestrictedOwnerSession();
        builder.AddEndpointFilter(async (context, next) =>
        {
            NoStore(context.HttpContext);
            return await next(context);
        });
        configure(builder, kind);
    }

    private static async Task<IResult> CreateCodeAsync(
        HttpRequest request, AppLinkSourceService service, IOptions<JsonOptions> json, EndpointDataSource routes,
        IOptions<CogiArtCommonOptions> options, bool librarySessions, CancellationToken cancellationToken)
    {
        // Read first: whatever changes from here on is found when the code is stored.
        var session = librarySessions ? await OwnerSessionHold.ReadAsync(request.HttpContext, cancellationToken) : null;
        if (librarySessions && session is null)
        {
            return Results.Unauthorized();
        }

        IReadOnlyList<string?>? sections = null;
        var signIn = false;
        string? appKind = null;
        if (request.HasJsonContentType() || request.ContentLength > 0)
        {
            var (input, refusal) = await JsonRequestBody.ReadAsync<AppLinkCodeRequest>(
                request, AppLinkLimits.MaxExchangeBodyBytes, json.Value.SerializerOptions, AppLinkErrorTexts.BodyKey,
                AppLinkErrorTexts.BodyNotValid, cancellationToken);
            if (input is null)
            {
                return refusal!;
            }

            sections = input.Sections;
            signIn = input.SignIn && options.Value.Auth.OwnProofPerAction;
            appKind = input.AppKind;
        }

        if (appKind is not null && !options.Value.AboutMe.AppChoices.Any(choice => choice.Kind == appKind))
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: AppLinkErrorTexts.UnknownAppTitle);
        }

        if (signIn && !OffersSignIn(routes))
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: AppLinkErrorTexts.UnknownSectionTitle);
        }

        var result = session is null
            ? await service.CreateCodeAsync(sections, cancellationToken, signIn, appKind)
            : await service.CreateCodeWhileAsync(sections, signIn, session.StoreAsync, cancellationToken, appKind);
        if (result is not { } answer)
        {
            return await session!.ChangedAsync(cancellationToken);
        }

        var (outcome, created) = answer;
        return outcome switch
        {
            AppLinkCodeOutcome.Created => Results.Ok(created),
            AppLinkCodeOutcome.IsLinked => Conflict(AppLinkErrorTexts.IsLinkedTitle),
            AppLinkCodeOutcome.UnknownSection => Results.Problem(
                statusCode: StatusCodes.Status400BadRequest, title: AppLinkErrorTexts.UnknownSectionTitle),
            _ => Conflict(AppLinkErrorTexts.SettingsLockedTitle),
        };
    }

    /// <summary>Where every change takes its own proof, so does disconnecting an app; taking back a code nobody used only takes away.</summary>
    private static async Task<IResult> RevokeAsync(
        Guid clientId, HttpContext http, AppLinkSourceService service, IOptions<CogiArtCommonOptions> options, CancellationToken cancellationToken)
    {
        if (options.Value.Auth is { Enabled: true, OwnProofPerAction: true }
            && await service.IsConnectedAsync(clientId, cancellationToken)
            && await KcFreshSignIn.RefusalAsync(http) is { } unasked)
        {
            return unasked;
        }

        return await service.RevokeAsync(clientId, cancellationToken) ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> ShareSettingsAsync(
        Guid clientId, AppLinkSourceService service, CancellationToken cancellationToken) =>
        Shared(await service.SetSharedSettingsAsync(clientId, share: true, cancellationToken));

    private static async Task<IResult> StopSharingSettingsAsync(
        Guid clientId, AppLinkSourceService service, CancellationToken cancellationToken) =>
        Shared(await service.SetSharedSettingsAsync(clientId, share: false, cancellationToken));

    private static async Task<IResult> AllowMaskingAsync(
        Guid clientId, HttpRequest request, AppLinkSourceService service, IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        var (input, refusal) = await JsonRequestBody.ReadAsync<AppLinkMaskingRequest>(
            request, AppLinkLimits.MaxExchangeBodyBytes, json.Value.SerializerOptions, AppLinkErrorTexts.BodyKey,
            AppLinkErrorTexts.BodyNotValid, cancellationToken);
        return input is null ? refusal! : Shared(await service.AllowMaskingAsync(clientId, input.Kinds ?? [], cancellationToken));
    }

    private static IResult Shared(AppLinkShareOutcome outcome) => outcome switch
    {
        AppLinkShareOutcome.Done => Results.NoContent(),
        AppLinkShareOutcome.IsLinked => Conflict(AppLinkErrorTexts.IsLinkedTitle),
        AppLinkShareOutcome.SettingsLocked => Conflict(AppLinkErrorTexts.SettingsLockedTitle),
        AppLinkShareOutcome.KindsChanged => Conflict(AppLinkErrorTexts.MaskKindsChangedTitle),
        _ => Results.NotFound(),
    };

    private static async Task<IResult> ExchangeAsync(
        HttpRequest request, AppLinkSourceService service, AppLinkExchangeBrake brake, IAppLinkEvents events,
        OwnerSecurityNotifier notifier,
        ILogger<AppLinkSourceService> logger,
        IOptions<JsonOptions> json, CancellationToken cancellationToken)
    {
        NoStore(request.HttpContext);
        if (request.Headers.ContainsKey(HeaderNames.Origin))
        {
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var clientKey = KcClientAddress.KeyOf(request.HttpContext);
        if (brake.IsBlocked(clientKey))
        {
            return Results.StatusCode(StatusCodes.Status429TooManyRequests);
        }

        var (input, refusal) = await JsonRequestBody.ReadAsync<AppLinkExchangeRequest>(
            request, AppLinkLimits.MaxExchangeBodyBytes, json.Value.SerializerOptions, AppLinkErrorTexts.BodyKey,
            AppLinkErrorTexts.BodyNotValid, cancellationToken);
        if (input is null)
        {
            return refusal!;
        }

        var outcome = await service.ExchangeAsync(input, KcThisServerRequest.Is(request.HttpContext), cancellationToken);
        if (outcome is null)
        {
            brake.RegisterFailure(clientKey, wellFormed: true);
            return Results.NotFound();
        }

        if (outcome.Response is null)
        {
            return Results.Conflict();
        }

        try
        {
            await events.ConnectedAsync(outcome.LinkId, outcome.AppName, request.HttpContext, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError("The app's alarm for link {LinkId} failed ({ExceptionType})", outcome.LinkId, exception.GetType().Name);
        }

        await notifier.TellAsync(outcome.LinkId, OwnerSecurityNoticeKind.AppConnected, outcome.AppName);
        return Results.Json(outcome.Response, json.Value.SerializerOptions);
    }

    private static Task<IResult> FetchAsync(
        HttpContext context, AppLinkSourceService service, IOptions<JsonOptions> json, IOptions<CogiArtCommonOptions> options,
        CancellationToken cancellationToken)
    {
        var asked = context.Request.Headers[AppLinkRoutes.SameMachineHeader].ToString();
        var sameMachineId = asked.Length > 0 && AppLinkSameMachineRule.MayAnswer(options.Value.Hosting.IsServer, context) ? asked : null;
        return SectionAsync(
            context, json,
            (linkId, number, tag) => service.FetchAiProvidersAsync(linkId, number, tag, sameMachineId, cancellationToken));
    }

    private static Task<IResult> AppsAsync(
        HttpContext context, AppLinkSourceService service, IOptions<JsonOptions> json, CancellationToken cancellationToken) =>
        SectionAsync(context, json, (linkId, number, _) => service.FetchAppsAsync(linkId, number, cancellationToken));

    private static async Task<IResult> SectionAsync(
        HttpContext context, IOptions<JsonOptions> json, Func<Guid, byte[], string?, Task<AppLinkSealedResponse?>> fetch)
    {
        NoStore(context);
        var number = context.Request.Headers[AppLinkRoutes.RequestNumberHeader].ToString();
        if (!Base64Url.IsValid(number, out var length) || length != AppLinkProtocol.RequestNumberBytes)
        {
            return Results.BadRequest();
        }

        var linkId = LinkIdOf(context);
        var tag = context.Request.Headers[AppLinkRoutes.ContentTagHeader].ToString();
        var fetched = await fetch(linkId, Base64Url.DecodeFromChars(number), tag.Length == 0 ? null : tag);
        return fetched is null
            ? Results.StatusCode(StatusCodes.Status503ServiceUnavailable)
            : Results.Json(fetched, json.Value.SerializerOptions);
    }

    private static async Task<IResult> LeaveAsync(HttpContext context, AppLinkSourceService service, CancellationToken cancellationToken)
    {
        NoStore(context);
        await service.RevokeAsync(LinkIdOf(context), cancellationToken);
        return Results.NoContent();
    }

    private static Guid LinkIdOf(HttpContext context) => Guid.Parse(context.User.FindFirst(KcAppLinkAuthentication.LinkIdClaim)!.Value);

    private static IResult Conflict(string title) => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: title);

    private static void NoStore(HttpContext context) => context.Response.Headers.CacheControl = KcAppLinkAuthentication.NoStore;
}
