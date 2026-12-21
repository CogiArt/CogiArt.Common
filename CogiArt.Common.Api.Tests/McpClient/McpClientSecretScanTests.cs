// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json.Nodes;
using CogiArt.Common.Api.McpClient.Run;
using Shouldly;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// The secret scan of tool arguments and the redaction of results, without a database: a stored token is found also when it is split by
/// zero-width or format characters or whitespace, split across fields, written in another case, percent-, base64- (standard or URL-safe,
/// at any alignment) or hex-encoded, or sent as a JSON number; harmless text passes; a result frame keeps none of these forms.
/// </summary>
[TestFixture]
public class McpClientSecretScanTests
{
    private const string Token = "Tok3n_Secret-Value_42abc";
    private const string NumericToken = "98765432109876543210";
    private static readonly string[] Tokens = [Token, NumericToken];

    [Test]
    public void The_plain_token_is_found() => Carries(new JsonObject { ["q"] = "see " + Token }).ShouldBeTrue();

    [Test]
    public void Zero_width_format_and_white_space_characters_do_not_hide_it()
    {
        Carries(new JsonObject { ["q"] = "Tok3n\u200B_Secret\u00AD-Value_\u206042abc" }).ShouldBeTrue();
        Carries(new JsonObject { ["q"] = "Tok3n _Secret-\tValue_42\nabc" }).ShouldBeTrue();
    }

    [Test]
    public void A_token_split_across_fields_is_found() =>
        Carries(new JsonObject { ["a"] = "Tok3n_Secr", ["b"] = new JsonArray("et-Value_", "42abc") }).ShouldBeTrue();

    [Test]
    public void Another_case_is_found() => Carries(new JsonObject { ["q"] = Token.ToUpperInvariant() }).ShouldBeTrue();

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void Base64_at_any_alignment_is_found(int prefixLength)
    {
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(new string('p', prefixLength) + Token + " tail"));
        Carries(new JsonObject { ["q"] = "data:" + encoded }).ShouldBeTrue();
        Carries(new JsonObject { ["q"] = encoded.Replace('+', '-').Replace('/', '_').TrimEnd('=') }).ShouldBeTrue();
    }

    [Test]
    public void Base64_of_a_disguised_token_is_found() =>
        Carries(new JsonObject { ["q"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(Token.ToUpperInvariant())) }).ShouldBeTrue();

    [Test]
    public void Hex_is_found() => Carries(new JsonObject { ["q"] = Convert.ToHexString(Encoding.UTF8.GetBytes("x" + Token)) }).ShouldBeTrue();

    [Test]
    public void Percent_encoding_is_found() =>
        Carries(new JsonObject { ["q"] = string.Concat(Encoding.UTF8.GetBytes(Token).Select(value => "%" + value.ToString("X2"))) }).ShouldBeTrue();

    [Test]
    public void A_numeric_token_sent_as_a_number_is_found() =>
        Carries(new JsonObject { ["n"] = JsonValue.Create(decimal.Parse(NumericToken, System.Globalization.CultureInfo.InvariantCulture)) }).ShouldBeTrue();

    [Test]
    public void Harmless_arguments_pass() =>
        Carries(new JsonObject { ["q"] = "Tok3n secret value", ["n"] = 42, ["b"] = Convert.ToBase64String(Encoding.UTF8.GetBytes("hello world, nothing here")) })
            .ShouldBeFalse();

    [Test]
    public void A_result_keeps_no_form_of_a_token()
    {
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes("p" + Token + " tail"));
        var hex = Convert.ToHexString(Encoding.UTF8.GetBytes(Token));
        var frame = new JsonObject
        {
            ["data"] = new JsonArray("a " + Token + " b", base64, hex.ToLowerInvariant(), Token.ToUpperInvariant(), Uri.EscapeDataString(Token + "/")),
            ["structured"] = new JsonObject { [Token] = JsonValue.Create(decimal.Parse(NumericToken, System.Globalization.CultureInfo.InvariantCulture)) },
        };

        var result = McpClientSecretScan.Redact(frame, Tokens);
        var redacted = result.ToJsonString();

        redacted.ShouldContain(McpClientSecretScan.Redacted);
        redacted.ShouldNotContain(Token, Case.Insensitive);
        redacted.ShouldNotContain(NumericToken);
        redacted.ShouldNotContain(hex, Case.Insensitive);
        result["data"]![1]!.GetValue<string>().ShouldContain(McpClientSecretScan.Redacted);
        McpClientSecretScan.Carries(new JsonObject { ["r"] = result.DeepClone() }, [Token]).ShouldBeFalse();
    }

    private static bool Carries(JsonObject values) => McpClientSecretScan.Carries(values, Tokens);
}
