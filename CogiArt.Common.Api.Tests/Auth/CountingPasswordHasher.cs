// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The framework hasher with a count of its checks, so a test sees that a refused attempt never reached the password hash.
/// </summary>
internal sealed class CountingPasswordHasher : IOwnerPasswordHasher
{
    private readonly AspNetOwnerPasswordHasher _inner = new();
    private int _verifications;

    internal int Verifications => Volatile.Read(ref _verifications);

    public string Hash(string password) => _inner.Hash(password);

    public OwnerPasswordCheck Verify(string passwordHash, string password)
    {
        Interlocked.Increment(ref _verifications);
        return _inner.Verify(passwordHash, password);
    }
}