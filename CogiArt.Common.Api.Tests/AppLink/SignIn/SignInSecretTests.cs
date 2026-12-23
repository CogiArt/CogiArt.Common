// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using CogiArt.Common.Api.AppLink.SignIn;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

[TestFixture]
public class SignInSecretTests
{
    private const int ExpectedBytes = 32;

    [Test]
    public void Fresh_values_have_256_bits_and_differ()
    {
        Base64Url.DecodeFromChars(SignInVerifier.Create().Format()).Length.ShouldBe(ExpectedBytes);
        Base64Url.DecodeFromChars(SignInReleaseValue.Create().Format()).Length.ShouldBe(ExpectedBytes);
        Base64Url.DecodeFromChars(SignInSessionReference.Create()).Length.ShouldBe(ExpectedBytes);
        SignInVerifier.Create().Format().ShouldNotBe(SignInVerifier.Create().Format());
        SignInReleaseValue.Create().Format().ShouldNotBe(SignInReleaseValue.Create().Format());
        SignInSessionReference.Create().ShouldNotBe(SignInSessionReference.Create());
    }

    [Test]
    public void The_hashes_match_the_vector()
    {
        SignInVerifier.Parse(SignInVectors.Verifier)!.Hash().ShouldBe(SignInVectors.VerifierHash);
        SignInReleaseValue.Parse(SignInVectors.ReleaseValue)!.Hash().ShouldBe(SignInVectors.ReleaseValueHash);
    }

    [Test]
    public void The_string_form_never_shows_a_value()
    {
        var verifier = SignInVerifier.Parse(SignInVectors.Verifier)!;
        var release = SignInReleaseValue.Parse(SignInVectors.ReleaseValue)!;

        verifier.ToString().ShouldBe(nameof(SignInVerifier));
        release.ToString().ShouldBe(nameof(SignInReleaseValue));
    }

    [Test]
    public void Only_the_right_values_match_their_stored_hashes()
    {
        var verifier = SignInVerifier.Parse(SignInVectors.Verifier)!;
        var release = SignInReleaseValue.Parse(SignInVectors.ReleaseValue)!;

        verifier.Matches(SignInVectors.VerifierHash).ShouldBeTrue();
        verifier.Matches(SignInVectors.ReleaseValueHash).ShouldBeFalse();
        release.Matches(SignInVectors.ReleaseValueHash).ShouldBeTrue();
        release.Matches(SignInVectors.VerifierHash).ShouldBeFalse();
        SignInVerifier.Create().Matches(SignInVectors.VerifierHash).ShouldBeFalse();
        SignInReleaseValue.Create().Matches(SignInVectors.ReleaseValueHash).ShouldBeFalse();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("630dcd")]
    [TestCase("zz0dcd2966c4336691125448bbb25b4ff412a49c732db2c8abc1b8581bd710dd")]
    public void A_broken_stored_hash_matches_nothing(string? stored) =>
        SignInVerifier.Parse(SignInVectors.Verifier)!.Matches(stored).ShouldBeFalse();

    [Test]
    public void A_collection_needs_both_values()
    {
        var verifier = SignInVerifier.Parse(SignInVectors.Verifier);
        var release = SignInReleaseValue.Parse(SignInVectors.ReleaseValue);
        const string VerifierHash = SignInVectors.VerifierHash;
        const string ReleaseHash = SignInVectors.ReleaseValueHash;

        SignInCollectionCheck.Matches(verifier, release, VerifierHash, ReleaseHash).ShouldBeTrue();
        SignInCollectionCheck.Matches(SignInVerifier.Create(), release, VerifierHash, ReleaseHash).ShouldBeFalse();
        SignInCollectionCheck.Matches(verifier, SignInReleaseValue.Create(), VerifierHash, ReleaseHash).ShouldBeFalse();
        SignInCollectionCheck.Matches(null, release, VerifierHash, ReleaseHash).ShouldBeFalse();
        SignInCollectionCheck.Matches(verifier, null, VerifierHash, ReleaseHash).ShouldBeFalse();
        SignInCollectionCheck.Matches(verifier, release, ReleaseHash, VerifierHash).ShouldBeFalse();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh")]
    [TestCase("AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8A")]
    [TestCase("AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=")]
    [TestCase("AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh9")]
    [TestCase("AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdH h8")]
    [TestCase("AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh+")]
    public void A_text_that_is_not_exactly_one_value_is_refused(string? text)
    {
        SignInVerifier.Parse(text).ShouldBeNull();
        SignInReleaseValue.Parse(text).ShouldBeNull();
        SignInSessionReference.IsValid(text).ShouldBeFalse();
    }
}
