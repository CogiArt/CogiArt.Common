// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Source;
using Microsoft.AspNetCore.Http;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

/// <summary>The sessions of a source with its own sign-in; a request names its session in <see cref="Header"/>.</summary>
internal sealed class FakeSignInSessions : ISignInSourceSessions
{
    internal const string Header = "X-Test-Session";

    internal Dictionary<string, SignInSourceSession> Living { get; } = [];

    internal List<string> Used { get; } = [];

    internal List<string> Ended { get; } = [];

    internal DateTime? SignedOutEverywhereUtc { get; set; }

    public Task<SignInSourceSession?> CurrentAsync(HttpContext context, CancellationToken cancellationToken) =>
        FindAsync(context.Request.Headers[Header].ToString(), cancellationToken);

    public Task<SignInSourceSession?> FindAsync(string sessionId, CancellationToken cancellationToken) =>
        Task.FromResult(Living.GetValueOrDefault(sessionId));

    public Task UsedAsync(string sessionId, CancellationToken cancellationToken)
    {
        Used.Add(sessionId);
        return Task.CompletedTask;
    }

    public Task EndAsync(string sessionId, CancellationToken cancellationToken)
    {
        Ended.Add(sessionId);
        Living.Remove(sessionId);
        return Task.CompletedTask;
    }

    internal long? CredentialVersion { get; set; }

    public Task<long?> CredentialVersionAsync(CancellationToken cancellationToken) => Task.FromResult(CredentialVersion);

    internal bool SignedInNormally { get; set; }

    public Task<bool> SignedInNormallySinceAsync(DateTime sinceUtc, CancellationToken cancellationToken) =>
        Task.FromResult(SignedInNormally);

    public Task<DateTime?> LastSignedOutEverywhereAsync(CancellationToken cancellationToken) =>
        Task.FromResult(SignedOutEverywhereUtc);

    public Task MoveSignedOutEverywhereAsync(DateTime occurredUtc, CancellationToken cancellationToken)
    {
        SignedOutEverywhereUtc = occurredUtc;
        return Task.CompletedTask;
    }
}
