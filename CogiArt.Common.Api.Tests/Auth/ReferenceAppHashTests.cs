// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.SecondFactor;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The hashes Auditus stored verify with the library hasher without a rehash (both use <c>PasswordHasher&lt;T&gt;</c> V3): its owner
/// password hash, and each recovery-code hash against the library's normalized form of the code as Auditus showed it.
/// </summary>
[TestFixture]
public class ReferenceAppHashTests
{
    private const string WrongPassword = "correct horse battery stapler";

    private readonly AspNetOwnerPasswordHasher _hasher = new();

    [Test]
    public void The_reference_password_hash_verifies_without_rehash()
    {
        var fixture = ReferenceAppAuthFixture.Load();

        _hasher.Verify(fixture.PasswordHash, fixture.Password).ShouldBe(OwnerPasswordCheck.Correct);
        _hasher.Verify(fixture.PasswordHash, WrongPassword).ShouldBe(OwnerPasswordCheck.Wrong);
    }

    [Test]
    public void Each_reference_recovery_code_verifies_against_its_own_row_only()
    {
        var fixture = ReferenceAppAuthFixture.Load();
        fixture.RecoveryCodeRows.Count.ShouldBe(RecoveryCodeDefaults.Count);

        for (var index = 0; index < fixture.RecoveryCodesPlain.Count; index++)
        {
            var normalized = RecoveryCodes.Normalize(fixture.RecoveryCodesPlain[index]).ShouldNotBeNull();
            _hasher.Verify(fixture.RecoveryCodeRows[index].CodeHash, normalized).ShouldBe(OwnerPasswordCheck.Correct);
            _hasher.Verify(fixture.RecoveryCodeRows[(index + 1) % fixture.RecoveryCodeRows.Count].CodeHash, normalized)
                .ShouldBe(OwnerPasswordCheck.Wrong);
        }
    }
}
