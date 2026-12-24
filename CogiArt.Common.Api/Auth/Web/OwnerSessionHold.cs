// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.OwnProof;
using CogiArt.Common.Api.Auth.Sessions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Auth.Web;

/// <summary>
/// The library session a request runs in, with the owner's credential version at its begin. For a route that stores an access which
/// outlives the session: read it first, store through it, and answer a refusal with <see cref="ChangedAsync"/>.
/// </summary>
internal sealed class OwnerSessionHold
{
    /// <summary>The problem field and its value of the 409 when only the owner's sign-in changed meanwhile; the cards read it.</summary>
    internal const string CodeField = "code";
    internal const string AccessDataMovedCode = "access-data-moved";

    private const string OtherOwnerSchemeMessage =
        "The Auth area is on, but {Routes} are pinned to another sign-in scheme than Auth.SchemeName: what they store is then not bound "
        + "to the library's session, and a sign-out while it is being stored does not stop it. Map the routes with Auth.SchemeName; an "
        + "app with sessions of its own has to close that window itself.";

    private readonly HttpContext _http;
    private readonly Guid _sessionId;
    private readonly long _credentialVersion;

    private OwnerSessionHold(HttpContext http, Guid sessionId, long credentialVersion)
    {
        _http = http;
        _sessionId = sessionId;
        _credentialVersion = credentialVersion;
    }

    /// <returns>True when routes pinned to this scheme run in the library's sessions</returns>
    internal static bool AppliesTo(KcAuthOptions auth, string ownerScheme) =>
        auth.Enabled && string.Equals(ownerScheme, auth.SchemeName, StringComparison.Ordinal);

    /// <summary>As <see cref="AppliesTo"/>, for mapping: with the Auth area on, routes pinned to another scheme log a warning.</summary>
    /// <param name="services">The app's services</param>
    /// <param name="auth">The options of the Auth area</param>
    /// <param name="ownerScheme">The scheme the routes are pinned to</param>
    /// <param name="area">The class that maps the routes, the log category</param>
    /// <param name="routes">Names the routes in the warning</param>
    internal static bool AppliesToOrWarn(IServiceProvider services, KcAuthOptions auth, string ownerScheme, Type area, string routes)
    {
        var applies = AppliesTo(auth, ownerScheme);
        if (auth.Enabled && !applies)
        {
            services.GetRequiredService<ILoggerFactory>().CreateLogger(area).LogWarning(OtherOwnerSchemeMessage, routes);
        }

        return applies;
    }

    /// <returns>Null without a session or an owner: the answer is 401</returns>
    internal static async Task<OwnerSessionHold?> ReadAsync(HttpContext http, CancellationToken cancellationToken)
    {
        if (OwnerSessionFeature.Of(http) is not { } session
            || await http.RequestServices.GetRequiredService<IOwnerAccountRepository>().FindAsync(cancellationToken) is not { } owner)
        {
            return null;
        }

        return new OwnerSessionHold(http, session.Id, OwnProofGate.CredentialVersionOf(http, owner));
    }

    /// <summary>As <see cref="IOwnerSessionWrite.StoreAsync"/>, for this session and number.</summary>
    internal Task<bool> StoreAsync(Func<Task> store) =>
        _http.RequestServices.GetRequiredService<IOwnerSessionWrite>().StoreAsync(_sessionId, _credentialVersion, store);

    /// <summary>As <see cref="StoreAsync"/>, with what the write answers.</summary>
    /// <returns>Null when nothing was stored because the session ended or the number moved</returns>
    internal async Task<TResult?> StoreResultAsync<TResult>(Func<Task<TResult>> store)
        where TResult : class
    {
        TResult? result = null;
        return await StoreAsync(async () => result = await store()) ? result : null;
    }

    /// <summary>The answer to a refused write: 401 when the session ended, 409 with the code when only the number moved.</summary>
    internal Task<IResult> ChangedAsync(CancellationToken cancellationToken) =>
        AuthResults.SessionChangedAsync(_http, _sessionId, cancellationToken, Results.Problem(
            statusCode: StatusCodes.Status409Conflict,
            extensions: new Dictionary<string, object?> { [CodeField] = AccessDataMovedCode }));
}
