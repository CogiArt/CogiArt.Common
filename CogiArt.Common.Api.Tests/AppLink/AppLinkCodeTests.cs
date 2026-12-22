// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Text;
using CogiArt.Common.Api.AppLink.Protocol;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

[TestFixture]
public class AppLinkCodeTests
{
    private const string Address = "https://example.com/app/";

    [Test]
    public void A_code_carries_the_address_and_a_fresh_secret()
    {
        var first = AppLinkCode.Create("https://example.com/app");
        var parsed = AppLinkCode.Parse("  " + first.Format() + " \n")!;

        parsed.Address.ShouldBe(Address);
        parsed.Secret.ShouldBe(first.Secret);
        parsed.Secret.Length.ShouldBe(AppLinkProtocol.SecretBytes);
        AppLinkCode.Create(Address).Secret.ShouldNotBe(first.Secret);
        first.ToString().ShouldNotContain(Base64Url.EncodeToString(first.Secret));
    }

    [TestCase("http://localhost:5199/", true)]
    [TestCase("http://127.0.0.1:5199", true)]
    [TestCase("https://example.com", true)]
    [TestCase("http://example.com", false)]
    [TestCase("http://192.168.1.10", false)]
    [TestCase("https://user:pw@example.com", false)]
    [TestCase("https://example.com/?a=1", false)]
    [TestCase("ftp://example.com", false)]
    [TestCase("example.com", false)]
    public void Only_https_or_http_to_this_computer_is_an_address(string address, bool allowed) =>
        (AppLinkAddressRule.Normalize(address) is not null).ShouldBe(allowed);

    [Test]
    public void Damaged_codes_and_codes_with_a_refused_address_are_refused()
    {
        var code = AppLinkCode.Create(Address).Format();
        var parts = code.Split('.');
        var plainHttp = Base64Url.EncodeToString(Encoding.UTF8.GetBytes("http://example.com/"));

        foreach (var text in new[]
        {
            null, string.Empty, "abc", parts[0] + "." + parts[1], code[..^4], "other." + parts[1] + "." + parts[2],
            parts[0] + "." + plainHttp + "." + parts[2], parts[0] + ".!!." + parts[2], code + ".x", new string('a', 5000),
        })
        {
            AppLinkCode.Parse(text).ShouldBeNull(text);
        }
    }
}
