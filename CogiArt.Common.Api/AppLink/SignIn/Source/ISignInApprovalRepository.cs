// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.AppLink.SignIn.Source;

/// <summary>Stores the yeses of the source. Every call commits at once.</summary>
public interface ISignInApprovalRepository
{
    /// <returns>False when this link already has a yes for this attempt</returns>
    Task<bool> TryAddAsync(SignInApproval approval);

    Task<SignInApproval?> FindAsync(Guid linkId, Guid attemptId, CancellationToken cancellationToken);

    Task<SignInApproval?> FindByReferenceAsync(Guid linkId, string referenceHash, CancellationToken cancellationToken);

    /// <summary>Uses the yes up in one conditional statement; false when it was collected before.</summary>
    /// <param name="id">The yes</param>
    /// <param name="referenceHash">The hash of the reference the linked app gets</param>
    /// <param name="collectedUtc">The present moment</param>
    /// <param name="endedUtc">Set for a yes that ends with its collection, else null</param>
    Task<bool> CollectAsync(Guid id, string referenceHash, DateTime collectedUtc, DateTime? endedUtc);

    Task EndAsync(Guid id, DateTime endedUtc);

    /// <summary>Ends every yes of this link, collected or not; the source's sessions stay.</summary>
    Task EndAllAsync(Guid linkId, DateTime endedUtc);

    /// <summary>Removes yeses never collected before <paramref name="uncollectedUtc"/> and all given before <paramref name="allUtc"/>.</summary>
    Task PurgeAsync(DateTime uncollectedUtc, DateTime allUtc);
}
