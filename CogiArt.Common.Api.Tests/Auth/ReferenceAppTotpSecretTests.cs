// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.SecondFactor;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The TOTP secret Auditus stored (its own <c>DataProtectionSecretProtector</c>, purpose <c>CogiArt.Auditus.Secrets.v1</c>, application
/// name <c>CogiArt.Auditus</c>) opens with the library protector set to that purpose over the same key ring and application name, and the
/// library's second-factor check accepts Auditus' code for it once. Another application name or purpose does not open it; an expired key
/// still opens it without a new key being made.
/// </summary>
[TestFixture]
public class ReferenceAppTotpSecretTests
{
    private const string OtherApplicationName = "Klacks.Other";
    private const string OtherPurpose = "Klacks.Other.Secrets.v1";
    private const string ExpirationPattern = "<expirationDate>[^<]+</expirationDate>";
    private const string PastExpiration = "<expirationDate>2020-01-01T00:00:00Z</expirationDate>";

    private ReferenceAppAuthFixture _fixture = null!;
    private string _folder = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = ReferenceAppAuthFixture.Load();
        _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void The_stored_secret_opens_with_the_library_protector_under_the_reference_purpose()
    {
        using var keyRing = ReferenceAppAuthFixture.OpenKeyRing(_folder, _fixture.ApplicationName);

        Protector(keyRing, _fixture.Purpose).Unprotect(_fixture.ProtectedTotpSecret).ShouldBe(_fixture.Base32Secret);
    }

    [Test]
    public void Another_application_name_does_not_open_it()
    {
        using var keyRing = ReferenceAppAuthFixture.OpenKeyRing(_folder, OtherApplicationName);

        Should.Throw<CryptographicException>(() => Protector(keyRing, _fixture.Purpose).Unprotect(_fixture.ProtectedTotpSecret));
    }

    [Test]
    public void Another_purpose_does_not_open_it()
    {
        using var keyRing = ReferenceAppAuthFixture.OpenKeyRing(_folder, _fixture.ApplicationName);

        Should.Throw<CryptographicException>(() => Protector(keyRing, OtherPurpose).Unprotect(_fixture.ProtectedTotpSecret));
    }

    [Test]
    public void An_expired_key_still_opens_it_and_no_new_key_is_made()
    {
        using var keyRing = ReferenceAppAuthFixture.OpenKeyRing(
            _folder, _fixture.ApplicationName, xml => Regex.Replace(xml, ExpirationPattern, PastExpiration));
        var keysBefore = Directory.GetFiles(_folder);
        File.ReadAllText(keysBefore.ShouldHaveSingleItem()).ShouldContain(PastExpiration);

        Protector(keyRing, _fixture.Purpose).Unprotect(_fixture.ProtectedTotpSecret).ShouldBe(_fixture.Base32Secret);

        Directory.GetFiles(_folder).ShouldBe(keysBefore);
    }

    [Test]
    public void The_library_check_accepts_the_reference_code_once()
    {
        using var keyRing = ReferenceAppAuthFixture.OpenKeyRing(_folder, _fixture.ApplicationName);
        var check = SecondFactor(Protector(keyRing, _fixture.Purpose));
        var owner = new OwnerAccount
        {
            Id = SingleOwnerId.OwnerId,
            ProtectedTotpSecret = _fixture.ProtectedTotpSecret,
            TotpEnrolledUtc = _fixture.InstantUtc,
        };

        check.MatchTotp(owner, _fixture.CodeAt(_fixture.Step), _fixture.InstantUtc).ShouldBe(_fixture.Step);
        check.MatchTotp(owner, _fixture.CodeAt(_fixture.Step - 1), _fixture.InstantUtc).ShouldBe(_fixture.Step - 1);
        check.MatchTotp(owner, _fixture.CodeAt(_fixture.Step + 1), _fixture.InstantUtc).ShouldBe(_fixture.Step + 1);
        check.MatchTotp(owner, _fixture.CodeAt(_fixture.Step - 2), _fixture.InstantUtc).ShouldBeNull();
        check.MatchTotp(owner, _fixture.CodeAt(_fixture.Step + 2), _fixture.InstantUtc).ShouldBeNull();

        owner.TotpLastStep = _fixture.Step;

        check.MatchTotp(owner, _fixture.CodeAt(_fixture.Step), _fixture.InstantUtc).ShouldBeNull();
        check.MatchTotp(owner, _fixture.CodeAt(_fixture.Step + 1), _fixture.InstantUtc).ShouldBe(_fixture.Step + 1);
    }

    [Test]
    public void The_library_totp_and_base32_give_the_reference_codes()
    {
        Base32.TryDecode(_fixture.Base32Secret, out var secret).ShouldBeTrue();
        Base32.Encode(secret).ShouldBe(_fixture.Base32Secret);
        Totp.StepAt(_fixture.InstantUtc).ShouldBe(_fixture.Step);

        foreach (var (step, code) in _fixture.CodesByStep)
        {
            Totp.Code(secret, long.Parse(step, System.Globalization.CultureInfo.InvariantCulture)).ShouldBe(code);
        }
    }

    private static DataProtectionOwnerTotpSecretProtector Protector(IServiceProvider keyRing, string purpose)
    {
        var options = new CogiArtCommonOptions();
        options.Auth.SecretPurpose = purpose;
        return new DataProtectionOwnerTotpSecretProtector(keyRing.GetRequiredService<IDataProtectionProvider>(), Options.Create(options));
    }

    private static OwnerSecondFactor SecondFactor(IOwnerTotpSecretProtector protector) =>
        new(
            protector,
            new AspNetOwnerPasswordHasher(),
            Substitute.For<IOwnerSecondFactorRepository>(),
            Options.Create(new CogiArtCommonOptions()),
            NullLogger<OwnerSecondFactor>.Instance);
}
