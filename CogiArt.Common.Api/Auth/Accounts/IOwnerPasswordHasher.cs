// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Common.Api.Auth.Accounts;

/// <summary>
/// Hashes and checks the owner password (also the recovery codes). A malformed stored hash counts as a wrong password.
/// </summary>
public interface IOwnerPasswordHasher
{
    string Hash(string password);

    OwnerPasswordCheck Verify(string passwordHash, string password);
}