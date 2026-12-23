// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

[TestFixture]
public class SignInRequestTests
{
    private const string FragmentSafe = "^[A-Za-z0-9._-]+$";
    private const string ShellSafe = "^[A-Za-z0-9._~-]+$";
    private const int ShellRequestLimit = 1024;
    private const int ShellReleaseLimit = 256;

    [Test]
    public void A_request_is_formatted_and_read_as_the_vector()
    {
        var verifier = SignInVerifier.Parse(SignInVectors.Verifier)!;
        var text = SignInRequest.Create(SignInVectors.LinkId, SignInVectors.AttemptId, verifier, SignInKind.Open).Format();

        text.ShouldBe(SignInVectors.Request);
        var read = SignInRequest.Parse(text)!;
        read.LinkId.ShouldBe(SignInVectors.LinkId);
        read.AttemptId.ShouldBe(SignInVectors.AttemptId);
        read.VerifierHash.ShouldBe(SignInVectors.VerifierHash);
        read.Kind.ShouldBe(SignInKind.Open);
    }

    [Test]
    public void The_kind_confirm_travels_and_the_text_fits_a_url_fragment()
    {
        var text = SignInRequest.Create(Guid.NewGuid(), Guid.NewGuid(), SignInVerifier.Create(), SignInKind.Confirm).Format();

        SignInRequest.Parse(text)!.Kind.ShouldBe(SignInKind.Confirm);
        text.ShouldMatch(FragmentSafe);
        text.Length.ShouldBeLessThanOrEqualTo(SignInLimits.MaxRequestLength);
        text.ShouldNotContain(SignInVectors.Verifier);
    }

    [Test]
    public void Request_and_release_value_stay_within_the_limits_of_the_shell()
    {
        foreach (var kind in Enum.GetValues<SignInKind>())
        {
            var request = SignInRequest.Create(Guid.NewGuid(), Guid.NewGuid(), SignInVerifier.Create(), kind).Format();

            request.ShouldMatch(ShellSafe);
            request.Length.ShouldBeLessThanOrEqualTo(ShellRequestLimit);
        }

        var release = SignInReleaseValue.Create().Format();
        release.ShouldMatch(ShellSafe);
        release.Length.ShouldBeLessThanOrEqualTo(ShellReleaseLimit);
        SignInLimits.MaxRequestLength.ShouldBeLessThanOrEqualTo(ShellRequestLimit);
    }

    [Test]
    public void Empty_ids_are_never_made_into_a_request()
    {
        var verifier = SignInVerifier.Create();

        Should.Throw<ArgumentException>(() => SignInRequest.Create(Guid.Empty, Guid.NewGuid(), verifier, SignInKind.Open));
        Should.Throw<ArgumentException>(() => SignInRequest.Create(Guid.NewGuid(), Guid.Empty, verifier, SignInKind.Open));
        Should.Throw<ArgumentOutOfRangeException>(() => SignInRequest.Create(Guid.NewGuid(), Guid.NewGuid(), verifier, (SignInKind)7));
    }

    [TestCaseSource(nameof(RefusedTexts))]
    public void Anything_else_is_refused(string? text) => SignInRequest.Parse(text).ShouldBeNull();

    private static IEnumerable<string?> RefusedTexts()
    {
        const string Valid = SignInVectors.Request;
        var parts = Valid.Split('.');
        yield return null;
        yield return string.Empty;
        yield return Valid.Replace("signin1", "signin2");
        yield return Valid.Replace("cogiart-signin1", "cogiart-link1");
        yield return Valid + ".extra";
        yield return Valid + ".open";
        yield return Valid + ".";
        yield return string.Join('.', parts[0], parts[1], parts[1], parts[2], parts[3], parts[4]);
        yield return string.Join('.', parts.Take(4));
        yield return " " + Valid;
        yield return Valid + " ";
        yield return Valid + "\n";
        yield return Valid.Replace(".open", ".Open");
        yield return Valid.Replace(".open", ".0");
        yield return Valid.Replace(".open", ".reset");
        yield return Valid.Replace("aaaaaaaabbbb", "AAAAAAAAbbbb");
        yield return Valid.Replace("aaaaaaaabbbbccccddddeeeeeeeeeeee", "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        yield return Valid.Replace("11111111222233334444555555555555", "00000000000000000000000000000000");
        yield return Valid.Replace("630dcd", "630DCD");
        yield return Valid.Replace("630dcd", "630dc");
        yield return Valid.Replace("630dcd", "630dcdd");
        yield return Valid.Replace("630dcd", "630dcg");
        yield return Valid + new string('a', 10_000);
    }
}
