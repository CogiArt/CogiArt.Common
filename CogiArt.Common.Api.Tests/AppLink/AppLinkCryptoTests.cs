// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using CogiArt.Common.Api.AppLink.Protocol;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>
/// Fixed vectors computed outside .NET (Node's crypto module) and the negative cases. The key pairs are chosen so that the raw ECDH
/// secret starts with a zero byte, the case where platforms that strip leading zeros would disagree.
/// </summary>
[TestFixture]
public class AppLinkCryptoTests
{
    private const string Secret = "CWlz7k4nKN2HBLfju31KmOqCx1ukNjT8upWKEkAXIDA";
    private const string RequestNumber = "qUpeEI3xybFPnqDiMfBrhLqm4jPJNRlTlQ3_6V0DBT0";
    private const string ClientX = "8JEcxMxk9-tCki4m_Uac3XjfDOIxIvKjWras_65KmW4";
    private const string ClientY = "_8_CfAY5YoF4vUp3pGBZsRTSTnG897VRIFXVhjx5Rjs";
    private const string ClientD = "jrlD5wQLaalL85ViCIIjdVv_TC58X8JX8eCPhw_gHTU";
    private const string SourceX = "wfK2SeAIcDfvhNkDB5hs8IohV25KIAJ_HPkeWwPZO1s";
    private const string SourceY = "FWSOxxMPPfakzwXq5ib5Chk57Cwy8nM5cQil6uQ3Xs0";
    private const string SourceD = "5sA9MW6c5AeuJ01mXkBH1T4HjgF9MKMynEDe0rW2dJ0";
    private const string ClientPublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE8JEcxMxk9-tCki4m_Uac3XjfDOIxIvKjWras_65KmW7_z8J8BjligXi9SnekYFmxFNJOcbz3tVEgVdWGPHlGOw";
    private const string SourcePublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEwfK2SeAIcDfvhNkDB5hs8IohV25KIAJ_HPkeWwPZO1sVZI7HEw899qTPBermJvkKGTnsLDLyczlxCKXq5DdezQ";
    private const string LinkKey = "XdFdfhSjNVwffL9BBejORLz0Ln4FAy_saibwlmWXhrk";
    private const string CodeHash = "d170ab6b214e3d97ded4ece03edc5c3cc2fb3c0463c0db0662e1889ce143ce29";
    private const string AppName = "Example App";
    private const string Proof = "FrxxqXMuulZg89v8vhXA8D3Sj1_GrmBVBx_gJ04IwNw";
    private const string ContentTag = "5oFmD9hvN9ZO14vtRlVnHW-xzagdcdFbbRoChbPrXjc";

    private static readonly Guid LinkId = Guid.Parse("11111111-2222-3333-4444-555555555555");

    [Test]
    public void Both_sides_derive_the_link_key_of_the_vector()
    {
        using var client = KeyPair(ClientX, ClientY, ClientD);
        using var source = KeyPair(SourceX, SourceY, SourceD);

        var atClient = AppLinkCrypto.DeriveLinkKey(client, Bytes(SourcePublicKey), Bytes(Secret), Bytes(ClientPublicKey), Bytes(SourcePublicKey));
        var atSource = AppLinkCrypto.DeriveLinkKey(source, Bytes(ClientPublicKey), Bytes(Secret), Bytes(ClientPublicKey), Bytes(SourcePublicKey));

        Text(atClient!).ShouldBe(LinkKey);
        Text(atSource!).ShouldBe(LinkKey);
        AppLinkCrypto.ExportPublicKey(client).ShouldBe(Bytes(ClientPublicKey));
    }

    [Test]
    public void The_code_hash_and_the_exchange_proof_match_the_vector()
    {
        AppLinkCrypto.CodeHash(Bytes(Secret)).ShouldBe(CodeHash);
        Text(AppLinkCrypto.ExchangeProof(Bytes(Secret), CodeHash, AppName, Bytes(ClientPublicKey))).ShouldBe(Proof);
        AppLinkCrypto.VerifyExchangeProof(Bytes(Secret), CodeHash, AppName, Bytes(ClientPublicKey), Bytes(Proof)).ShouldBeTrue();
    }

    [Test]
    public void A_proof_does_not_hold_for_another_secret_name_or_public_key()
    {
        AppLinkCrypto.VerifyExchangeProof(Other(Secret), CodeHash, AppName, Bytes(ClientPublicKey), Bytes(Proof)).ShouldBeFalse();
        AppLinkCrypto.VerifyExchangeProof(Bytes(Secret), CodeHash, AppName + "x", Bytes(ClientPublicKey), Bytes(Proof)).ShouldBeFalse();
        AppLinkCrypto.VerifyExchangeProof(Bytes(Secret), CodeHash, AppName, Bytes(SourcePublicKey), Bytes(Proof)).ShouldBeFalse();
        AppLinkCrypto.VerifyExchangeProof(Bytes(Secret), CodeHash, AppName, Bytes(ClientPublicKey), []).ShouldBeFalse();
    }

