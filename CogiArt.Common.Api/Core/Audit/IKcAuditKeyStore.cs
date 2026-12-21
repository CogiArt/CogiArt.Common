// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Core.Audit;

/// <summary>
/// Where an area keeps the single protected key of its audit HMAC values: read it, add it unless another instance was faster (then
/// read the winner's), and replace it when the key ring can no longer open it.
/// </summary>
public interface IKcAuditKeyStore
{
    Task<string?> FindAsync();

    Task<string> AddOrGetAsync(string protectedKey, DateTime createdUtc);

    Task ReplaceAsync(string protectedKey, DateTime createdUtc);
}
