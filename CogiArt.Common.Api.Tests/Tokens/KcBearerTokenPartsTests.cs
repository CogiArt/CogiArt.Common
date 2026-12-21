// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core.Tokens;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Tokens;

/// <summary>
/// The token parts shared by the MCP and the Devices area: the generator (prefix + 43 Base64url characters, lower-hex SHA-256, shape
/// check) and the failure brake, of which every area keeps its own instance, so the windows of one area never block the other.
/// </summary>
[TestFixture]
public class KcBearerTokenPartsTests
{
    private const string Prefix = "test_dev_";

    [Test]
    public void A_generated_token_has_the_prefix_43_characters_and_its_sha256()
    {
        var token = KcTokenGenerator.Generate(Prefix);

        token.PlainKey.ShouldStartWith(Prefix);
        token.PlainKey.Length.ShouldBe(Prefix.Length + 43);
        token.Hash.ShouldBe(KcTokenGenerator.Hash(token.PlainKey));
        token.Hash.Length.ShouldBe(64);
        token.DisplaySuffix.ShouldBe(token.PlainKey[^4..]);
        KcTokenGenerator.IsWellFormed(token.PlainKey, Prefix).ShouldBeTrue();
        KcTokenGenerator.IsWellFormed(token.PlainKey, "other_").ShouldBeFalse();
        KcTokenGenerator.IsWellFormed(token.PlainKey[..^1] + "!", Prefix).ShouldBeFalse();
        token.ToString().ShouldNotContain(token.PlainKey);
    }

    [Test]
    public void Two_brakes_never_share_their_windows()
    {
        var time = new ManualTimeProvider(new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.Zero));
        var limits = new KcBearerBrakeLimits(2, 100, 1000, 60, 100);
        var first = new KcBearerFailureBrake(() => limits, "first", time, NullLogger.Instance);
        var second = new KcBearerFailureBrake(() => limits, "second", time, NullLogger.Instance);

        first.RegisterFailure("client", wellFormed: false);
        first.RegisterFailure("client", wellFormed: false);

        first.IsBlocked("client").ShouldBeTrue();
        second.IsBlocked("client").ShouldBeFalse();
        time.Advance(TimeSpan.FromSeconds(60));
        first.IsBlocked("client").ShouldBeFalse();
    }
}