    [Test]
    public void The_exchange_answer_and_the_section_answer_of_the_vector_open()
    {
        var answer = Message("Z2uLuEznJn3VIN7K", "2-01IEib7VBLd-Nsqy93", "EIZvMukYqbCpQNEfKD7krA");
        var section = Message("BICpPS6bCUuJ4I4B", "LGaP34Yrnc0mUo07Nto", "pRt3JW9uAxKz6oPpw7MwjQ");

        var openedAnswer = AppLinkCrypto.Open(
            AppLinkCrypto.ExchangeAnswerKey(Bytes(LinkKey)), answer,
            AppLinkCrypto.ExchangeAnswerData(CodeHash, Bytes(ClientPublicKey), Bytes(SourcePublicKey)));
        var openedSection = OpenSection(section, Bytes(LinkKey), LinkId, AppLinkProtocol.AiProvidersSection, Bytes(RequestNumber));

        Encoding.UTF8.GetString(openedAnswer!).ShouldBe("exchange answer");
        Encoding.UTF8.GetString(openedSection!).ShouldBe("section answer");
        Text(AppLinkCrypto.ContentTag(Bytes(LinkKey), Encoding.UTF8.GetBytes("content"))).ShouldBe(ContentTag);
    }

    [Test]
    public void A_wrong_secret_request_number_section_or_link_id_does_not_open()
    {
        using var client = KeyPair(ClientX, ClientY, ClientD);
        var wrongKey = AppLinkCrypto.DeriveLinkKey(
            client, Bytes(SourcePublicKey), Other(Secret), Bytes(ClientPublicKey), Bytes(SourcePublicKey))!;
        var sealedMessage = AppLinkCrypto.Seal(
            AppLinkCrypto.SectionKey(Bytes(LinkKey), Bytes(RequestNumber)), Encoding.UTF8.GetBytes("content"),
            AppLinkCrypto.SectionData(LinkId, AppLinkProtocol.AiProvidersSection, Bytes(RequestNumber)));

        OpenSection(sealedMessage, Bytes(LinkKey), LinkId, AppLinkProtocol.AiProvidersSection, Bytes(RequestNumber)).ShouldNotBeNull();
        OpenSection(sealedMessage, wrongKey, LinkId, AppLinkProtocol.AiProvidersSection, Bytes(RequestNumber)).ShouldBeNull();
        OpenSection(sealedMessage, Bytes(LinkKey), LinkId, AppLinkProtocol.AiProvidersSection, Other(RequestNumber)).ShouldBeNull();
        OpenSection(sealedMessage, Bytes(LinkKey), LinkId, "profile", Bytes(RequestNumber)).ShouldBeNull();
        OpenSection(sealedMessage, Bytes(LinkKey), Guid.NewGuid(), AppLinkProtocol.AiProvidersSection, Bytes(RequestNumber)).ShouldBeNull();
    }

    [Test]
    public void A_changed_or_cut_message_does_not_open()
    {
        var key = AppLinkCrypto.ExchangeAnswerKey(Bytes(LinkKey));
        var message = AppLinkCrypto.Seal(key, Encoding.UTF8.GetBytes("content"), []);
        var changed = message.Cipher.ToArray();
        changed[0] ^= 1;

        AppLinkCrypto.Open(key, message with { Cipher = changed }, []).ShouldBeNull();
        AppLinkCrypto.Open(key, message with { Tag = message.Tag[..^1] }, []).ShouldBeNull();
        AppLinkCrypto.Open(key, message with { Nonce = [] }, []).ShouldBeNull();
    }

    [Test]
    public void Sealing_twice_under_one_key_never_reuses_a_nonce()
    {
        var key = AppLinkCrypto.SectionKey(Bytes(LinkKey), Bytes(RequestNumber));

        var first = AppLinkCrypto.Seal(key, Encoding.UTF8.GetBytes("content"), []);
        var second = AppLinkCrypto.Seal(key, Encoding.UTF8.GetBytes("content"), []);

        second.Nonce.ShouldNotBe(first.Nonce);
        second.Cipher.ShouldNotBe(first.Cipher);
    }

    [Test]
    public void A_public_key_that_is_not_a_point_of_p256_is_refused()
    {
        using var client = KeyPair(ClientX, ClientY, ClientD);
        using var otherCurve = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP384);
        var offCurve = Bytes(SourcePublicKey);
        offCurve[^1] ^= 1;

        foreach (var publicKey in new[] { offCurve, otherCurve.ExportSubjectPublicKeyInfo(), Bytes(SourcePublicKey)[..^1], [] })
        {
            AppLinkCrypto.DeriveLinkKey(client, publicKey, Bytes(Secret), Bytes(ClientPublicKey), publicKey).ShouldBeNull();
        }
    }

    private static byte[]? OpenSection(AppLinkSealed message, byte[] linkKey, Guid linkId, string section, byte[] requestNumber) =>
        AppLinkCrypto.Open(
            AppLinkCrypto.SectionKey(linkKey, requestNumber), message, AppLinkCrypto.SectionData(linkId, section, requestNumber));

    private static AppLinkSealed Message(string nonce, string cipher, string tag) => new(Bytes(nonce), Bytes(cipher), Bytes(tag));

    private static ECDiffieHellman KeyPair(string x, string y, string d) =>
        ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = Bytes(x), Y = Bytes(y) },
            D = Bytes(d),
        });

    private static byte[] Bytes(string value) => Base64Url.DecodeFromChars(value);

    private static byte[] Other(string value)
    {
        var bytes = Bytes(value);
        bytes[0] ^= 1;
        return bytes;
    }

    private static string Text(byte[] value) => Base64Url.EncodeToString(value);
}
