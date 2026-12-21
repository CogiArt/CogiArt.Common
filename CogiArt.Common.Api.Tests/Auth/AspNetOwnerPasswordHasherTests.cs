// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The owner password is hashed with the framework's <c>PasswordHasher</c> (format V3, PBKDF2-HMAC-SHA512, 100 000 iterations), so a
/// hash of the reference app verifies unchanged; a malformed stored hash counts as a wrong password, and an old-format hash asks for a
/// rehash.
/// </summary>
[TestFixture]
public class AspNetOwnerPasswordHasherTests
{
    private const string Password = "correct horse battery";

    [Test]
    public void A_hash_verifies_its_password_only()
    {
        var hasher = new AspNetOwnerPasswordHasher();
        var hash = hasher.Hash(Password);

        hash.ShouldNotContain(Password);
        hasher.Verify(hash, Password).ShouldBe(OwnerPasswordCheck.Correct);
        hasher.Verify(hash, Password + "!").ShouldBe(OwnerPasswordCheck.Wrong);
        Convert.FromBase64String(hash)[0].ShouldBe((byte)1);
    }

    [Test]
    public void A_malformed_hash_counts_as_wrong() =>
        new AspNetOwnerPasswordHasher().Verify("not base64 at all", Password).ShouldBe(OwnerPasswordCheck.Wrong);

    [Test]
    public void An_old_format_hash_verifies_and_asks_for_a_rehash()
    {
        var old = new PasswordHasher<OwnerAccount>(Options.Create(new PasswordHasherOptions { CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2 }))
            .HashPassword(new OwnerAccount(), Password);

        new AspNetOwnerPasswordHasher().Verify(old, Password).ShouldBe(OwnerPasswordCheck.CorrectRehashNeeded);
    }
}