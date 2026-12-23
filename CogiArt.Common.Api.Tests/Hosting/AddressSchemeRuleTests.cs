// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Speech.Cloud;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// <c>Uri</c> reads a path (on Linux) and a scheme-relative or UNC form (everywhere) as an absolute <c>file</c> URI, with a host for
/// the latter; none of these is an address of a service or an origin.
/// </summary>
[TestFixture]
public class AddressSchemeRuleTests
{
    [TestCase("file://api.openai.com/v1/")]
    [TestCase("//api.openai.com/v1/")]
    [TestCase("ftp://api.openai.com/v1/")]
    public void Only_a_web_address_names_a_speech_provider(string address) =>
        CloudSpeechProviderHosts.ProviderIdFor(address).ShouldBeNull();

    [TestCase("file://models.example.com/v1/")]
    [TestCase("//models.example.com/v1/")]
    [TestCase("ftp://models.example.com/v1/")]
    [TestCase("/relative/v1/")]
    public void What_is_no_web_address_counts_as_local_to_its_machine(string address) =>
        AppLinkHostRule.IsLocalToItsMachine(address).ShouldBeTrue();

    [TestCase("file://app.example.com")]
    [TestCase("//app.example.com")]
    public void A_file_uri_is_no_origin(string origin) =>
        KcAllowedOrigins.Normalize(origin).ShouldBeNull();
}
