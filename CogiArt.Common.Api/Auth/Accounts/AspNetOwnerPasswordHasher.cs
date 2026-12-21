// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.Accounts;

/// <summary>
/// Owner password hashing with the ASP.NET Core <see cref="PasswordHasher{TUser}"/> of the shared framework (format V3: PBKDF2 with
/// HMAC-SHA512, 100 000 iterations, random salt), the reference app's hasher, so its stored hashes verify unchanged. The hasher does not
/// read the user object; a fixed empty owner is passed.
/// </summary>
public sealed class AspNetOwnerPasswordHasher : IOwnerPasswordHasher
{
    private static readonly OwnerAccount HashSubject = new();

    private readonly PasswordHasher<OwnerAccount> _hasher = new(Options.Create(new PasswordHasherOptions()));

    public string Hash(string password) => _hasher.HashPassword(HashSubject, password);

    public OwnerPasswordCheck Verify(string passwordHash, string password)
    {
        try
        {
            return _hasher.VerifyHashedPassword(HashSubject, passwordHash, password) switch
            {
                PasswordVerificationResult.Success => OwnerPasswordCheck.Correct,
                PasswordVerificationResult.SuccessRehashNeeded => OwnerPasswordCheck.CorrectRehashNeeded,
                _ => OwnerPasswordCheck.Wrong,
            };
        }
        catch (FormatException)
        {
            return OwnerPasswordCheck.Wrong;
        }
    }
}