// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using CogiArt.Common.Api.Auth.SecondFactor;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// RFC 6238 codes (SHA-1 vectors of the RFC, cut to six digits), the drift of one step, the replay rule (a step at or before the last
/// accepted one never matches), Base32 of RFC 4648 and the otpauth address with the app's issuer.
/// </summary>
[TestFixture]
public class TotpTests
{
    private static readonly byte[] RfcSecret = Encoding.ASCII.GetBytes("12345678901234567890");

    [TestCase(59L, "287082")]
    [TestCase(1111111109L, "081804")]
    [TestCase(1234567890L, "005924")]
    [TestCase(2000000000L, "279037")]
    public void Codes_match_the_rfc_vectors(long unixSeconds, string expected) =>
        Totp.Code(RfcSecret, Totp.StepAt(DateTime.UnixEpoch.AddSeconds(unixSeconds))).ShouldBe(expected);

    [Test]
    public void A_code_matches_one_step_before_and_after_but_not_two()
    {
        var now = DateTime.UnixEpoch.AddSeconds(1234567890);
        var step = Totp.StepAt(now);

        Totp.Match(RfcSecret, Totp.Code(RfcSecret, step - 1), now, null).ShouldBe(step - 1);
        Totp.Match(RfcSecret, Totp.Code(RfcSecret, step + 1), now, null).ShouldBe(step + 1);
        Totp.Match(RfcSecret, Totp.Code(RfcSecret, step - 2), now, null).ShouldBeNull();
    }

    [Test]
    public void A_used_step_never_matches_again()
    {
        var now = DateTime.UnixEpoch.AddSeconds(1234567890);
        var step = Totp.StepAt(now);
        var code = Totp.Code(RfcSecret, step);

        Totp.Match(RfcSecret, code, now, step).ShouldBeNull();
        Totp.Match(RfcSecret, Totp.Code(RfcSecret, step - 1), now, step - 1).ShouldBeNull();
        Totp.Match(RfcSecret, "005 924", now, step - 1).ShouldBe(step);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("12345")]
    [TestCase("1234567")]
    [TestCase("12a456")]
    [TestCase("12345678901234567")]
    public void Anything_but_six_digits_never_matches(string? typed) =>
        Totp.Match(RfcSecret, typed, DateTime.UnixEpoch.AddSeconds(59), null).ShouldBeNull();

    [Test]
    public void Base32_round_trips_and_matches_rfc_4648()
    {
        Base32.Encode(RfcSecret).ShouldBe("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ");
        Base32.Encode(Encoding.ASCII.GetBytes("foobar")).ShouldBe("MZXW6YTBOI");
        Base32.TryDecode("gezdgnbvgy3tqojqgezdgnbvgy3tqojq", out var decoded).ShouldBeTrue();
        decoded.ShouldBe(RfcSecret);
        Base32.TryDecode("MZXW6YTBOI", out var foobar).ShouldBeTrue();
        Encoding.ASCII.GetString(foobar).ShouldBe("foobar");
        Base32.TryDecode("ABC1", out _).ShouldBeFalse();
    }

    [Test]
    public void The_otpauth_address_names_the_issuer_and_the_numbers()
    {
        var uri = Totp.OtpAuthUri("Demo App", "GEZDGNBV");

        uri.ShouldBe("otpauth://totp/Demo%20App:owner?secret=GEZDGNBV&issuer=Demo%20App&algorithm=SHA1&digits=6&period=30");
    }

    [Test]
    public void A_new_secret_has_twenty_random_bytes() =>
        Totp.NewSecret().Length.ShouldBe(20);
}