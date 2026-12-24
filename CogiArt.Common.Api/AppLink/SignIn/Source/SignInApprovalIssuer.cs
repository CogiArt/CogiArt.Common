// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>Stores a yes that was decided on, of either kind, and clears away the old ones.</summary>
/// <param name="approvals">The yeses</param>
/// <param name="time">The clock</param>
public sealed class SignInApprovalIssuer(ISignInApprovalRepository approvals, TimeProvider time)
{
    private static readonly TimeSpan ApprovalRetention = TimeSpan.FromDays(OwnerSessionDefaults.AbsoluteDays);

    /// <param name="request">The request that is answered</param>
    /// <param name="session">The session that says yes</param>
    /// <returns>The release value; null when this attempt has its yes already</returns>
    public async Task<string?> GiveAsync(SignInRequest request, SignInSourceSession session)
    {
        var now = time.GetUtcNow().UtcDateTime;
        await approvals.PurgeAsync(now - SignInLimits.AttemptLifetime, now - ApprovalRetention);
        var release = SignInReleaseValue.Create();
        var approval = new SignInApproval
        {
            Id = Guid.NewGuid(),
            LinkId = request.LinkId,
            AttemptId = request.AttemptId,
            Kind = request.Kind,
            VerifierHash = request.VerifierHash,
            ReleaseValueHash = release.Hash(),
            SessionId = session.Id,
            Restricted = session.Restricted,
            ApprovedUtc = now,
        };
        return await approvals.TryAddAsync(approval) ? release.Format() : null;
    }
}
