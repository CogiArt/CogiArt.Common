// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;

namespace CogiArt.Common.Api.Llm.Providers;

/// <summary>
/// Remembers, for the life of the process (one instance for the whole application), which stored provider key was already reported
/// as unreadable, so the error line is written once per provider and stored value and not on every list call. A newly stored key of
/// the same provider that fails as well is reported again. Only the provider id and the stored (protected) value are kept, never a
/// decrypted key.
/// </summary>
public sealed class UnreadableKeyLog
{
    private readonly ConcurrentDictionary<string, string> _reported = new(StringComparer.Ordinal);

    /// <summary>True the first time this provider's stored value is reported; false for the same value again.</summary>
    /// <param name="providerId">The provider whose key does not open</param>
    /// <param name="protectedKey">The stored, protected value that does not open</param>
    public bool ShouldReport(string providerId, string protectedKey)
    {
        while (true)
        {
            if (!_reported.TryGetValue(providerId, out var known))
            {
                if (_reported.TryAdd(providerId, protectedKey))
                {
                    return true;
                }

                continue;
            }

            if (string.Equals(known, protectedKey, StringComparison.Ordinal))
            {
                return false;
            }

            if (_reported.TryUpdate(providerId, protectedKey, known))
            {
                return true;
            }
        }
    }
}
