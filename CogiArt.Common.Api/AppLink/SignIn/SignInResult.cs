// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;

namespace CogiArt.Common.Api.AppLink.SignIn;

/// <summary>
/// The answer of the source as the linked app sees it, and the content the source seals. Times travel in whole seconds and are
/// rounded down. The age of the sign-in is deliberately not part of it: a derived session is never fresh.
/// </summary>
public sealed class SignInResult
{
    private SignInResult(
        SignInResultKind kind, string? sessionReference = null, TimeSpan? remaining = null, TimeSpan? sinceSignOutEverywhere = null,
        bool restricted = false, long? credentialVersion = null)
    {
        CredentialVersion = credentialVersion;
        Restricted = restricted;
        Kind = kind;
        SessionReference = sessionReference;
        Remaining = remaining;
        SinceSignOutEverywhere = sinceSignOutEverywhere;
    }

    /// <summary>No answer from the source: the offline rule applies, and it is never a yes.</summary>
    public static SignInResult Unreachable { get; } = new(SignInResultKind.Unreachable);

    /// <summary>An answer that cannot be believed: never a yes and never a confirmation.</summary>
    public static SignInResult Unreadable { get; } = new(SignInResultKind.Unreadable);

    public SignInResultKind Kind { get; }

    /// <summary>The yes comes from a restricted session: what it opens is restricted too.</summary>
    public bool Restricted { get; }

    /// <summary>The reference of a yes; null everywhere else.</summary>
    public string? SessionReference { get; }

    /// <summary>How long the source's session still lives.</summary>
    public TimeSpan? Remaining { get; }

    /// <summary>How long ago the owner signed out everywhere; null when that never happened (which is not zero).</summary>
    public TimeSpan? SinceSignOutEverywhere { get; }

    /// <summary>
    /// A number that changes with the owner's password, authenticator or recovery codes at the source and with a sign-out everywhere;
    /// null when it was not asked for or the source names none. No secret, and not always larger: the source may have been restored.
    /// </summary>
    public long? CredentialVersion { get; }

    public static SignInResult Alive(
        string? sessionReference = null, TimeSpan? remaining = null, TimeSpan? sinceSignOutEverywhere = null,
        bool restricted = false) =>
        new(SignInResultKind.Alive, sessionReference, remaining, sinceSignOutEverywhere, restricted);

    public static SignInResult Ended(TimeSpan? sinceSignOutEverywhere = null) =>
        new(SignInResultKind.Ended, sinceSignOutEverywhere: sinceSignOutEverywhere);

    public static SignInResult Revoked(TimeSpan? sinceSignOutEverywhere = null) =>
        new(SignInResultKind.Revoked, sinceSignOutEverywhere: sinceSignOutEverywhere);

    /// <returns>The same answer with the number of the owner's credentials</returns>
    public SignInResult WithCredentialVersion(long? version) =>
        new(Kind, SessionReference, Remaining, SinceSignOutEverywhere, Restricted, version);

    /// <summary>
    /// Classifies a call that brought no 200 answer. A refused link token ends what came from the source; it is not sealed, so it is
    /// never taken as revoked.
    /// </summary>
    /// <param name="status">The status code; null after a time-out or a failed connection</param>
    public static SignInResult FromFailedCall(HttpStatusCode? status) =>
        status switch
        {
            null or HttpStatusCode.RequestTimeout or HttpStatusCode.Forbidden or >= HttpStatusCode.InternalServerError => Unreachable,
            HttpStatusCode.Unauthorized => Ended(),
            _ => Unreadable,
        };

    public override string ToString() => $"{nameof(SignInResult)} {Kind}";
}
